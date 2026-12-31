using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace GuitarToolkit.Core.Services;

// Desktop and every plugin editor share this directory. Hold the lock across
// read, edit and replace. A crashed process releases its file handle automatically.
internal sealed class ProfileFiles(string folder)
{
    internal string Settings => Path.Combine(folder, "settings.json");
    internal string Library => Path.Combine(folder, "library.json");
    internal string Jams => Path.Combine(folder, "jams.json");

    internal FileStream Enter()
    {
        Directory.CreateDirectory(folder);
        var timer = Stopwatch.StartNew();
        while (true)
        {
            try
            {
                return File.Open(Path.Combine(folder, "profile.lock"), FileMode.OpenOrCreate,
                    FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException) when (timer.ElapsedMilliseconds < 500) { Thread.Sleep(10); }
        }
    }

    internal static bool StorageError(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException
            or NotSupportedException or ArgumentException;

    // Distinguish invalid JSON from access errors. Never replace a locked or
    // unreadable file with defaults. Keep the damaged original for manual repair.
    internal static T Read<T>(string path, Func<JsonObject, T> parse)
    {
        T Decode(string file) => parse(JsonNode.Parse(File.ReadAllText(file)) as JsonObject ?? throw new JsonException());

        try { return Decode(path); }
        catch (Exception ex) when (ex is JsonException or FileNotFoundException)
        {
            T restored = Decode(path + ".bak");
            if (File.Exists(path)) File.Move(path, path + ".damaged-" + Guid.NewGuid().ToString("N"));
            Replace(path, File.ReadAllBytes(path + ".bak"));
            return restored;
        }
    }

    internal static void Write<T>(string path, T value)
    {
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(value);
        Replace(path, bytes);
        // Once the primary is committed a failed mirror must not trigger a
        // second insert on retry. The previous good mirror remains available.
        try { Replace(path + ".bak", bytes); }
        catch (Exception ex) when (StorageError(ex)) { Trace.TraceWarning("Profile backup failed: {0}", ex.Message); }
    }

    internal static void Replace(string path, byte[] bytes)
    {
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temp, path, overwrite: true);
        }
        finally { File.Delete(temp); }
    }

    internal JsonObject LoadPreferences()
    {
        if (!File.Exists(Settings) && !File.Exists(Settings + ".bak"))
            return new JsonObject();
        return Read(Settings, raw =>
        {
            if (raw.Count == 0 && File.Exists(Settings + ".bak")) throw new JsonException();
            if (raw.ContainsKey("LibraryVersion") && raw["LibraryVersion"]?.Deserialize<int>() != 1)
                throw new InvalidDataException("Unsupported profile version.");
            _ = raw.Deserialize<UserSettings>() ?? throw new JsonException();
            return raw;
        });
    }

    // Write the library before stripping the old fields. If startup stops in
    // between, the existing library wins and migration cannot duplicate items.
    internal MusicLibrary.Data OpenLibrary(JsonObject preferences)
    {
        string[] fields = ["Sketches", "TabBookmarks", "Composer"];
        bool legacy = fields.Any(preferences.ContainsKey);
        bool exists = File.Exists(Library) || File.Exists(Library + ".bak");
        if (legacy)
        {
            string original = Settings + ".v2.bak";
            byte[] source = File.ReadAllBytes(Settings);
            if (!File.Exists(original)) Replace(original, source);
            else if (exists && !source.AsSpan().SequenceEqual(File.ReadAllBytes(original)))
            {
                // 2.0 may have been used again after migration. Keep that
                // session intact without resurrecting deleted library entries.
                Replace(Settings + ".v2-" + Guid.NewGuid().ToString("N") + ".bak", source);
            }
        }

        MusicLibrary.Data data;
        if (exists)
            data = MusicLibrary.ReadData(Library);
        else
        {
            if (preferences.ContainsKey("LibraryVersion") || (!legacy && File.Exists(Settings + ".v2.bak")))
                throw new InvalidDataException("Missing library and backup.");
            data = MusicLibrary.Data.Import(preferences);
            Write(Library, data);
        }
        if (legacy || !preferences.ContainsKey("LibraryVersion"))
        {
            foreach (string field in fields) preferences.Remove(field);
            preferences["LibraryVersion"] = 1;
            Write(Settings, preferences);
        }
        return data;
    }
}
