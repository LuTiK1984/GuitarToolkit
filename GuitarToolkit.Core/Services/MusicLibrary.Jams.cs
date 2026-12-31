using System.Text.Json;
using System.Text.Json.Nodes;
using GuitarToolkit.Core.Jam;

namespace GuitarToolkit.Core.Services;

public sealed partial class MusicLibrary
{
    private sealed record JamFile(int Version, List<JamChart> Jams);
    private volatile List<JamChart> jams = [];
    public IReadOnlyList<JamChart> Jams => jams;
    public bool JamStorageFailed { get; private set; }

    private List<JamChart> ReadJams() => ProfileFiles.Read(files.Jams, raw =>
    {
        if (raw["Version"]?.Deserialize<int>() is int version && version != 1)
            throw new InvalidDataException("Unsupported jam version.");
        if (raw["Version"] == null || raw["Jams"] is not JsonArray list ||
            list.Any(item => item is not JsonObject row || row["Id"] == null))
            throw new JsonException();
        var result = list.Deserialize<List<JamChart>>() ?? throw new JsonException();
        var ids = new HashSet<Guid> { Guid.Empty };
        if (result.Any(x => x == null || !x.Valid() || x.Revision == Guid.Empty || !ids.Add(x.Id)))
            throw new JsonException();
        return result;
    });

    // Called with the profile lock held. A committed side file wins even if
    // startup stopped before the settings marker was written. An empty list
    // is authoritative too: never bring deleted presets back from 2.1.0.
    internal void OpenJams(JsonObject preferences)
    {
        try
        {
            bool migrated = preferences.ContainsKey("JamLibraryVersion");
            if (migrated && preferences["JamLibraryVersion"]?.Deserialize<int>() != 1)
                throw new InvalidDataException("Unsupported jam profile.");
            if (!migrated && !File.Exists(files.Jams) && !File.Exists(files.Jams + ".bak"))
            {
                string original = files.Library + ".v2.1.0.bak";
                var legacy = data.Jams;
                if (File.Exists(original))
                {
                    // Power loss after the snapshot, followed by a save from 2.0.1.
                    var ids = legacy.Select(x => x.Id).ToHashSet();
                    legacy = [.. legacy, .. ReadData(original).Jams.Where(x => !ids.Contains(x.Id))];
                }
                else if (legacy.Count != 0)
                    ProfileFiles.Replace(original, File.ReadAllBytes(files.Library));
                var imported = legacy.Select(x => x.Copy() with { Revision = Guid.NewGuid() }).ToList();
                ProfileFiles.Write(files.Jams, new JamFile(1, imported));
            }
            jams = ReadJams();
            if (!migrated)
            {
                preferences["JamLibraryVersion"] = 1;
                ProfileFiles.Write(files.Settings, preferences);
            }
        }
        catch (Exception ex) when (ProfileFiles.StorageError(ex))
        {
            // Damage to a preset file must not disable bookmarks or sketches.
            JamStorageFailed = true;
        }
    }

    private bool ApplyJams(Func<List<JamChart>, bool>? edit)
    {
        try
        {
            using var handle = files.Enter();
            var latest = ReadJams();
            bool changed = edit?.Invoke(latest) == true;
            if (changed) ProfileFiles.Write(files.Jams, new JamFile(1, latest));
            jams = latest;
            JamStorageFailed = false;
            return changed || edit == null;
        }
        catch (Exception ex) when (ProfileFiles.StorageError(ex))
        {
            JamStorageFailed = true;
            return false;
        }
    }

    public bool RefreshJams() => ApplyJams(null);

    // The revision belongs to the opened chart, not to the most recent menu
    // refresh. Return the committed identity only once the write succeeds.
    public bool StoreJam(JamChart chart)
    {
        if (!chart.Valid()) return false;
        var saved = chart.Copy();
        if (!ApplyJams(latest =>
        {
            var current = latest.Find(x => x.Id == saved.Id);
            if (current == null && saved.Revision != Guid.Empty) return false;
            if ((current != null && current.Revision != saved.Revision) ||
                (current == null && latest.Any(x => x.Name == saved.Name)))
            {
                saved.Id = Guid.NewGuid();
                string name = saved.Name;
                int n = 1;
                do { saved.Name = $"{name} · копия {n++}"; }
                while (latest.Any(x => x.Name == saved.Name));
            }
            else if (current != null) latest.Remove(current);
            saved.Revision = Guid.NewGuid();
            latest.Insert(0, saved);
            return true;
        })) return false;

        if (!JamChart.Presets.Any(x => ReferenceEquals(x, chart)))
        {
            chart.Id = saved.Id;
            chart.Revision = saved.Revision;
            chart.Name = saved.Name;
        }
        return true;
    }

    public bool DeleteJam(Guid id, Guid? revision = null) =>
        ApplyJams(latest => latest.RemoveAll(x => x.Id == id && (revision == null || revision == x.Revision)) != 0);
}
