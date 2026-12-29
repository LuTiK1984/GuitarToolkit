namespace GuitarToolkit.Core.Models;

public sealed record KeyChord(int Root, string Type, string Name, string Degree, int[] Pitches)
{
    public int Slot => Type switch
    {
        "Major" => Root * 7 % 12,
        "m" => (Root + 3) * 7 % 12 + 12,
        _ => -1
    };

    public static string Suffix(string type) => type switch { "Major" => "", "dim" => "°", _ => type };
}

/// <summary>Slots 0..11 are majors in fifths order. Slots 12..23 are their relative natural minors.</summary>
public sealed class CircleKey
{
    private static readonly string[] MajorDegrees = ["I", "ii", "iii", "IV", "V", "vi", "vii°"];
    private static readonly string[] MinorDegrees = ["i", "ii°", "III", "iv", "v", "VI", "VII"];
    private static readonly string[] Syllables = ["До", "Ре", "Ми", "Фа", "Соль", "Ля", "Си"];
    public static IReadOnlyList<CircleKey> All { get; } = Enumerable.Range(0, 24).Select(i => new CircleKey(i)).ToArray();

    public int Slot { get; }
    public bool Minor => Slot >= 12;
    public int Index => Slot % 12;
    public int Root => (Index * 7 + (Minor ? 9 : 0)) % 12;
    public int Relative => (Slot + 12) % 24;
    public string Name => Notes[0] + (Minor ? "m" : "");
    public string Title => Syllables["CDEFGAB".IndexOf(Name[0])] + Notes[0][1..] + (Minor ? " минор" : " мажор");
    public string Signature { get; }
    public string[] Notes { get; }
    public int[] Pitches { get; }
    public KeyChord[] Chords { get; }
    public ScaleDefinition Scale => ScaleLibrary.All[Minor ? 1 : 0];

    private CircleKey(int slot)
    {
        Slot = slot;
        int signs = CircleOfFifths.KeySignatures[Index];
        var order = signs > 0 ? "FCGDAEB" : "BEADGCF";
        Signature = signs == 0 ? "Без знаков" :
            string.Join("  ", order.Take(Math.Abs(signs)).Select(c => c + (signs > 0 ? "♯" : "♭")));
        Notes = Scale.Intervals.Select(d => Harmony.Spell(Root, d, Harmony.Degree(d), signs < 0)).ToArray();
        Pitches = Scale.Intervals.Select(d => (Root + d) % 12).ToArray();
        Chords = Harmony.Triads(Root, Scale).Select((t, i) => new KeyChord(t.Root, t.Type,
            Notes[i] + KeyChord.Suffix(t.Type), (Minor ? MinorDegrees : MajorDegrees)[i], t.Pitches)).ToArray();
    }

    public CircleKey Shift(int fifths) => All[((Index + fifths) % 12 + 12) % 12 + (Minor ? 12 : 0)];
    public CircleKey Capo(int fret) => Shift(-7 * fret);

    public bool Has(int pitch, string type) => Chords.Any(c => c.Root == pitch && c.Type == type);
    public KeyChord[] Shared(CircleKey other) => Chords.Where(c => other.Has(c.Root, c.Type)).ToArray();

    public KeyChord[] Transition(CircleKey other, KeyChord? bridge)
    {
        var shared = Shared(other);
        var pivot = shared.FirstOrDefault(c => c == bridge)
            ?? shared.FirstOrDefault(c => c.Root != Root && c.Root != other.Root) ?? Chords[3];
        return [Chords[0], pivot, other.Chords[4], other.Chords[0]];
    }
}
