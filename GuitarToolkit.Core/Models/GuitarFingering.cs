namespace GuitarToolkit.Core.Models;

public readonly record struct Barre(int First, int Last, int Fret);

/// <summary>A playable fingering for the diagrams. Accompaniment keeps its existing default voicings.</summary>
public sealed record GuitarFingering(ChordDefinition Chord, string Fingers, Barre[] Bars)
{
    public bool Easy => Chord.Frets.Contains(0) && Chord.Frets.Max() <= 3 && Bars.Length == 0;
    public int Pitch(int s) => Chord.Frets[s] < 0 ? -1 : new FretPoint(s, Chord.Frets[s]).Pitch;

    // Six characters from low E to high E. x = muted, 0 = open. Repeated finger = barre.
    private sealed record Shape(int Root, string Frets, string Open, string? Moved = null);
    private static readonly Dictionary<string, Shape[]> Templates = new()
    {
        ["Major"] = [new(4,"022100","023100","134211"), new(9,"x02220","x01230","x12341"),
            new(2,"xx0232","xx0132","xx1243"), new(0,"x32010","x32010","x43121"), new(7,"320003","210003")],
        ["m"] = [new(9,"x02210","x02310","x13421"), new(4,"022000","023000","134111"), new(2,"xx0231","xx0231","xx1342")],
        ["7"] = [new(4,"020100","020100","131211"), new(9,"x02020","x01020","x13141"),
            new(2,"xx0212","xx0213","xx1324"), new(7,"320001","320001")],
        ["maj7"] = [new(9,"x02120","x02130","x13241"), new(4,"021100","031200","142311"),
            new(2,"xx0222","xx0111","xx1234"), new(0,"x32000","x32000","x43111")],
        ["m7"] = [new(9,"x02010","x02010","x13121"), new(4,"020000","020000","131111"), new(2,"xx0211","xx0211","xx1322")],
        ["sus2"] = [new(9,"x02200","x01200","x13411"), new(2,"xx0230","xx0120","xx1341"), new(4,"024400","013400")],
        ["sus4"] = [new(9,"x02230","x01230","x12341"), new(4,"022200","012300","123411"), new(2,"xx0233","xx0123","xx1234")],
        ["dim"] = [new(9,"x0121x","x0132x","x1243x"), new(2,"xx0131","xx0132","xx1243"), new(4,"01x0xx","01x0xx")],
        ["aug"] = [new(4,"032110","032110"), new(4,"xx2110","xx3210","xx4321"),
            new(9,"x0322x","x0321x","x1432x"), new(2,"xx0332","xx0231","xx1342")]
    };

    public static GuitarFingering[] For(int root, string type)
    {
        var variants = new List<GuitarFingering>();
        foreach (var shape in Templates[type])
        {
            for (int offset = (root - shape.Root + 12) % 12; offset <= 16; offset += 12)
            {
                var fingers = offset == 0 ? shape.Open : shape.Moved;
                if (fingers == null) continue;
                var frets = shape.Frets.Select(c => c == 'x' ? -1 : c - '0' + offset).ToArray();
                if (frets.Max() > 19 || variants.Any(v => v.Chord.Frets.SequenceEqual(frets))) continue;
                var bars = new List<Barre>();
                foreach (char finger in "1234")
                {
                    int first = fingers.IndexOf(finger), last = fingers.LastIndexOf(finger);
                    if (last > first) bars.Add(new(first, last, frets[first]));
                }
                int start = frets.Contains(0) ? 1 : frets.Where(f => f > 0).Min();
                variants.Add(new(new ChordDefinition(ScaleLibrary.NoteNames[root], type, frets, start), fingers, bars.ToArray()));
            }
        }
        return variants.OrderBy(v => v.Chord.BaseFret).ThenBy(v => v.Chord.Frets.Max()).ToArray();
    }
}
