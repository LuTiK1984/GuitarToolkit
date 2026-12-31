using GuitarToolkit.Core.Jam;
using GuitarToolkit.Core.Services;
using Xunit;

namespace GuitarToolkit.Tests;

public class JamTests
{
    [Theory]
    [InlineData("Am", "E", "Am", "phd")]
    [InlineData("Am", "E7", "Am7", "phd")]
    [InlineData("Am", "E9", "Am", "mix6")]
    [InlineData("Dm", "Dm7", "G7", "dor")]
    [InlineData("Dm", "Dm7", "B♭maj7", "aeo")]
    [InlineData("C", "D7", "G", "mix")]
    [InlineData("C", "A7", "Dm", "phd")]
    [InlineData("C", "Cmaj7", "D", "lyd")]
    [InlineData("Em", "E5", "F5", "phr")]
    [InlineData("Am", "Bm7b5", "E7", "loc")]
    public void FollowsChordAndDestination(string key, string a, string b, string expected)
    {
        var chart = JamChart.Make("test", key, 0, 92, a + " " + b);
        var lesson = JamTheory.Analyze(chart, 0);
        Assert.Equal(expected, lesson.Options[0].Mode.Id);
        if (a == "E9") Assert.DoesNotContain(lesson.Options, x => x.Mode.Id == "phd");
    }

    [Fact]
    public void ChordsFromComposerKeepTheirAlteredFifths()
    {
        var chart = JamChart.Make("Sketch", "Am", 0, 96, "B° E7 Am C+");
        var bars = JamArrangement.Build(chart);
        foreach (var (index, pitch) in new[] { (0, 5), (3, 8) })
        {
            Assert.Contains(bars[index].Notes, n => n.Track == 3 && n.Midi % 12 == pitch);
            Assert.Contains(pitch, JamTheory.Analyze(chart, index).Options[0].Pitches);
        }
    }

    [Fact]
    public void CadenceHasTwoViewsOfOnePitchSet()
    {
        var chart = JamChart.Presets[0];
        var lesson = JamTheory.Analyze(chart, 7);
        Assert.Equal("V7 → i7", lesson.Numerals);
        Assert.Equal("E F G♯ A B C D", string.Join(" ", lesson.Options[0].Labels));
        Assert.Equal("A B C D E F G♯", string.Join(" ", lesson.Options[1].Labels));
        Assert.Equal(new[] { "G♯ → A", "D → C" }, JamTheory.Moves(lesson, lesson.Options[0]).Select(x => x.Label));
    }

    [Fact]
    public void EveryPresetTransposesAndUsesPlayablePositions()
    {
        foreach (var preset in JamChart.Presets)
            foreach (string root in JamChord.Names)
            {
                var chart = preset.Copy();
                chart.Transpose(root + (chart.Key.EndsWith('m') ? "m" : ""));
                Assert.True(chart.Valid());
                for (int i = 0; i < chart.Bars.Length; i++)
                {
                    var lesson = JamTheory.Analyze(chart, i);
                    Assert.NotEmpty(lesson.Options);
                    foreach (var option in lesson.Options)
                    {
                        Assert.Equal(2, option.Color.Count(x => x));
                        foreach (var move in JamTheory.Moves(lesson, option))
                        {
                            Assert.InRange(move.Fret, 1, 24);
                            Assert.InRange(move.End, 1, 24);
                            Assert.Equal(move.From, (JamTheory.Strings[move.String] + move.Fret) % 12);
                            Assert.Equal(move.To, (JamTheory.Strings[move.String] + move.End) % 12);
                            Assert.True(lesson.Next!.Has(move.To));
                            Assert.Contains(move.From, option.Pitches);
                        }
                    }
                }
            }
    }

    [Fact]
    public void MixIsLiveAndRateChangeKeepsPhase()
    {
        var chart = JamChart.Make("x", "C", 1, 120, "C G");
        var stream = new JamStream(chart, null, 0, 0, 1);
        float[] buffer = new float[48000];
        stream.Render(buffer, 48000, 0);
        Assert.Equal(1, stream.Position.Count);
        Assert.InRange(stream.Position.Fraction, .499, .501);
        stream.Render(buffer.AsSpan(0, 44101), 44100, 0);
        Assert.Equal(0, stream.Position.Count);
        stream.Render(buffer, 48000, 0);
        Assert.Contains(buffer, v => Math.Abs(v) > .05);
        stream.SetMix(chart.Parts.Select(t => t with { Mute = true }).ToArray());
        stream.Render(buffer, 48000, 0);
        Assert.True(buffer.All(v => v == 0));
        Assert.Equal(1, stream.Position.Bar);
        stream.SetMix(chart.Parts);
        stream.Render(buffer, 48000, 0);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 5; i++) stream.Render(buffer, 48000, 0);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, allocated);
        Assert.True(buffer.All(v => float.IsFinite(v) && Math.Abs(v) <= 1));
    }

    [Fact]
    public void EveryStyleIsAudibleAndDoesNotDependOnBlockSize()
    {
        foreach (var source in JamChart.Presets.Take(10))
        {
            var a = new JamStream(source, null, 0, 0, 0);
            var b = new JamStream(source, null, 0, 0, 0);
            var first = new float[63000]; var other = new float[first.Length];
            a.Render(first, 24000, 0);
            for (int j = 0; j < other.Length; j += 127) b.Render(other.AsSpan(j, Math.Min(127, other.Length - j)), 24000, j);
            Assert.True(first.AsSpan().SequenceEqual(other));
            Assert.True(first.All(v => float.IsFinite(v) && Math.Abs(v) <= 1));
            Assert.Contains(first, v => Math.Abs(v) > .03);
        }
    }

    [Fact]
    public void SeekingInsideBarRestoresSustainedVoices()
    {
        var chart = JamChart.Make("x", "Am", 7, 120, "Am G");
        var note = new JamNote(0, .8, 0, Core.DSP.VoiceKind.Keys, 60, .5);
        var media = new JamMedia([new(4, 4, 1, [note]), new(4, 4, 1, [])]);
        var stream = new JamStream(chart, media, 0, 0, 0);
        var data = new float[24512];
        stream.Render(data, 48000, 0);
        var resumed = new JamStream(chart, media, 0, .25, 0);
        var tail = new float[512];
        resumed.Render(tail, 48000, 0);
        Assert.Contains(tail, v => Math.Abs(v) > .01);
        for (int i = 0; i < tail.Length; i++) Assert.Equal(data[24000 + i], tail[i], 5);
    }

    [Fact]
    public void LoopKeepsFirstBeatAndAccelerates()
    {
        var chart = JamChart.Make("x", "Am", 2, 120, "Am G F");
        chart.First = chart.Last = 1; chart.Coach = 2;
        var stream = new JamStream(chart, null, 1, 0, 0);
        var data = new float[96500];
        stream.Render(data, 48000, 0);
        Assert.Equal(1, stream.Position.Cycles);
        Assert.Equal(125, stream.Tempo);
        Assert.Equal(1, stream.Position.Bar);
        Assert.Contains(data[96001..], v => Math.Abs(v) > .1);
    }

    [Fact]
    public void IndependentEditorsKeepEachOthersPresets()
    {
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            var a = UserSettings.Load(folder.FullName);
            var b = UserSettings.Load(folder.FullName);
            var chart = JamChart.Presets[1].Copy();
            chart.Choices[0] = "dor";
            Assert.True(a.Library.StoreJam(chart));
            Assert.True(b.Library.StoreJam(JamChart.Presets[3]));
            var c = UserSettings.Load(folder.FullName);
            Assert.Equal(2, c.Library.Jams.Count);
            Assert.Equal("dor", c.Library.Jams[1].Choices[0]);
            Assert.True(a.Library.DeleteJam(chart.Id));
            Assert.True(b.Library.Refresh());
            Assert.Single(b.Library.Jams);
        }
        finally { folder.Delete(true); }
    }
}
