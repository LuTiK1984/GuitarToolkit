using GuitarToolkit.Core.DSP;
using GuitarToolkit.Core.Generation;
using GuitarToolkit.Core.Models;
using Xunit;

namespace GuitarToolkit.Tests;

public class ComposerTests
{
    [Theory]
    [InlineData("bVI", "G#", "Major")]
    [InlineData("bVII", "A#", "Major")]
    [InlineData("ii°", "D", "dim")]
    [InlineData("ii", "D", "m")]
    [InlineData("i", "C", "m")]
    [InlineData("III+", "E", "aug")]
    public void AccidentalAndQualitySurviveMapping(string symbol, string root, string type)
    {
        var step = ProgressionInspirationService.ResolveChord(symbol, "C", ProgressionBuilder.GetDiatonicChords("C", 0));
        Assert.Equal((symbol, root, type), (step.Degree, step.Root, step.ChordType));
    }

    private sealed class Ideas : IProgressionNextTokenModel
    {
        public List<string[]> Contexts { get; } = [];
        public ProgressionModelOutput PredictNext(ProgressionModelInput input)
        {
            Contexts.Add(input.PreviousRomanNumerals.ToArray());
            return new() { IsAvailable = true, NextTokenProbabilities = [new("bVI", 1)] };
        }
    }

    private sealed class Phrase : IMelodyNextTokenModel
    {
        public List<MelodyModelInput> Requests { get; } = [];
        public MelodyModelOutput PredictNext(MelodyModelInput input)
        {
            Requests.Add(input);
            return new() { IsAvailable = true, NextTokenProbabilities = [new(input.PreviousPhraseTokens.Count == 0 ? "D:5:4:1/4" : "<EOS>", .9), new("D:2:4:1/4", .1)] };
        }
    }

    [Fact]
    public void LockedBarsBecomeContextAndAreNotRegenerated()
    {
        var score = new ComposerScore();
        score.Bars = [score.CreateBar(0) with { Locked = true }, score.CreateBar(5), score.CreateBar(3) with { Locked = true }, score.CreateBar(0)];
        var model = new Ideas();
        ComposerGenerator.Ideas(score, model, default);
        Assert.Equal(2, model.Contexts.Count);
        Assert.Equal(new[] { "i", "bVI", "iv" }, model.Contexts[1]);
        Assert.Equal(new[] { "i", "bVI", "iv", "bVI" }, score.Bars.Select(b => b.Roman));
    }

    [Fact]
    public void MelodyUsesEditedProgressionAndNeverLoopsAfterEos()
    {
        var score = new ComposerScore { TopK = 1 };
        score.Bars = Enumerable.Range(0, 7).Select(score.CreateBar).ToList();
        var model = new Phrase();
        ComposerGenerator.Melody(score, model, default);
        Assert.Equal(new[] { 4, 4, 2, 2, 1, 1 }, model.Requests.Select(m => m.Bars));
        Assert.Equal(new[] { "i", "ii°", "III", "iv" }, model.Requests[0].ProgressionRomanNumerals);
        Assert.Equal(new[] { "v", "VI" }, model.Requests[2].ProgressionRomanNumerals);
        Assert.Equal(new ScoreNote(64, 0, 4), Assert.Single(score.Bars[0].Notes));
        Assert.Empty(score.Bars[1].Notes);
        Assert.Empty(score.Bars[3].Notes);
    }

    [Fact]
    public void OctaveAndRestsArePreservedInPlayback()
    {
        var score = new ComposerScore { Root = 9, Tempo = 120 };
        score.Bars = [score.CreateBar(0)];
        score.PutPhrase(0, 1, [new("R:1/4", "", "R", 1, true), new("D:8:4:1/4", "", "8", 1, false)]);
        Assert.Equal(new ScoreNote(69, 4, 4), Assert.Single(score.Bars[0].Notes));
        foreach (int rate in new[] { 44100, 48000 })
        {
            var samples = ComposerAudio.Render(score, ScorePart.Melody, rate);
            Assert.Equal(2 * rate, samples.Length);
            Assert.True(samples.Take(rate / 2).All(x => x == 0));
            Assert.Contains(samples.Skip(rate / 2).Take(rate / 2), x => Math.Abs(x) > .01);
            Assert.True(samples.Skip(rate).All(x => x == 0));
        }
    }

    [Fact]
    public void AllSupportedModesHavePlayableShapes()
    {
        var score = new ComposerScore();
        for (int root = 0; root < 12; root++)
            for (int mode = 0; mode < ProgressionBuilder.AllModes.Length; mode++)
            {
                score.Root = root; score.Mode = mode;
                foreach (var step in score.Palette.Concat(ProgressionVocabulary.Default.ProgressionTokens.Select(score.Resolve)))
                    Assert.NotNull(ComposerScore.Shape(step));
            }
    }

    [Fact]
    public void InvalidDictionaryCannotSilentlyUseDefault()
    {
        var file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, "{}");
            Assert.Throws<InvalidDataException>(() => MelodyVocabulary.LoadChecked(file));
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void BothBundledOnnxModelsProduceFiniteDistributions()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "GuitarToolkit.sln"))) dir = dir.Parent;
        Assert.NotNull(dir);
        string FileInModels(string file) => Path.Combine(dir.FullName, "GuitarToolkit.UI", "Models", file);
        using var idea = new OnnxProgressionModel(FileInModels("ProgressionNextTokenModel.onnx"));
        using var melody = new OnnxMelodyPhraseModel(FileInModels("MelodyPhraseTransformer.onnx"),
            MelodyVocabulary.LoadChecked(FileInModels("MelodyPhraseTransformer.vocab.json")));
        var a = idea.PredictNext(new() { PreviousRomanNumerals = ["i", "VI"] });
        var m = melody.PredictNext(new() { ProgressionRomanNumerals = ["i", "ii°"], Bars = 2 });
        Assert.True(a.IsAvailable, a.Status);
        Assert.True(m.IsAvailable, m.Status);
        Assert.Equal(1d, a.NextTokenProbabilities.Sum(t => t.Probability), 6);
        Assert.Equal(1d, m.NextTokenProbabilities.Sum(t => t.Probability), 6);
    }
}
