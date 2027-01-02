using GuitarToolkit.Core.Generation;
using GuitarToolkit.Core.Jam;
using System.Text.Json.Serialization;

namespace GuitarToolkit.Core.Models;

// Positions and lengths are in sixteenths. Silence is a gap, never a repeated note.
public record ScoreNote(int Midi, int Start, int Length);
public record ScoreBar(string Roman, bool Locked, List<ScoreNote> Notes)
{
    // Roman is also the fixed-width context passed to the existing generators.
    // Preserve the actual played changes separately when a degree is insufficient.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Symbols { get; init; }
    public ScoreBar WithDegree(string degree) => this with { Roman = degree, Symbols = null };
}
public record SavedSketch(string Name, ComposerScore Score)
{
    public Guid Id { get; init; } = Guid.NewGuid();
}

public sealed partial record ComposerScore
{
    public int Root { get; set; } = 9;
    public int Mode { get; set; } = 1;
    public int Tempo { get; set; } = 96;
    public int Meter { get; set; }
    public int Style { get; set; }
    public int Mood { get; set; }
    public int TopK { get; set; } = 5;
    public int Variation { get; set; } = 57;
    public int ChordVolume { get; set; } = 75;
    public int NoteVolume { get; set; } = 85;
    public List<ScoreBar> Bars { get; set; } = [];
    [JsonIgnore] public int Ticks => Meter == 0 ? 16 : 12;
    [JsonIgnore] public string Tonic => ProgressionBuilder.AllRoots[Root];
    [JsonIgnore] public ProgressionStep[] Palette => ProgressionBuilder.GetDiatonicChords(Tonic, Mode);
    [JsonIgnore] public double Seconds => 15.0 * Ticks / Tempo;
    public static readonly string[] Meters = ["4/4", "3/4", "6/8"];
    public static readonly string[] Styles = ["Rock", "Metal", "Pop", "Ambient", "Blues"];
    public static readonly string[] Moods = ["Dark", "Epic", "Bright", "Calm", "Tense"];
    [JsonIgnore]
    public string ModelMode => Mode switch
    {
        0 or 5 or 7 or 9 => "Major",
        4 => "Dorian",
        6 => "Phrygian",
        2 => "HarmonicMinor",
        _ => "NaturalMinor"
    };
    public ComposerScore Copy() => this with { Bars = Bars.Select(b => b with { Notes = [.. b.Notes] }).ToList() };
    public ProgressionStep Resolve(string roman) => ProgressionInspirationService.ResolveChord(roman, Tonic, Palette);
    public static string Name(ProgressionStep chord) => chord.Root.Replace("#", "♯") +
        (chord.ChordType switch { "Major" => "", "dim" => "°", "aug" => "+", _ => chord.ChordType });
    public static int Pitch(ProgressionStep chord) => Array.IndexOf(ProgressionBuilder.AllRoots.ToArray(), chord.Root);
    public static GuitarFingering Shape(ProgressionStep c) => GuitarFingering.For(Pitch(c), c.ChordType)[0];
    public static int[] Tones(ProgressionStep c) =>
        ChordTheory.Formulas[c.ChordType]
        .Select(n => (Pitch(c) + n) % 12).ToArray();

    public ScoreBar CreateBar(int degree)
    {
        var mode = ProgressionBuilder.AllModes[Mode];
        int i = degree % mode.Scale.Length;
        var notes = new List<ScoreNote>();
        int time = 0;
        foreach (var (step, length) in new[] { (0, 2), (2, 2), (4, 4), (3, 2), (2, Ticks - 10) })
        {
            int k = i + step + (i < 4 ? mode.Scale.Length : 0);
            notes.Add(new(36 + Root + mode.Scale[k % mode.Scale.Length] + 12 * (k / mode.Scale.Length), time, length));
            time += length;
        }
        return new(mode.Roman[i], false, notes);
    }

    public void ChangeKey(int root, int mode)
    {
        var before = ProgressionBuilder.AllModes[Mode];
        var after = ProgressionBuilder.AllModes[mode];
        for (int i = 0; i < Bars.Count; i++)
        {
            var bar = Bars[i];
            int d = Array.IndexOf(before.Roman, bar.Roman);
            if (bar.Symbols is { } symbols)
            {
                var changes = JamNotation.Read(symbols, Beats);
                string moved = root == Root ? symbols : JamNotation.Encode(changes.Select(c =>
                    c with { Symbol = JamChord.Parse(c.Symbol)?.Move(root - Root) ?? c.Symbol }).ToArray());
                Bars[i] = bar with { Symbols = moved };
            }
            else if (mode != Mode && d >= 0) Bars[i] = bar with { Roman = after.Roman[d % after.Roman.Length] };
            for (int j = 0; j < bar.Notes.Count; j++)
            {
                var n = bar.Notes[j];
                int k = Array.IndexOf(before.Scale, (n.Midi - Root + 120) % 12);
                int change = mode != Mode && k >= 0 && k < after.Scale.Length ? after.Scale[k] - before.Scale[k] : 0;
                bar.Notes[j] = n with { Midi = Math.Clamp(n.Midi + root - Root + change, 0, 127) };
            }
        }
        Root = root;
        Mode = mode;
        for (int i = 0; i < Bars.Count; i++)
            if (Bars[i].Symbols is { } manual) Bars[i] = WithHarmony(Bars[i], manual);
    }

    // Older sketches could contain events crossing into the next editable
    // bar. Keep each attack, but end it before the next note or bar line.
    public void Normalize()
    {
        Root = Math.Clamp(Root, 0, 11);
        Mode = Math.Clamp(Mode, 0, ProgressionBuilder.AllModes.Length - 1);
        Meter = Math.Clamp(Meter, 0, Meters.Length - 1);
        Style = Math.Clamp(Style, 0, Styles.Length - 1);
        Mood = Math.Clamp(Mood, 0, Moods.Length - 1);
        Tempo = Math.Clamp(Tempo, 35, 260);
        TopK = Math.Clamp(TopK, 1, 16);
        Variation = Math.Clamp(Variation, 0, 100);
        ChordVolume = Math.Clamp(ChordVolume, 0, 100);
        NoteVolume = Math.Clamp(NoteVolume, 0, 100);
        Bars ??= [];
        for (int i = 0; i < Bars.Count; i++)
        {
            var bar = Bars[i];
            if (bar == null || string.IsNullOrWhiteSpace(bar.Roman))
                bar = Bars[i] = CreateBar(0) with { Notes = bar?.Notes ?? [] };
            if (bar.Symbols is { } symbols)
            {
                try { JamNotation.Decode(symbols, Beats); }
                catch (FormatException) { bar = bar.WithDegree(bar.Roman); }
            }
            var notes = (bar.Notes ?? []).Where(n => n != null && n.Start >= 0 && n.Start < Ticks && n.Length > 0)
                .OrderBy(n => n.Start).DistinctBy(n => n.Start).ToList();
            for (int j = 0; j < notes.Count; j++)
            {
                var note = notes[j];
                int end = j + 1 == notes.Count ? Ticks : notes[j + 1].Start;
                notes[j] = note with { Midi = Math.Clamp(note.Midi, 0, 127), Length = Math.Min(note.Length, end - note.Start) };
            }
            Bars[i] = bar with { Notes = notes };
        }
    }

    public void SetMeter(int meter)
    {
        if (!FitsMeter(meter)) throw new ArgumentException("Длительности не подходят к размеру.", nameof(meter));
        Meter = meter;
        foreach (var bar in Bars)
        {
            bar.Notes.RemoveAll(n => n.Start >= Ticks);
            for (int i = 0; i < bar.Notes.Count; i++)
            {
                var n = bar.Notes[i];
                bar.Notes[i] = n with { Length = Math.Min(Ticks - n.Start, n.Length) };
            }
        }
    }

    public void PutPhrase(int start, int count, IEnumerable<GeneratedMelodyEvent> events)
    {
        for (int b = start; b < start + count; b++) Bars[b].Notes.Clear();
        int t = 0;
        foreach (var e in events)
        {
            int length = (int)Math.Round(e.Beats * 4);
            if (t >= count * Ticks) break;
            if (!e.IsRest)
            {
                // The reference renderer uses A3 (220 Hz) for degree 1 at token octave 4.
                int midi = 48 + Root + MelodyGenerationService.GetDegreeSemitone(e.Degree) + 12 * e.OctaveOffset;
                Bars[start + t / Ticks].Notes.Add(new(Math.Clamp(midi, 0, 127), t % Ticks, Math.Min(length, Ticks - t % Ticks)));
            }
            t += length;
        }
    }
}
