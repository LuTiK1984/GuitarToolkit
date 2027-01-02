using GuitarToolkit.Core.Jam;
using Xunit;

namespace GuitarToolkit.Tests;

public class JamNotationTests
{
    [Fact]
    public void TextAndBuilderRoundTripWithoutChangingMeter()
    {
        Assert.Equal<string>(["Am", "F", "C", "G"], JamNotation.Parse("am F, C G", _ => 4));
        var bars = JamNotation.Parse("| Am | F | C G | % | Dm:3 E7 | NC |", _ => 4);
        Assert.Equal<string>(["Am", "F", "C G", "C G", "Dm:3 E7:1", "—"], bars);
        Assert.Equal(bars, JamNotation.Parse(JamNotation.Format(bars), _ => 4));
        Assert.Equal(new JamChange("E7", 3, 1), JamNotation.Read(bars[4], 4)[1]);
        Assert.Equal<string>(["C G"], JamNotation.Parse("%", _ => 4, 1, "C G"));
        Assert.Equal<string>(["Am", "F", "C G", "C G", "Dm:3 E7:1"],
            JamNotation.Parse("| Am | F |\r\n| C G | % |\nDm:3 E7:1", _ => 4));
    }

    [Theory]
    [InlineData("| C | | G |")]
    [InlineData("Am BadChord")]
    [InlineData("% C")]
    [InlineData("| Am:5 |")]
    [InlineData("| Am:2 E:1 |")]
    [InlineData("| Am:0 E |")]
    [InlineData("| C E G |")]
    [InlineData("C/D/E")]
    [InlineData("| C % |")]
    public void InvalidInputIsRejected(string line) =>
        Assert.Throws<FormatException>(() => JamNotation.Parse(line, _ => 4));

    [Theory]
    [InlineData("4/4", "C:3 G/B:1", .75)]
    [InlineData("6/8", "C G/B", .5)]
    [InlineData("7/8", "C:3 G/B:4", 3d / 7)]
    public void VoicesRespectTheBoundaryAndInversion(string meter, string bar, double split)
    {
        for (int genre = 0; genre < JamChart.Genres.Length; genre++)
        {
            var chart = new JamChart { Bars = [bar], Meter = meter, Genre = genre };
            var notes = JamArrangement.Build(chart)[0].Notes;
            Assert.DoesNotContain(notes, n => n.Track > 0 && n.At < split && n.At + n.Duration > split + 1e-8);
            var bass = notes.First(n => n.At >= split && n.Track == 1);
            Assert.Equal(11, bass.Midi % 12);
            Assert.InRange(bass.At, split, split + .01);
            Assert.Contains(notes, n => n.Track == 3 && n.At >= split && n.Midi % 12 == 7);
        }
    }

    [Fact]
    public void TranspositionAndRestKeepTheBeatGrid()
    {
        var chart = new JamChart { Key = "C", Bars = ["C/E:3 G7:1", "— F"] };
        chart.Transpose("D");
        Assert.Equal<string>(["D/F♯:3 A7:1", "— G"], chart.Bars);
        Assert.DoesNotContain(JamArrangement.Build(chart)[1].Notes, n => n.Track != 0 && n.At < .5);
        Assert.Equal(9, JamTheory.Analyze(chart, 0).Next!.Root);
        chart.Transpose("Dm");
        Assert.StartsWith("Dm/F:3", chart.Bars[0]);
    }

    [Fact]
    public void CircleUsesChordSpellingAndDropDMatchesScalePositions()
    {
        Assert.Equal<string>(["E", "G♯", "B", "D"], JamTheory.ChordNotes(JamChord.Parse("E7")!));
        Assert.Equal<string>(["C", "E♭", "G♭", "B𝄫"], JamTheory.ChordNotes(JamChord.Parse("Cdim7")!).Select(n => n.Replace("♭♭", "𝄫")));
        foreach (var key in GuitarToolkit.Core.Models.CircleKey.All)
        {
            foreach (var chord in key.Chords) Assert.NotNull(JamChord.Parse(chord.Name));
            var scale = GuitarToolkit.Core.Models.Harmony.Octave(key.Root, key.Scale, 24, true);
            Assert.Equal(key.Pitches.Append(key.Root), scale.Select(p => p.Pitch));
            foreach (var p in scale) Assert.Equal(p.Pitch, (JamTheory.OpenString(5 - p.String, true) + p.Fret) % 12);
        }
    }

    [Fact]
    public void PairAcrossEndPlaysOnlyLastAndFirst()
    {
        var chart = JamChart.Presets[0].Copy();
        chart.First = 7; chart.Last = 0; chart.Tempo = 120;
        Assert.Equal(2, chart.Length);
        Assert.False(chart.Contains(1));
        var stream = new JamStream(chart, null, 7, 0, 0);
        float[] audio = new float[96000];
        stream.Render(audio, 48000, 0);
        stream.Render(new float[64], 48000, 96000);
        Assert.Equal(0, stream.Position.Bar);
        stream.Render(audio, 48000, 96064);
        Assert.Equal(7, stream.Position.Bar);
        Assert.Equal(1, stream.Position.Cycles);
    }
}
