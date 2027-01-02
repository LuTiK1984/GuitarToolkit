using System.Text.Json;
using System.Text.Json.Nodes;
using GuitarToolkit.Core.Models;
using GuitarToolkit.Core.Jam;

namespace GuitarToolkit.Core.Services;

public sealed partial class MusicLibrary
{
    internal sealed class Data
    {
        public required int Version { get; init; }
        public required List<SavedSketch> Sketches { get; init; }
        public required List<TabBookmark> Bookmarks { get; init; }
        public ComposerScore? Draft { get; set; }
        public Dictionary<string, ComposerScore> PageDrafts { get; init; } = [];
        internal ComposerScore? GetDraft(SketchPage page) => page == SketchPage.Progressions
            ? Draft : PageDrafts.GetValueOrDefault(page.ToString());
        // Only 2.1.0 stored presets in library.json.
        public List<JamChart> Jams { get; set; } = [];

        internal static Data Import(JsonObject old)
        {
            var data = new Data
            {
                Version = 1,
                Sketches = old["Sketches"]?.Deserialize<List<SavedSketch>>() ?? [],
                Bookmarks = old["TabBookmarks"]?.Deserialize<List<TabBookmark>>() ?? [],
                Draft = old["Composer"]?.Deserialize<ComposerScore>()
            };
            data.Validate();
            return data;
        }

        internal void Validate()
        {
            if (Version != 1) throw new InvalidDataException("Unsupported library version.");
            if (Sketches == null || Bookmarks == null) throw new JsonException();
            var ids = new HashSet<Guid> { Guid.Empty };
            if (Jams == null || Jams.Any(x => x == null || !x.Valid() || !ids.Add(x.Id))) throw new JsonException();
            foreach (var sketch in Sketches)
            {
                if (sketch?.Score?.Bars is not { Count: > 0 } || !ids.Add(sketch.Id)) throw new JsonException();
                sketch.Score.Normalize();
            }
            foreach (var mark in Bookmarks)
                if (mark?.Path == null || !ids.Add(mark.Id)) throw new JsonException();
            Draft?.Normalize();
            if (PageDrafts == null) throw new JsonException();
            foreach (var s in PageDrafts.Values)
            {
                if (s == null) throw new JsonException();
                s.Normalize();
            }
        }
    }

    private readonly ProfileFiles files;
    private volatile Data data;
    private readonly Dictionary<SketchPage, ComposerScore?> drafts = [];
    internal MusicLibrary(ProfileFiles files, Data initial)
    {
        this.files = files;
        data = initial;
        foreach (var page in Enum.GetValues<SketchPage>()) drafts[page] = initial.GetDraft(page)?.Copy();
    }

    public IReadOnlyList<SavedSketch> Sketches => data.Sketches;
    public IReadOnlyList<TabBookmark> Bookmarks => data.Bookmarks;
    public ComposerScore? Draft => DraftFor(SketchPage.Progressions);
    internal ComposerScore? DraftFor(SketchPage page) => drafts[page]?.Copy();
    public bool WriteFailed { get; private set; }

    internal static Data ReadData(string path) => ProfileFiles.Read(path, raw =>
    {
        // Only 2.0 imports may create new identities. A saved record missing
        // its ID must be recovered, not assigned a different ID on every read.
        if (raw["Version"]?.Deserialize<int>() is int version && version != 1)
            throw new InvalidDataException("Unsupported library version.");
        if (raw["Sketches"] is not JsonArray sketches || raw["Bookmarks"] is not JsonArray marks ||
            sketches.Concat(marks).Concat(raw["Jams"] as JsonArray ?? []).Any(item => item is not JsonObject record || record["Id"] == null))
            throw new JsonException();
        var current = raw.Deserialize<Data>() ?? throw new JsonException();
        current.Validate();
        return current;
    });

    // Each operation targets the newest file by ID, never a window's old list.
    // Missing targets return false and refresh the menu without recreating them.
    private bool Apply(Func<Data, bool>? change)
    {
        try
        {
            using var handle = files.Enter();
            var current = ReadData(files.Library);
            bool changed = change?.Invoke(current) == true;
            if (changed) ProfileFiles.Write(files.Library, current);
            data = current;
            WriteFailed = false;
            return changed || change == null;
        }
        catch (Exception ex) when (ProfileFiles.StorageError(ex))
        {
            WriteFailed = true;
            return false;
        }
    }

    public bool Refresh()
    {
        bool ok = Apply(null);
        RefreshJams();
        return ok;
    }

    public bool AddSketch(string name, ComposerScore score) => Apply(current =>
    {
        if (string.IsNullOrWhiteSpace(name) || score.Bars.Count == 0) return false;
        current.Sketches.Insert(0, new(name.Trim(), score.Copy()));
        return true;
    });

    public bool DeleteSketch(Guid id) =>
        Apply(current => current.Sketches.RemoveAll(x => x.Id == id) != 0);

    // Library refreshes must not change the editor's original draft baseline.
    // Concurrent edits are independent takes. Preserve the later take as a sketch.
    public bool SaveDraft(ComposerScore score, SketchPage page = SketchPage.Progressions)
    {
        string draftBaseline = JsonSerializer.Serialize(drafts[page]);
        string local = JsonSerializer.Serialize(score);
        if (local == draftBaseline) return true;
        bool saved = Apply(current =>
        {
            string disk = JsonSerializer.Serialize(current.GetDraft(page));
            if (disk == draftBaseline || disk == local)
            {
                if (page == SketchPage.Progressions) current.Draft = score.Copy();
                else current.PageDrafts[page.ToString()] = score.Copy();
            }
            else
                current.Sketches.Insert(0, new($"Копия черновика · {DateTime.Now:dd.MM.yyyy HH:mm}", score.Copy()));
            return true;
        });
        if (saved) drafts[page] = score.Copy();
        return saved;
    }

    public bool AddBookmark(TabBookmark mark) => Apply(current =>
    {
        if (mark.Id == Guid.Empty || mark.Path == null || current.Bookmarks.Any(x => x.Id == mark.Id)
            || current.Sketches.Any(x => x.Id == mark.Id)) return false;
        current.Bookmarks.Add(mark);
        return true;
    });

    public bool DeleteBookmark(Guid id) =>
        Apply(current => current.Bookmarks.RemoveAll(x => x.Id == id) != 0);

    public bool SetDone(Guid id, bool done) => Apply(current =>
    {
        int i = current.Bookmarks.FindIndex(m => m.Id == id);
        if (i < 0) return false;
        current.Bookmarks[i] = current.Bookmarks[i] with { Done = done };
        return true;
    });

    public bool SetTempo(IReadOnlyCollection<Guid> ids, int speed, int? target) => Apply(current =>
    {
        bool found = false;
        for (int i = 0; i < current.Bookmarks.Count; i++)
        {
            var mark = current.Bookmarks[i];
            if (!ids.Contains(mark.Id)) continue;
            current.Bookmarks[i] = mark with { Speed = speed, Target = target ?? mark.Target };
            found = true;
        }
        return found;
    });
}
