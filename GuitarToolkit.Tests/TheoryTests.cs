using GuitarToolkit.Core.DSP;
using GuitarToolkit.Core.Models;
using GuitarToolkit.Core.Services;
using System.Text.Json;
using Xunit;

namespace GuitarToolkit.Tests;

public class TheoryTests
{
    [Fact]
    public void EveryPositionIsPlayableAndCanAlsoSoundTogether()
    {
        foreach (var direction in Enum.GetValues<IntervalDirection>())
        for (int n = 0; n <= 12; n++)
        {
            var positions = IntervalShape.For(n, direction);
            Assert.NotEmpty(positions);
            foreach (var p in positions)
            {
                var (a, b) = p.Ordered(direction);
                Assert.Equal(direction == IntervalDirection.Down ? -n : n, b.Midi - a.Midi);
                Assert.InRange(a.Fret, 0, 12);
                Assert.InRange(b.Fret, 0, 12);
                Assert.InRange(Math.Abs(a.String - b.String), 0, 2);
                if (a.Fret > 0 && b.Fret > 0) Assert.InRange(Math.Abs(a.Fret - b.Fret), 0, 3);
                if (direction == IntervalDirection.Together) Assert.NotEqual(a.String, b.String);
                Assert.Contains(IntervalShape.For(n, IntervalDirection.Together), other =>
                    other.Low.Midi == p.Low.Midi && other.High.Midi == p.High.Midi);
            }
        }
    }

    [Fact]
    public void FifthOnAAndDHasSamePitchesOnLowEAndA()
    {
        var t = new IntervalTrainer();
        t.SetDirection(IntervalDirection.Together);
        Assert.Equal(new IntervalShape(new(1, 3), new(2, 5)), t.Shape);
        Assert.Contains(new IntervalShape(new(0, 8), new(1, 10)), t.Alternatives);
        var original = t.Shape;
        t.ChangeShape();
        Assert.NotEqual(original, t.Shape);
        Assert.Equal(48, t.Shape.Low.Midi);
        Assert.Equal(55, t.Shape.High.Midi);
    }

    [Fact]
    public void ReviewSurvivesPersistenceAndCountsEachQuestionOnce()
    {
        var t = new IntervalTrainer();
        Assert.False(t.Start(TrainingMode.Practice, [0, 0]));
        Assert.False(t.Start(TrainingMode.Review));
        Assert.False(t.CheckAnswer(4));
        Assert.False(t.CheckAnswer(7));
        Assert.Equal(1, t.TotalAnswers);
        var json = JsonSerializer.Serialize(new UserSettings { IntervalScores = t.Scores, FavoriteKeys = [12] });
        var saved = JsonSerializer.Deserialize<UserSettings>(json)!;
        Assert.Contains(12, saved.FavoriteKeys);
        t = new IntervalTrainer(saved.IntervalScores);
        Assert.True(t.Start(TrainingMode.Review, [0, 1]));
        Assert.Contains(7, t.Choices);
        Assert.True(t.CheckAnswer(7));
        t.Next();
        Assert.Equal(TrainingMode.Practice, t.Mode);
        Assert.Empty(t.Missed);
        Assert.Equal(50f, t.Accuracy);
    }

    [Fact]
    public void ExamIsLimitedToTenAndUsesOnlyChosenIntervals()
    {
        var t = new IntervalTrainer();
        Assert.True(t.Start(TrainingMode.Exam, [0, 12]));
        for (int i = 0; i < 10; i++)
        {
            Assert.True(t.Shape.Distance is 0 or 12);
            Assert.True(t.CheckAnswer(t.Shape.Distance));
            t.Next();
        }
        Assert.Equal(10, t.ExamCount);
        Assert.Equal(TrainingMode.Practice, t.Mode);
        Assert.True(t.Start(TrainingMode.Exam));
        Assert.Equal(0, t.ExamCount);
        Assert.Equal(10, t.TotalAnswers);
    }

    [Fact]
    public void EachKeyHasCorrectSpellingRelativeDegreesAndCapoShapes()
    {
        Assert.Equal(24, CircleKey.All.Count);
        foreach (var k in CircleKey.All)
        {
            Assert.Equal(7, k.Notes.Length);
            Assert.Equal(7, k.Notes.Select(n => n[0]).Distinct().Count());
            Assert.Equal(7, k.Shared(CircleKey.All[k.Relative]).Length);
            Assert.Equal(6, k.Chords.Count(c => c.Slot >= 0));
            Assert.Equal(6, k.Pitches.Intersect(k.Shift(1).Pitches).Count());
            Assert.Equal(k, k.Shift(12));
            for (int j = 0; j < 7; j++)
            {
                string name = k.Notes[j];
                int natural = new[] { 0, 2, 4, 5, 7, 9, 11 }["CDEFGAB".IndexOf(name[0])];
                int alteration = name.Contains('♭') ? -1 : name.Contains('♯') ? 1 : 0;
                Assert.Equal(k.Pitches[j], (natural + alteration + 12) % 12);
                var chord = k.Chords[j];
                if (chord.Slot >= 0) Assert.Equal(chord.Root, CircleKey.All[chord.Slot].Root);
                for (int fret = 0; fret <= 12; fret++)
                {
                    var shape = k.Capo(fret).Chords[j];
                    Assert.Equal(chord.Type, shape.Type);
                    Assert.Equal(chord.Root, (shape.Root + fret) % 12);
                }
            }
        }
    }

    [Fact]
    public void NaturalMinorAndPivotChordsMatchCircle()
    {
        var am = CircleKey.All[12];
        Assert.Equal(new[] { "Am", "B°", "C", "Dm", "Em", "F", "G" }, am.Chords.Select(c => c.Name));
        Assert.Equal("iv", am.Chords[3].Degree);
        Assert.Equal("v", am.Chords[4].Degree);
        var g = am.Shift(1);
        var bridge = am.Shared(g).First();
        Assert.Equal(bridge, am.Transition(g, bridge)[1]);
        var keys = CircleKey.All.Where(k => k.Has(9, "m") && k.Has(5, "Major") && k.Has(0, "Major") && k.Has(7, "Major"));
        Assert.Equal(new[] { "C", "Am" }, keys.Select(k => k.Name));
    }

    [Theory]
    [InlineData(44100)]
    [InlineData(48000)]
    [InlineData(96000)]
    public void PlaybackUsesActualPitchesAndHostRate(int sampleRate)
    {
        var pair = new IntervalTrainer().Shape;
        float a = IntervalTrainer.Frequency(48), b = IntervalTrainer.Frequency(55);
        var down = TheoryAudio.Interval(pair, IntervalDirection.Down, sampleRate);
        Assert.Equal(NoteSynth.GenerateInterval(b, a, sampleRate, .72f, .14f), down);
        var both = TheoryAudio.Interval(pair, IntervalDirection.Together, sampleRate);
        var first = NoteSynth.GenerateNote(a, sampleRate, 1.3f, .19f);
        var second = NoteSynth.GenerateNote(b, sampleRate, 1.3f, .19f);
        for (int i = 0; i < both.Length; i += 107) Assert.Equal(first[i] + second[i], both[i]);
        var key = CircleKey.All[12];
        var scale = TheoryAudio.Scale(key, sampleRate);
        var sequence = TheoryAudio.Progression(key.Chords, sampleRate);
        Assert.Equal(8 * (int)(sampleRate * .45), scale.Length);
        Assert.Equal(7 * (int)(sampleRate * .85), sequence.Length);
        Assert.InRange(sequence.Max(Math.Abs), .1f, 1f);
    }
}
