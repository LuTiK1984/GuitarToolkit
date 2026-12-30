using GuitarToolkit.Core.Models;

namespace GuitarToolkit.Core.Generation;

public static class ComposerGenerator
{
    // Locked bars become context for subsequent predictions, even in the middle of a phrase.
    public static void Ideas(ComposerScore score, IProgressionNextTokenModel model, CancellationToken cancel)
    {
        var prefix = new List<string>();
        var sampler = new TemperatureSampler();
        for (int i = 0; i < score.Bars.Count; i++)
        {
            cancel.ThrowIfCancellationRequested();
            var bar = score.Bars[i];
            if (!bar.Locked)
            {
                var output = model.PredictNext(new ProgressionModelInput
                {
                    Mode = score.ModelMode,
                    Style = ComposerScore.Styles[score.Style],
                    Mood = ComposerScore.Moods[score.Mood],
                    PreviousRomanNumerals = prefix.ToArray()
                });
                if (!output.IsAvailable || output.NextTokenProbabilities.Count == 0)
                    throw new InvalidOperationException(output.Status);
                var token = sampler.Sample(output.NextTokenProbabilities, score.Variation / 66d, score.TopK, Random.Shared);
                score.Bars[i] = bar = bar with { Roman = token };
            }
            prefix.Add(bar.Roman);
        }
    }

    public static void Melody(ComposerScore score, IMelodyNextTokenModel model, CancellationToken cancel)
    {
        var service = new MelodyGenerationService(model);
        // Only 1-, 2- and 4-bar requests have vocabulary entries.
        for (int i = 0; i < score.Bars.Count;)
        {
            cancel.ThrowIfCancellationRequested();
            int count = score.Bars.Count - i >= 4 ? 4 : score.Bars.Count - i >= 2 ? 2 : 1;
            var phrase = service.Generate(new MelodyGenerationRequest
            {
                RootNote = score.Tonic,
                Mode = score.ModelMode,
                Style = ComposerScore.Styles[score.Style],
                Mood = ComposerScore.Moods[score.Mood],
                Bars = count,
                NoteCount = count switch { 4 => "NOTE_COUNT_DENSE", 2 => "NOTE_COUNT_8_12", _ => "NOTE_COUNT_4_6" },
                Meter = ComposerScore.Meters[score.Meter],
                Temperature = score.Variation / 66d,
                TopK = score.TopK,
                UseMusicalGuards = score.TopK != 1,
                ProgressionRomanNumerals = score.Bars.Skip(i).Take(count).Select(b => b.Roman).ToArray()
            }, cancel);
            if (!phrase.UsedPrimaryModel) throw new InvalidOperationException(phrase.ModelStatus);
            score.PutPhrase(i, count, phrase.Events);
            i += count;
        }
    }
}
