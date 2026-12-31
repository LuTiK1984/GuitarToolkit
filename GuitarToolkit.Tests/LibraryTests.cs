using System.Text.Json;
using System.Text.Json.Nodes;
using GuitarToolkit.Core.Models;
using GuitarToolkit.Core.Services;
using Xunit;

namespace GuitarToolkit.Tests;

public sealed class LibraryTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("gt-library-").FullName;
    private string SettingsPath => Path.Combine(folder, "settings.json");
    private string LibraryPath => Path.Combine(folder, "library.json");
    private UserSettings Open() => UserSettings.Load(folder);
    private static ComposerScore Score(int tempo = 96) =>
        new() { Tempo = tempo, Bars = [new("i", true, [new(60, 2, 4)])] };
    private static TabBookmark Mark() => new("song.gp", "Рифф", 0, 0, 1, 60, 160);
    public void Dispose() => Directory.Delete(folder, true);

    [Fact]
    public void LegacyProfileIsBackedUpAndMigratedExactlyOnce()
    {
        var old = JsonSerializer.Serialize(new
        {
            BPM = 131, Composer = Score(), Extra = "keep",
            Sketches = new[] { new { Name = "Эскиз", Score = Score() }, new { Name = "Эскиз", Score = Score() } },
            TabBookmarks = new[] { new { Path = "song.gp", Name = "A", Track = 1, From = 0, To = 2, Speed = 81, Target = 90, Done = true } }
        });
        File.WriteAllText(SettingsPath, old);
        var a = Open();
        Assert.Equal(old, File.ReadAllText(SettingsPath + ".v2.bak"));
        Assert.Equal(131, a.BPM);
        Assert.Equal(60, a.Library.Draft!.Bars.Single().Notes.Single().Midi);
        var ids = a.Library.Sketches.Select(s => s.Id).ToArray();
        Assert.Equal(2, ids.Distinct().Count());
        var mark = Assert.Single(a.Library.Bookmarks);
        Assert.True(mark.Done);
        Assert.Equal(81, mark.Speed);
        var prefs = JsonNode.Parse(File.ReadAllText(SettingsPath))!.AsObject();
        Assert.Equal("keep", (string?)prefs["Extra"]);
        Assert.False(prefs.ContainsKey("Sketches") || prefs.ContainsKey("TabBookmarks") || prefs.ContainsKey("Composer"));
        Assert.True(a.Library.DeleteSketch(ids[0]));
        // Simulate interruption between committing library.json and cleaning settings.json.
        File.WriteAllText(SettingsPath, old);
        var b = Open();
        Assert.Equal(ids[1], Assert.Single(b.Library.Sketches).Id);
        Assert.Equal(mark.Id, Assert.Single(b.Library.Bookmarks).Id);
    }

    [Fact]
    public void ReopeningAnOldVersionCannotOverwriteTheMigratedLibraryOrOriginalBackup()
    {
        const string original = """{"Sketches":[],"Composer":null}""";
        File.WriteAllText(SettingsPath, original);
        Assert.True(Open().Library.AddSketch("new", Score()));
        string olderSession = JsonSerializer.Serialize(new { Sketches = new[] { new { Name = "old", Score = Score() } } });
        File.WriteAllText(SettingsPath, olderSession);
        Assert.Equal("new", Assert.Single(Open().Library.Sketches).Name);
        Assert.Equal(original, File.ReadAllText(SettingsPath + ".v2.bak"));
        Assert.Equal(olderSession, File.ReadAllText(Assert.Single(Directory.GetFiles(folder, "*.v2-*.bak"))));
    }

    [Fact]
    public void SaveIsDurableBeforeClosingOrSavingPreferences()
    {
        var session = Open();
        var score = Score();
        Assert.True(session.Library.AddSketch("Куплет", score));
        score.Bars.Clear();
        Assert.True(session.Library.AddBookmark(Mark()));
        var other = Open();
        Assert.Single(Assert.Single(other.Library.Sketches).Score.Bars);
        Assert.Single(other.Library.Bookmarks);
    }

    [Fact]
    public void MultipleWindowsKeepIndependentChangesAndDoNotResurrectDeletedItems()
    {
        var desktop = Open();
        var plugin = Open();
        var other = Open();
        desktop.ThemeName = "Light";
        plugin.BPM = 152;
        Assert.True(desktop.Library.AddSketch("A", Score()));
        Assert.True(plugin.Library.AddSketch("B", Score()));
        Assert.True(other.Library.AddBookmark(Mark()));
        Assert.True(plugin.Save());
        Assert.True(desktop.Save());
        Assert.True(other.Save());
        var view = Open();
        Assert.Equal("Light", view.ThemeName);
        Assert.Equal(152, view.BPM);
        Assert.Equal(new[] { "B", "A" }, view.Library.Sketches.Select(s => s.Name).ToArray());
        var id = desktop.Library.Sketches.Single().Id;
        Assert.True(view.Library.DeleteSketch(id));
        Assert.True(desktop.Library.AddSketch("C", Score()));
        Assert.True(plugin.Save());
        Assert.DoesNotContain(Open().Library.Sketches, s => s.Id == id);
    }

    [Fact]
    public void ConflictingDraftBecomesOneRecoverableCopy()
    {
        var a = Open().Library;
        var b = Open().Library;
        Assert.True(a.SaveDraft(Score(100)));
        Assert.True(b.SaveDraft(Score(120)));
        Assert.True(b.SaveDraft(Score(120)));
        var result = Open().Library;
        Assert.Equal(100, result.Draft!.Tempo);
        Assert.Equal(120, Assert.Single(result.Sketches).Score.Tempo);
    }

    [Fact]
    public void StaleBookmarkMenusActOnTheLatestTempoAndRespectDeletion()
    {
        var a = Open().Library;
        var m = Mark();
        Assert.True(a.AddBookmark(m));
        var b = Open().Library;
        var trainer = new TabPractice();
        trainer.Start(PracticeMode.Accelerate, 1, 5, 160);
        int speed = m.Speed;
        for (int i = 0; i < 20; i++)
            Assert.True(a.SetTempo([m.Id], speed = trainer.Complete(speed), 160));
        Assert.True(b.SetDone(m.Id, true));
        Assert.Equal(m with { Speed = 160, Done = true }, Assert.Single(Open().Library.Bookmarks));
        Assert.True(a.SetTempo([m.Id], 150, null));
        Assert.True(Assert.Single(Open().Library.Bookmarks).Done);
        Assert.True(b.DeleteBookmark(m.Id));
        Assert.False(a.SetDone(m.Id, false));
        Assert.Empty(Open().Library.Bookmarks);
    }

    [Fact]
    public async Task ConcurrentWritersPreserveEverySketch()
    {
        var windows = Enumerable.Range(0, 6).Select(_ => Open()).ToArray();
        await Task.WhenAll(windows.Select((w, i) => Task.Run(() =>
            Assert.True(w.Library.AddSketch(i.ToString(), Score())))));
        Assert.Equal(6, Open().Library.Sketches.Select(s => s.Id).Distinct().Count());
    }

    [Fact]
    public void FailedWriteCanBeRetriedWithoutPhantomOrDuplicateSketches()
    {
        var a = Open().Library;
        using (File.Open(Path.Combine(folder, "profile.lock"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.False(a.AddSketch("retry", Score()));
            Assert.Empty(a.Sketches);
        }
        Assert.True(a.AddSketch("retry", Score()));
        Assert.Single(Open().Library.Sketches);
    }

    [Fact]
    public void CorruptPrimaryRecoversFromBackupAndRetainsDamagedFile()
    {
        var a = Open();
        Assert.True(a.Library.AddSketch("keep", Score()));
        a.BPM = 145;
        Assert.True(a.Save());
        File.WriteAllText(LibraryPath, "{bad");
        File.WriteAllText(SettingsPath, "null");
        var recovered = Open();
        Assert.Equal(145, recovered.BPM);
        Assert.Equal("keep", Assert.Single(recovered.Library.Sketches).Name);
        Assert.Equal(2, Directory.GetFiles(folder, "*.damaged-*").Length);
    }

    [Fact]
    public void InvalidDataWithoutBackupIsNeverReplacedWithDefaults()
    {
        File.WriteAllText(SettingsPath, "{oops");
        Assert.False(Open().Save());
        Assert.Equal("{oops", File.ReadAllText(SettingsPath));
        Assert.False(File.Exists(LibraryPath));
    }

    [Fact]
    public void ParallelFavoriteEditsKeepAdditionsAndRemovals()
    {
        var first = Open();
        first.FavoriteKeys = [1, 2];
        Assert.True(first.Save());
        var second = Open();
        first.FavoriteKeys.Remove(1);
        first.FavoriteTabFilePaths.Add("a.gp");
        second.FavoriteKeys.Add(3);
        second.FavoriteTabFilePaths.Add("b.gp");
        Assert.True(first.Save());
        Assert.True(second.Save());
        var next = Open();
        Assert.True(next.FavoriteKeys.SetEquals([2, 3]));
        Assert.Equal(new[] { "a.gp", "b.gp" }, next.FavoriteTabFilePaths);
    }

    [Fact]
    public void MissingIdentityRestoresOriginalIdInsteadOfInventingOne()
    {
        var mark = Mark();
        Assert.True(Open().Library.AddBookmark(mark));
        var raw = JsonNode.Parse(File.ReadAllText(LibraryPath))!;
        raw["Bookmarks"]![0]!.AsObject().Remove("Id");
        File.WriteAllText(LibraryPath, raw.ToJsonString());
        Assert.Equal(mark, Assert.Single(Open().Library.Bookmarks));
    }

    [Fact]
    public void MissingLibraryAndBackupCannotBeRecreatedByAnIdleWindow()
    {
        var session = Open();
        Assert.True(session.Library.AddSketch("first", Score()));
        File.Delete(LibraryPath);
        File.Delete(LibraryPath + ".bak");
        Assert.True(Open().LoadFailed);
        Assert.False(session.Library.AddSketch("second", Score()));
        Assert.False(File.Exists(LibraryPath));
    }

    [Fact]
    public void NewerFormatIsNotDowngradedByBackupOrSave()
    {
        var session = Open();
        const string future = """{"Version":2,"Sketches":[],"Bookmarks":[]}""";
        File.WriteAllText(LibraryPath, future);
        Assert.True(Open().LoadFailed);
        Assert.False(session.Library.AddSketch("first", Score()));
        Assert.Equal(future, File.ReadAllText(LibraryPath));
    }

    [Fact]
    public void RefreshingMenusDoesNotDiscardLocalDraftOrAdvanceItsBaseline()
    {
        Assert.True(Open().Library.SaveDraft(Score(90)));
        var first = Open().Library;
        var second = Open().Library;
        Assert.True(first.SaveDraft(Score(112)));
        Assert.True(second.Refresh());
        Assert.Equal(90, second.Draft!.Tempo);
        Assert.True(second.SaveDraft(Score(90)));
        Assert.Empty(Open().Library.Sketches);
        Assert.True(second.SaveDraft(Score(122)));
        Assert.Equal(122, Assert.Single(Open().Library.Sketches).Score.Tempo);
        Assert.Equal(112, Open().Library.Draft!.Tempo);
    }
}
