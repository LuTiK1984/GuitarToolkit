using GuitarToolkit.Core.Jam;
using System.Text.Json.Serialization;

namespace GuitarToolkit.Core.Models;

public sealed partial record ComposerScore
{
    [JsonIgnore] public int Beats => BeatsFor(Meter);
    private static int BeatsFor(int meter) => meter switch { 0 => 4, 1 => 3, 2 => 6, _ => 0 };

    public string Symbols(int index) => Bars[index].Symbols ?? Name(Resolve(Bars[index].Roman));
    public JamChange[] Changes(int index) => JamNotation.Read(Symbols(index), Beats);
    public JamChord? AtTick(int index, int tick = 0)
    {
        int beat = tick * Beats / Ticks;
        return JamChord.Parse(Changes(index).Last(c => c.Beat <= beat).Symbol);
    }

    public bool FitsMeter(int meter)
    {
        if (BeatsFor(meter) == 0) return false;
        try
        {
            foreach (var b in Bars)
                if (b.Symbols is { } s) JamNotation.Decode(s, BeatsFor(meter));
            return true;
        }
        catch (FormatException) { return false; }
    }

    private ScoreBar WithHarmony(ScoreBar bar, string text)
    {
        var changes = JamNotation.Decode(text, Beats);
        var chord = changes.Select(c => JamChord.Parse(c.Symbol)).FirstOrDefault(c => c != null);
        string degree = Palette[0].Degree;
        if (chord != null)
        {
            var match = Palette.FirstOrDefault(c => Pitch(c) == chord.Root &&
                (c.ChordType == "Major" ? "" : c.ChordType) == chord.Quality);
            if (match != null && changes.Length == 1 && chord.Bass == null &&
                Name(match).Replace("°", "dim").Replace("+", "aug") == chord.Label)
                return bar.WithDegree(match.Degree);
            // One model token per bar. Never reconstruct playback from this approximation.
            degree = match?.Degree ?? Palette.FirstOrDefault(c => Pitch(c) == chord.Root)?.Degree
                ?? JamTheory.Roman(JamChord.Parse(Tonic + (ProgressionBuilder.AllModes[Mode].Scale.Contains(4) ? "" : "m"))!, chord);
        }
        return bar with { Roman = degree, Symbols = JamNotation.Encode(changes) };
    }

    // Only commit once all symbols are valid. Notes and locks stay with their bar.
    public void ReplaceHarmony(IReadOnlyList<string> bars)
    {
        if (bars.Count is < 1 or > 16) throw new FormatException("В эскизе от 1 до 16 тактов.");
        var result = new List<ScoreBar>(bars.Count);
        for (int i = 0; i < bars.Count; i++)
        {
            var prior = i < Bars.Count ? Bars[i] : new ScoreBar(Palette[0].Degree, false, []);
            if (i < Bars.Count && JamNotation.Encode(Changes(i)) == bars[i]) result.Add(prior);
            else result.Add(WithHarmony(prior, bars[i]));
        }
        Bars = result;
    }
}
