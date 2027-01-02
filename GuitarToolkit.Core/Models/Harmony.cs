namespace GuitarToolkit.Core.Models;

public readonly record struct FretPoint(int String, int Fret, bool DropD = false)
{
    public int Midi => Harmony.OpenNote(String, DropD) + Fret;
    public int Pitch => Midi % 12;
}

public sealed record Triad(int Root, string Type, int[] Pitches);

/// <summary>Pitch classes use C=0. String zero is the low E, independent of display orientation.</summary>
public static class Harmony
{
    public static int OpenNote(int index, bool dropD) => index == 0 && dropD ? 38 : OpenMidi[index];
    internal static ReadOnlySpan<int> OpenMidi => [40, 45, 50, 55, 59, 64];
    private static readonly string[] Flats = "C D♭ D E♭ E F G♭ G A♭ A B♭ B".Split();
    private const string Letters = "CDEFGAB";
    private static readonly int[] Natural = [0, 2, 4, 5, 7, 9, 11];

    public static string Name(int pitch, bool flats) =>
        flats ? Flats[pitch] : ScaleLibrary.NoteNames[pitch].Replace('#', '♯');

    public static string Degree(int interval, string? chordType = null, ScaleDefinition? scale = null)
    {
        if (chordType == "aug" && interval == 8) return "♯5";
        if (interval == 6 && scale?.Intervals.Contains(7) == true && !scale.Intervals.Contains(5)) return "♯4";
        return ScaleLibrary.IntervalNames[interval].Replace('b', '♭');
    }

    public static string Spell(int root, int interval, string degree, bool flats)
    {
        int letter = (Letters.IndexOf(Name(root, flats)[0]) + degree[^1] - '1') % 7;
        int offset = (root + interval - Natural[letter] + 18) % 12 - 6;
        return Letters[letter] + new string(offset < 0 ? '♭' : '♯', Math.Abs(offset));
    }

    public static Triad[] Triads(int root, ScaleDefinition scale)
    {
        if (scale.Intervals.Length != 7) return [];
        return Enumerable.Range(0, 7).Select(i =>
        {
            int Pitch(int step) => (root + scale.Intervals[(i + step) % 7]) % 12;
            int[] pitches = [Pitch(0), Pitch(2), Pitch(4)];
            var intervals = pitches.Select(p => (p - pitches[0] + 12) % 12).ToArray();
            string type = ChordTheory.Formulas.First(t => t.Value.SequenceEqual(intervals)).Key;
            return new Triad(pitches[0], type, pitches);
        }).ToArray();
    }

    public static IEnumerable<int> CompatibleScales(string chordType) =>
        Enumerable.Range(0, ScaleLibrary.All.Count).Where(i =>
            ChordTheory.Formulas[chordType].All(ScaleLibrary.All[i].Intervals.Contains));

    public static FretPoint[] Octave(int root, ScaleDefinition scale, int fretCount, bool dropD = false)
    {
        int tonic = (root - OpenNote(0, dropD) % 12 + 12) % 12;
        int start = Math.Clamp(tonic - 1, 0, fretCount - 4);
        return scale.Intervals.Append(12).Select(interval =>
        {
            int midi = OpenNote(0, dropD) + tonic + interval;
            int s = 5;
            while (s > 0 && midi - OpenNote(s, dropD) < start) s--;
            return new FretPoint(s, midi - OpenNote(s, dropD), dropD);
        }).ToArray();
    }
}
