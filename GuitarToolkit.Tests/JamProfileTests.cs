using System.Text.Json;
using System.Text.Json.Nodes;
using GuitarToolkit.Core.Jam;
using GuitarToolkit.Core.Models;
using GuitarToolkit.Core.Services;
using Xunit;

namespace GuitarToolkit.Tests;

public sealed class JamProfileTests : IDisposable
{
    readonly string folder = Directory.CreateTempSubdirectory("gt-jams-").FullName;
    string Common => Path.Combine(folder, "library.json");
    string Jams => Path.Combine(folder, "jams.json");
    UserSettings Open() => UserSettings.Load(folder);
    public void Dispose() => Directory.Delete(folder, true);

    string Seed210(JamChart chart)
    {
        var old = JsonSerializer.Serialize(new { Version = 1, Sketches = Array.Empty<SavedSketch>(),
            Bookmarks = Array.Empty<TabBookmark>(), Jams = new[] { chart } });
        File.WriteAllText(Common, old);
        return old;
    }

    [Fact]
    public void MigrationSurvivesLegacyRewriteAndDoesNotResurrectDeletedPresets()
    {
        var original = JamChart.Presets[0].Copy();
        var legacy = Seed210(original);
        var first = Open();
        var saved = Assert.Single(first.Library.Jams);
        Assert.Equal(original.Id, saved.Id);
        Assert.NotEqual(Guid.Empty, saved.Revision);
        Assert.Equal(legacy, File.ReadAllText(Common + ".v2.1.0.bak"));
        var rewritten = JsonNode.Parse(legacy)!.AsObject();
        rewritten.Remove("Jams");
        File.WriteAllText(Common, rewritten.ToJsonString());
        File.WriteAllText(Common + ".bak", rewritten.ToJsonString());
        var next = Open();
        Assert.Equal(saved.Revision, Assert.Single(next.Library.Jams).Revision);
        Assert.True(next.Library.DeleteJam(saved.Id));
        File.WriteAllText(Common, legacy);
        // Interrupted just before writing the migration marker.
        string settings = Path.Combine(folder, "settings.json");
        var prefs = JsonNode.Parse(File.ReadAllText(settings))!.AsObject();
        prefs.Remove("JamLibraryVersion");
        File.WriteAllText(settings, prefs.ToJsonString());
        Assert.Empty(Open().Library.Jams);
        Assert.Equal(legacy, File.ReadAllText(Common + ".v2.1.0.bak"));
    }

    [Fact]
    public void InterruptedMigrationRecoversSnapshotEvenAfterLegacySave()
    {
        var old = Seed210(JamChart.Presets[0]);
        File.WriteAllText(Common + ".v2.1.0.bak", old);
        File.WriteAllText(Common, """{"Version":1,"Sketches":[],"Bookmarks":[]}""");
        var saved = Assert.Single(Open().Library.Jams);
        Assert.Equal(JamChart.Presets[0].Id, saved.Id);
        Assert.Equal(old, File.ReadAllText(Common + ".v2.1.0.bak"));
        Assert.Equal(saved.Revision, Assert.Single(Open().Library.Jams).Revision);
    }

    [Fact]
    public void MissingJamFilesNeverOverwriteWithDefaultsAndSketchesStillWork()
    {
        Seed210(JamChart.Presets[1]);
        var old = Open();
        File.Delete(Jams);
        File.Delete(Jams + ".bak");
        var current = Open();
        Assert.False(current.LoadFailed);
        Assert.True(current.Library.JamStorageFailed);
        Assert.False(old.Library.StoreJam(JamChart.Presets[3].Copy()));
        Assert.True(current.Library.AddBookmark(new("file", "name", 0, 0, 1, 80, 100)));
        Assert.Single(Open().Library.Bookmarks);
        Assert.False(File.Exists(Jams));
    }

    [Fact]
    public void MirrorRecoversPresetWithMissingIdentityAndLeavesFutureVersionsIntact()
    {
        var library = Open().Library;
        var chart = JamChart.Presets[2].Copy();
        Assert.True(library.StoreJam(chart));
        var json = JsonNode.Parse(File.ReadAllText(Jams))!;
        json["Jams"]![0]!.AsObject().Remove("Id");
        File.WriteAllText(Jams, json.ToJsonString());
        Assert.Equal(chart.Id, Assert.Single(Open().Library.Jams).Id);
        Assert.Single(Directory.GetFiles(folder, "jams.json.damaged-*"));
        const string future = """{"Version":2,"Jams":[]}""";
        File.WriteAllText(Jams, future);
        Assert.True(Open().Library.JamStorageFailed);
        Assert.False(library.DeleteJam(chart.Id));
        Assert.Equal(future, File.ReadAllText(Jams));
    }

    [Fact]
    public void RefreshCannotHideConflictAndStaleDeleteCannotEraseANewVersion()
    {
        var a = Open().Library;
        var saved = JamChart.Presets[0].Copy();
        Assert.True(a.StoreJam(saved));
        var b = Open().Library;
        var stale = Assert.Single(b.Jams).Copy();
        saved.Tempo = 103;
        Assert.True(a.StoreJam(saved));
        Assert.True(b.Refresh());
        Assert.False(b.DeleteJam(stale.Id, stale.Revision));
        stale.Parts[2] = stale.Parts[2] with { Mute = true };
        Assert.True(b.StoreJam(stale));
        Assert.NotEqual(stale.Id, saved.Id);
        Assert.NotEqual(stale.Name, saved.Name);
        Assert.True(b.StoreJam(stale));
        var current = Open().Library;
        Assert.Equal(2, current.Jams.Count);
        Assert.Equal(103, current.Jams.Single(x => x.Id == saved.Id).Tempo);
        Assert.True(current.Jams.Single(x => x.Id == stale.Id).Parts[2].Mute);
        Assert.True(a.DeleteJam(saved.Id, saved.Revision));
        Assert.False(b.StoreJam(saved));
        Assert.Single(Open().Library.Jams);
    }

    [Fact]
    public void OptionsAndFavoritesMergeAcrossEditors()
    {
        var a = Open();
        a.JamOptions.Favorites.Add("Old");
        Assert.True(a.Save());
        var b = Open();
        a.JamOptions.Favorites = ["A"];
        a.JamOptions.Landscape = false;
        b.JamOptions.View = 2;
        b.JamOptions.Favorites.Add("B");
        Assert.True(a.Save());
        Assert.True(b.Save());
        var opts = Open().JamOptions;
        Assert.False(opts.Landscape);
        Assert.Equal(2, opts.View);
        Assert.Equal(new[] { "A", "B" }, opts.Favorites);
    }

    [Fact]
    public void EverySketchModeKeepsItsActualIntervalsAndSavedGuideSetting()
    {
        var library = Open().Library;
        for (int i = 0; i < ProgressionBuilder.AllModes.Length; i++)
        {
            var score = new ComposerScore { Root = 9, Mode = i };
            score.Bars = [score.CreateBar(0), score.CreateBar(0)];
            var chart = JamChart.FromSketch(score);
            chart.Name = $"Mode {i}";
            chart.Learn = i % 2 == 0;
            Assert.True(library.StoreJam(chart));
            var loaded = Open().Library.Jams.Single(x => x.Id == chart.Id);
            var first = JamTheory.Analyze(loaded, 0).Options[0];
            Assert.Equal(ProgressionBuilder.AllModes[i].Scale, first.Pitches.Select(p => (p + 3) % 12));
            Assert.Equal(chart.Learn, loaded.Learn);
            Assert.Equal(loaded.Scale, first.Mode.Id);
            if (i == 4) Assert.Contains("F♯", first.Labels);
        }
    }
}
