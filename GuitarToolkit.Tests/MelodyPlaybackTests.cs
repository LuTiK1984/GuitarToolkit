using GuitarToolkit.Core.DSP;
using GuitarToolkit.Core.Generation;
using GuitarToolkit.Core.Models;
using Xunit;

namespace GuitarToolkit.Tests;

public class MelodyPlaybackTests
{
    [Theory]
    [InlineData(0, 4, 1)]
    [InlineData(1, 7, 5)]
    [InlineData(2, 16, 1)]
    public void BundledModelFillsEveryRequestedBar(int meter, int count, int topK)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "GuitarToolkit.sln"))) root = root.Parent;
        var prefix = Path.Combine(root!.FullName, "GuitarToolkit.UI", "Models", "MelodyPhraseTransformer.");
        using var model = new OnnxMelodyPhraseModel(prefix + "onnx", MelodyVocabulary.LoadChecked(prefix + "vocab.json"));
        var score = new ComposerScore { Meter = meter, TopK = topK };
        score.Bars = Enumerable.Range(0, count).Select(i => score.CreateBar(i % 7)).ToList();
        ComposerGenerator.Melody(score, model, default);
        var audio = ComposerAudio.Render(score, ScorePart.Melody, 44100);
        for (int i = 0; i < score.Bars.Count; i++)
        {
            var bar = score.Bars[i];
            Assert.NotEmpty(bar.Notes);
            int next = 0;
            foreach (var note in bar.Notes)
            {
                Assert.InRange(note.Start, next, score.Ticks - 1);
                Assert.InRange(note.Length, 1, score.Ticks - note.Start);
                next = note.Start + note.Length;
            }
            Assert.Contains(audio.Skip(i * audio.Length / count).Take(audio.Length / count), x => Math.Abs(x) > .01);
        }
    }

    private sealed class Model(params ModelTokenProbability[] output) : IMelodyNextTokenModel
    {
        public MelodyModelOutput PredictNext(MelodyModelInput input) => new()
        {
            IsAvailable = true, NextTokenProbabilities = output
        };
    }

    [Fact]
    public void RestAndEarlyEndCannotEraseEntireBars()
    {
        var service = new MelodyGenerationService(new Model(new("<EOS>", .9), new("R:1/2", .09), new("D:5:4:1/4", .01)));
        var phrase = service.Generate(new() { Bars = 4, TopK = 1, UseMusicalGuards = false });
        Assert.Equal(16, phrase.Events.Sum(e => e.Beats));
        Assert.Equal(4, phrase.Events.Count(e => e.IsRest));
        Assert.Equal(8, phrase.Events.Count(e => !e.IsRest));
    }

    [Fact]
    public void InvalidModelDoesNotReplaceScoreWithSilence()
    {
        var score = new ComposerScore();
        score.Bars.Add(score.CreateBar(0));
        Assert.Throws<InvalidDataException>(() => ComposerGenerator.Melody(score,
            new Model(new ModelTokenProbability("<EOS>", 1)), default));
        Assert.NotEmpty(score.Bars[0].Notes);
    }

    [Fact]
    public void OldSketchOverlapsAreRepairedWithoutShiftingAttacks()
    {
        var score = new ComposerScore { Tempo = 0, Bars = [new("i", false,
            [new(64, 13, 8), new(55, 9, 6), new(66, 16, 2)])] };
        score.Normalize();
        Assert.Equal(new[] { new ScoreNote(55, 9, 4), new ScoreNote(64, 13, 3) }, score.Bars[0].Notes);
        Assert.True(score.Tempo > 0);
    }

    [Fact]
    public void DeviceClockExcludesQueuedFramesAndLoopsWithoutGaps()
    {
        var clip = new SampleSequence([1, 2, 3]) { Loop = true };
        var block = new float[8];
        Assert.Equal(8, clip.Read(block, 125));
        Assert.Equal(new float[] { 1, 2, 3, 1, 2, 3, 1, 2 }, block);
        Assert.Equal(0, clip.Position(100));
        Assert.Equal(1, clip.Position(126));
        Assert.Equal(0, clip.Position(128));
        Assert.Equal(2, clip.Position());
        clip.Loop = false;
        Assert.Equal(1, clip.Read(block, 133));
        Assert.Equal(2, clip.Position(133));
        Assert.Equal(3, clip.Position(134));
        Assert.Equal(0, clip.Read(block));
    }

    [Theory]
    [InlineData(44100)]
    [InlineData(48000)]
    public void RenderedAttacksAndPitchMatchMidiAtUnevenTempo(int rate)
    {
        var score = new ComposerScore { Tempo = 119, Bars = [new("i", false,
            [new(69, 1, 3), new(72, 6, 5), new(64, 11, 5)])] };
        float[] audio = ComposerAudio.Render(score, ScorePart.Melody, rate);
        int At(int tick) => (int)Math.Round(tick * 15d * rate / 119);
        int end = 0;
        foreach (var n in score.Bars[0].Notes)
        {
            int start = At(n.Start);
            Assert.True(audio.AsSpan(end, start - end).IndexOfAnyExcept(0f) < 0);
            Assert.True(audio[start + 1] > 0);
            end = At(n.Start + n.Length);
            int crossings = 0;
            for (int j = start + 1; j < end; j++)
                if (audio[j - 1] < 0 && audio[j] >= 0) crossings++;
            double hz = crossings * (double)rate / (end - start);
            Assert.InRange(Math.Abs(hz - IntervalTrainer.Frequency(n.Midi)), 0, 3);
        }
    }
}
