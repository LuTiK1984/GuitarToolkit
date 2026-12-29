namespace GuitarToolkit.Core.Models;

public enum IntervalDirection { Up, Down, Together }

public readonly record struct IntervalShape(FretPoint Low, FretPoint High)
{
    public int Distance => High.Midi - Low.Midi;

    public (FretPoint First, FretPoint Second) Ordered(IntervalDirection direction) =>
        direction == IntervalDirection.Down ? (High, Low) : (Low, High);

    private static readonly IntervalShape[][] Simultaneous = Enumerable.Range(0, 13)
        .Select(n => Generate(n, true).ToArray()).ToArray();

    // A melodic question can always be switched to simultaneous playback without transposing.
    private static readonly IntervalShape[][] Melodic = Enumerable.Range(0, 13)
        .Select(n => Generate(n, false).Where(p => p.Low.String != p.High.String ||
            Simultaneous[n].Any(x => x.Low.Midi == p.Low.Midi)).ToArray()).ToArray();

    public static IReadOnlyList<IntervalShape> For(int semitones, IntervalDirection direction) =>
        (direction == IntervalDirection.Together ? Simultaneous : Melodic)[semitones];

    private static IEnumerable<IntervalShape> Generate(int n, bool together)
    {
        for (int s = 0; s < 6; s++)
        for (int f = 0; f <= 12; f++)
        for (int t = s; t <= Math.Min(5, s + 2); t++)
        {
            var low = new FretPoint(s, f);
            int g = low.Midi + n - Harmony.OpenMidi[t];
            if (g is < 0 or > 12 || t == s && (together || n is 0 or > 3)) continue;
            int span = Math.Abs(g - f);
            if (g == 0 || f == 0 ? Math.Max(g, f) > 5 : span > 3) continue;
            if (n == 0 && g != 0) continue;
            if (t - s == 2 && (n < 8 || span == 3 && Math.Min(g, f) < 4)) continue;
            yield return new(low, new(t, g));
        }
    }

    // Prefer compact shapes, neighbouring strings for fifths and skipped strings for octaves.
    internal int Weight
    {
        get
        {
            int strings = High.String - Low.String, shift = High.Fret - Low.Fret;
            int start = Math.Min(Low.Fret, High.Fret);
            int score = (start == 0 ? 2 : 3) + (Math.Abs(shift) <= 2 ? 3 : 0) + (start <= 7 ? 1 : 0);
            if (strings == 1) score += Distance == 7 && shift == 2 ? 7 : 2;
            if (strings == 0 && Distance <= 2) score += 7;
            if (strings == 2 && Distance >= 9) score += 4;
            return score * score;
        }
    }
}

public record IntervalScore(int Total = 0, int Correct = 0, bool Missed = false)
{
    public IntervalScore Add(bool correct) => new(Total + 1, Correct + (correct ? 1 : 0), !correct);
}

public enum TrainingMode { Practice, Review, Exam }
