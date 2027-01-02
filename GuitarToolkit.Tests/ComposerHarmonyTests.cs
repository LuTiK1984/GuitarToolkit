using GuitarToolkit.Core.DSP;
using GuitarToolkit.Core.Jam;
using GuitarToolkit.Core.Models;
using GuitarToolkit.Core.Services;
using Xunit;

namespace GuitarToolkit.Tests;

public class ComposerHarmonyTests
{
    [Fact]
    public void ReplacingChangesPreservesNotesLocksAndExactPlaybackPositions()
    {
        var score = new ComposerScore();
        var original = score.CreateBar(0) with { Locked = true };
        score.Bars.Add(original);
        var bars = JamNotation.Parse("| Am/C | Dm:3 E7:1 | % | — | Fmaj9 |", _ => score.Beats);
        score.ReplaceHarmony(bars);
        Assert.True(score.Bars[0].Locked);
        Assert.Equal(original.Notes, score.Bars[0].Notes);
        Assert.Empty(score.Bars[1].Notes);
        Assert.Equal("Am/C", score.AtTick(0)!.Label);
        Assert.Equal("Dm", score.AtTick(1, 11)!.Label);
        Assert.Equal("E7", score.AtTick(1, 12)!.Label);
        Assert.Equal(bars, JamChart.FromSketch(score).Bars);
        Assert.Null(score.AtTick(3));
        Assert.False(score.FitsMeter(1));
        Assert.Throws<ArgumentException>(() => score.SetMeter(1));
        Assert.Throws<FormatException>(() => score.ReplaceHarmony(["C", "??"]));
        Assert.Throws<FormatException>(() => score.ReplaceHarmony(new string[17]));
        Assert.Equal(bars, JamChart.FromSketch(score).Bars);
        score.ChangeKey(11, 1);
        Assert.Equal("Bm/D", score.Symbols(0));
        Assert.Equal("F♯7", score.AtTick(2, 15)!.Label);
        Assert.Null(score.Bars[2].WithDegree("i").Symbols);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void RestIsSilentUntilTheWrittenAttack(int meter)
    {
        var score = new ComposerScore { Meter = meter, Tempo = 137 };
        score.ReplaceHarmony(["—:1 Fmaj9", "—"]);
        var audio = ComposerAudio.Render(score, ScorePart.Chords, 24000);
        int start = ComposerAudio.FrameAt(score.Ticks / score.Beats, 24000, score.Tempo);
        int end = ComposerAudio.FrameAt(score.Ticks, 24000, score.Tempo);
        Assert.True(audio.AsSpan(0, start).IndexOfAnyExcept(0f) < 0);
        Assert.Contains(audio[start..end], x => Math.Abs(x) > .001);
        Assert.True(audio.AsSpan(end).IndexOfAnyExcept(0f) < 0);
    }

    [Fact]
    public void EachPageKeepsItsOwnDraftIncludingAcrossWindowsAndUndo()
    {
        string path = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var first = UserSettings.Load(path);
            var second = UserSettings.Load(path);
            var progression = new ComposerSession(first);
            progression.Score.ReplaceHarmony(["Am/C", "Dm E7"]);
            Assert.True(progression.Save(first));
            var melody = new ComposerSession(second, SketchPage.Melody);
            melody.Score.ReplaceHarmony(["Fmaj9"]);
            Assert.True(melody.Save(second));
            melody.Replace(progression.Score);
            melody.Score.Bars[0].Notes.Clear();
            Assert.NotEmpty(progression.Score.Bars[0].Notes);
            melody.Restore(false);
            Assert.Equal("Fmaj9", melody.Score.Symbols(0));
            Assert.False(progression.CanUndo);
            var reload = UserSettings.Load(path);
            Assert.Equal("Dm E7", new ComposerSession(reload).Score.Symbols(1));
            Assert.Equal("Fmaj9", new ComposerSession(reload, SketchPage.Melody).Score.Symbols(0));
            Assert.Equal("Am/C", reload.Library.Draft!.Symbols(0));
            Assert.Empty(reload.Library.Sketches);
        }
        finally { Directory.Delete(path, true); }
    }

    [Fact]
    public void LegacyPalettesCanBeOpenedInTheCommonEditor()
    {
        foreach (var mode in Enumerable.Range(0, ProgressionBuilder.AllModes.Length))
        {
            var score = new ComposerScore { Mode = mode };
            score.Bars.AddRange(score.Palette.Select((_, i) => score.CreateBar(i)));
            var chart = JamChart.FromSketch(score);
            score.ReplaceHarmony(JamNotation.Parse(JamNotation.Format(chart.Bars), _ => score.Beats));
            Assert.All(score.Bars, bar => Assert.Null(bar.Symbols));
        }
    }
}
