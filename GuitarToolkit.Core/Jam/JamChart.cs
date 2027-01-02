using System.Text.Json.Serialization;
using GuitarToolkit.Core.Models;

namespace GuitarToolkit.Core.Jam;

public sealed record JamPart(string Name, int Volume = 75, bool Mute = false, bool Solo = false);
public enum JamSource { Band, Tab, Audio }

public sealed record JamChart
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid Revision { get; set; }
    public bool? Learn { get; set; }
    public string? SourceMode { get; set; }
    public string Name { get; set; } = "Джем";
    public string Key { get; set; } = "Am";
    public int Genre { get; set; }
    public int Tempo { get; set; } = 92;
    public string Meter { get; set; } = "4/4";
    public int[] Feel { get; set; } = [66, 64, 40, 52];
    public string[] Bars { get; set; } = ["Am"];
    public Dictionary<int, string> Sections { get; set; } = new() { [0] = "Начало" };
    public bool Study { get; set; }
    public JamSource Source { get; set; }
    public string File { get; set; } = "";
    public int OriginalTempo { get; set; }
    public int Shift { get; set; }
    public int Role { get; set; }
    public JamPart[] Parts { get; set; } = [new("Ударные", 80), new("Бас", 74), new("Ритм-гитара", 60), new("Клавиши", 55), new("Атмосфера", 32)];
    public int First { get; set; }
    public int Last { get; set; }
    public bool Loop { get; set; } = true;
    public int Coach { get; set; }
    public int Step { get; set; } = 5;
    public int Target { get; set; } = 150;
    public string Scale { get; set; } = "pent";
    public Dictionary<int, string> Choices { get; set; } = [];
    [JsonIgnore] public int Start => Loop ? First : 0;
    [JsonIgnore] public int End => Loop ? Last : Bars.Length - 1;
    [JsonIgnore] public int Beats => int.Parse(Meter.Split('/')[0]);
    [JsonIgnore] public int Length => (End - Start + Bars.Length) % Bars.Length + 1;
    public int Offset(int i) => (i - Start + Bars.Length) % Bars.Length;
    public bool Contains(int i) => i >= 0 && i < Bars.Length && Offset(i) < Length;
    public int AtOffset(int n) => (Start + (n % Length + Length) % Length) % Bars.Length;
    public int Next(int i) => i == End ? Loop ? Start : End : (i + 1) % Bars.Length;
    public bool? DropD { get; set; }
    public string Section(int bar) => Sections.Where(k => k.Key <= bar).MaxBy(k => k.Key).Value ?? "Джем";
    public JamChart Copy() => this with { Bars = [.. Bars], Feel = [.. Feel], Parts = [.. Parts], Sections = new(Sections), Choices = new(Choices) };
    public bool Valid() => Name is { Length: > 0 } && Id != Guid.Empty && JamChord.Parse(Key) is { Bass: null, Quality: "" or "m" }
        && Genre >= 0 && Genre < Genres.Length && Tempo is >= 30 and <= 260 && Meters.Contains(Meter)
        && Bars is { Length: > 0 and <= 10000 } && Bars.All(b => b is { Length: > 0 and <= 1024 })
        && First >= 0 && First < Bars.Length && Last >= 0 && Last < Bars.Length && Sections != null && Sections.ContainsKey(0)
        && Sections.All(x => x.Key >= 0 && x.Key < Bars.Length && !string.IsNullOrWhiteSpace(x.Value))
        && Shift is >= -6 and <= 6 && (Source != JamSource.Audio || OriginalTempo is >= 30 and <= 260)
        && Choices != null && Feel is { Length: 4 } && Feel.All(v => v is >= 0 and <= 100)
        && Parts is { Length: > 0 and <= 256 } && Parts.All(p => p?.Name != null && p.Volume is >= 0 and <= 100)
        && Enum.IsDefined(Source) && (Source != JamSource.Band || Parts.Length == 5) && File != null
        && Role is >= 0 and <= 4 && Coach is >= 0 and <= 4 && Target is >= 30 and <= 260 && Step is >= 1 and <= 25;

    public void SetRole(int role)
    {
        Role = role;
        if (role == 4) return;
        int skip = role switch { 1 => 2, 2 => 1, 3 => 3, _ => -1 };
        for (int i = 0; i < Parts.Length; i++) Parts[i] = Parts[i] with { Mute = i == skip, Solo = false };
    }

    public void Transpose(string key)
    {
        var old = JamChord.Parse(Key)!;
        var target = JamChord.Parse(key)!;
        int delta = target.Root - old.Root;
        for (int i = 0; i < Bars.Length; i++)
        {
            Bars[i] = string.Join(" ", Bars[i].Split(' ').Select(token =>
            {
                var fields = token.Split(':', 2);
                return ShiftChord(fields[0]) + (fields.Length == 1 ? "" : ":" + fields[1]);
            }));
        }
        string ShiftChord(string name)
        {
            if (JamChord.Parse(name) is not { } c) return name;
            if (Source == JamSource.Band && target.Minor != old.Minor)
            {
                var before = JamTheory.At(old.Minor ? "aeo" : "ion", old.Root);
                var after = JamTheory.At(target.Minor ? "aeo" : "ion", target.Root);
                int ix = Array.IndexOf(before.Pitches, c.Root);
                if (ix >= 0)
                {
                    var q = c.Quality;
                    if (q is "m" or "" or "dim" or "m7" or "maj7" or "7")
                    {
                        int degree = (ix + (target.Minor ? 5 : 0)) % 7;
                        bool seventh = q.Contains('7');
                        q = degree switch
                        {
                            6 => seventh ? "m7b5" : "dim",
                            1 or 2 or 5 => seventh ? "m7" : "m",
                            4 when seventh => "7",
                            _ => seventh ? "maj7" : ""
                        };
                    }
                    int low = c.Bass == null ? -1 : Array.IndexOf(before.Pitches, c.BassRoot);
                    return after.Labels[ix] + q + (low >= 0 ? "/" + after.Labels[low] : c.ShiftBass(delta));
                }
            }
            return c.Move(delta);
        }
        if (old.Minor != target.Minor)
        {
            SourceMode = null;
            Choices.Clear();
            Scale = target.Minor ? "pent" : "pentM";
        }
        Shift = (Shift + delta + 18) % 12 - 6;
        Key = key;
    }

    public static readonly string[] Genres = ["Blues Rock", "Classic Rock", "Hard Rock", "Metal", "Blues Shuffle", "Funk", "Pop", "Ambient", "Баллада", "Neo Soul"];
    public static readonly string[] Meters = ["4/4", "3/4", "6/8", "12/8", "5/4", "7/8"];
    public static readonly string[] Roles = ["Соло-гитара", "Ритм-гитара", "Бас-гитара", "Клавиши", "Свой микс"];
    public static readonly int[][] Dynamics = [[66, 64, 40, 52], [72, 75, 43, 40], [88, 86, 53, 35], [96, 91, 64, 20], [56, 65, 57, 79], [75, 55, 72, 78], [64, 72, 42, 37], [17, 31, 26, 81], [34, 42, 27, 64], [49, 59, 68, 85]];

    public static JamChart FromSketch(ComposerScore score)
    {
        int[] genres = [1, 3, 6, 7, 0];
        var bars = Enumerable.Range(0, score.Bars.Count).Select(score.Symbols).ToArray();
        // ModelMode folds several distinct scales into one generation category.
        // Match the exact intervals of the player's choice instead.
        var intervals = ProgressionBuilder.AllModes[score.Mode].Scale;
        var mode = JamTheory.Modes.First(m => JamTheory.At(m.Id, 0).Pitches.SequenceEqual(intervals));
        string key = score.Tonic.Replace('#', '♯') + (intervals.Contains(4) ? "" : "m");
        return Make("Моя прогрессия", key, genres[score.Style], score.Tempo, key, ComposerScore.Meters[score.Meter])
            with { Scale = mode.Id, SourceMode = mode.Id, Bars = bars, Last = bars.Length - 1 };
    }

    public static JamChart Make(string name, string key, int genre, int tempo, string bars, string meter = "4/4", bool study = false)
    {
        var items = bars.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var chart = new JamChart
        {
            Name = name,
            Key = key,
            Genre = genre,
            Tempo = tempo,
            Bars = items,
            Meter = meter,
            Last = items.Length - 1,
            Study = study,
            Feel = [.. Dynamics[genre]],
            Scale = genre == 4 ? "blues" : key.EndsWith('m') ? "pent" : "pentM"
        };
        if (study) chart.Sections[0] = "Практика";
        else if (items.Length == 12) { chart.Sections[4] = "Переход"; chart.Sections[8] = "Разворот"; }
        else if (items.Length > 4) { chart.Sections[0] = "Куплет"; chart.Sections[4] = "Припев"; }
        return chart;
    }
    public static readonly JamChart[] Presets =
    [
        Make("После заката", "Am", 0, 92, "Am7 Dm7 Am7 Am7 Dm7 G7 Cmaj7 E7", "4/4", false),
        Make("Шоссе на юг", "Em", 1, 112, "Em C G D Em C Am B7", "4/4", false),
        Make("На пределе", "Dm", 2, 134, "D5 F5 C5 G5 D5 B♭5 C5 A5", "4/4", false),
        Make("Разлом", "Em", 3, 162, "E5 E5 F5 G5 E5 C5 B5 F5", "4/4", false),
        Make("Двенадцать тактов", "A", 4, 84, "A7 D7 A7 A7 D7 D7 A7 A7 E7 D7 A7 E7", "4/4", false),
        Make("На слабую долю", "Dm", 5, 108, "Dm7 G9 Dm7 G9 Dm7 G9 Am7 A7", "4/4", false),
        Make("Огни города", "C", 6, 116, "C G Am F C G F F", "4/4", false),
        Make("Невесомость", "D", 7, 68, "Dmaj7 Asus2 Bm7 Gmaj7 Em7 Gmaj7 Dadd9 Asus4", "4/4", false),
        Make("Тихая вода", "G", 8, 72, "G D Em C Am C G D", "6/8", false),
        Make("Лиловый час", "Fm", 9, 79, "Fm9 B♭9 E♭maj7 A♭maj7 Dm7 G7 Cm7 C7", "4/4", false),
        Make("Минорная каденция", "Am", 0, 72, "Bm7b5 E7 Am Am", "4/4", true),
        Make("Мажорная каденция", "C", 9, 78, "Dm7 G7 Cmaj7 Cmaj7", "4/4", true),
        Make("Две краски ре минора", "Dm", 5, 76, "Dm7 G7 Dm7 B♭maj7", "4/4", true),
        Make("Фригийский рифф", "Em", 3, 94, "E5 F5 E5 F5", "4/4", true),
        Make("Лидийский свет", "C", 7, 70, "Cmaj7 D Cmaj7 D", "4/4", true),
        Make("Вторая доминанта", "C", 6, 84, "C A7 Dm7 G7", "4/4", true),
        Make("Движение в блюзе", "A", 4, 90, "A7 D7 A7 E7", "4/4", true),
        Make("Задержание", "G", 8, 74, "Dsus4 D G Gmaj7", "4/4", true),
    ];
}
