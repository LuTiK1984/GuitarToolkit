using GuitarToolkit.Core.Models;
using Xunit;

namespace GuitarToolkit.Tests;

public class HarmonyTests
{
    [Fact]
    public void EveryFingeringPlaysTheWholeChordAndFitsTheChart()
    {
        int count = 0;
        for (int root = 0; root < 12; root++)
        foreach (var type in ChordLibrary.Types)
        {
            var shapes = GuitarFingering.For(root, type);
            Assert.NotEmpty(shapes);
            foreach (var shape in shapes)
            {
                count++;
                var frets = shape.Chord.Frets;
                var intervals = Enumerable.Range(0, 6).Select(shape.Pitch).Where(p => p >= 0)
                    .Select(p => (p - root + 12) % 12).Distinct().Order().ToArray();
                Assert.Equal(ChordTheory.Formulas[type], intervals);
                for (int i = 0; i < 6; i++)
                {
                    if (frets[i] <= 0) Assert.Equal(frets[i] == 0 ? '0' : 'x', shape.Fingers[i]);
                    else
                    {
                        Assert.InRange(shape.Fingers[i], '1', '4');
                        Assert.InRange(frets[i], shape.Chord.BaseFret, shape.Chord.BaseFret + 4);
                    }
                }
                foreach (var bar in shape.Bars)
                {
                    Assert.Equal(frets[bar.First], frets[bar.Last]);
                    for (int s = bar.First; s <= bar.Last; s++)
                        Assert.True(frets[s] >= bar.Fret);
                }
            }
        }
        Assert.Equal(464, count);
    }

    [Theory]
    [InlineData(12)]
    [InlineData(17)]
    [InlineData(24)]
    public void OctaveUsesFiveAdjacentFretsAndAscendsToTheNextTonic(int frets)
    {
        for (int root = 0; root < 12; root++)
        foreach (var scale in ScaleLibrary.All)
        {
            var path = Harmony.Octave(root, scale, frets);
            Assert.Equal(root, path[0].Pitch);
            Assert.Equal(scale.Intervals.Append(12), path.Select(p => p.Midi - path[0].Midi));
            Assert.All(path, point => Assert.InRange(point.Fret, 0, frets));
            Assert.InRange(path.Max(p => p.Fret) - path.Min(p => p.Fret), 0, 4);
        }
    }

    [Fact]
    public void TriadsHavePlayableShapesAndBelongToTheirScale()
    {
        for (int root = 0; root < 12; root++)
        foreach (var scale in ScaleLibrary.All)
        {
            var chords = Harmony.Triads(root, scale);
            Assert.Equal(scale.Intervals.Length == 7 ? 7 : 0, chords.Length);
            foreach (var triad in chords)
            {
                Assert.NotEmpty(GuitarFingering.For(triad.Root, triad.Type));
                Assert.All(triad.Pitches, p => Assert.True(ScaleLibrary.IsInScale(p, root, scale)));
            }
        }
        var minor = Harmony.Triads(9, ScaleLibrary.All[1]);
        Assert.Equal(new[] { "m", "dim", "Major", "m", "m", "Major", "Major" }, minor.Select(t => t.Type));
        Assert.Contains(1, Harmony.CompatibleScales("m"));
        Assert.DoesNotContain(0, Harmony.CompatibleScales("m"));
        Assert.DoesNotContain(1, Harmony.CompatibleScales("7"));
    }

    [Theory]
    [InlineData(0, 6, "♭5", false, "G♭")]
    [InlineData(0, 6, "♯4", false, "F♯")]
    [InlineData(1, 4, "3", false, "E♯")]
    [InlineData(1, 4, "3", true, "F")]
    [InlineData(9, 8, "♯5", false, "E♯")]
    public void NoteNamesRespectDegreeAndRoot(int root, int distance, string degree, bool flats, string expected)
    {
        Assert.Equal(expected, Harmony.Spell(root, distance, degree, flats));
        Assert.Equal("♯5", Harmony.Degree(8, "aug"));
        Assert.Equal("♯4", Harmony.Degree(6, scale: ScaleLibrary.All[8]));
        Assert.Equal("♭5", Harmony.Degree(6, "dim"));
    }
}
