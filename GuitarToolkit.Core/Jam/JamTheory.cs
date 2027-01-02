namespace GuitarToolkit.Core.Jam;

public sealed record JamChord(int Root, string Quality, int[] Intervals, string Tonic)
{
    public static readonly string[] Names = ["C", "C♯", "D", "E♭", "E", "F", "F♯", "G", "A♭", "A", "B♭", "B"];
    static readonly Dictionary<string, int[]> Forms = new()
    {
        [""] = [0, 4, 7],
        ["m"] = [0, 3, 7],
        ["7"] = [0, 4, 7, 10],
        ["m7"] = [0, 3, 7, 10],
        ["maj7"] = [0, 4, 7, 11],
        ["sus2"] = [0, 2, 7],
        ["sus4"] = [0, 5, 7],
        ["5"] = [0, 7],
        ["dim"] = [0, 3, 6],
        ["aug"] = [0, 4, 8],
        ["m9"] = [0, 3, 7, 10, 14],
        ["9"] = [0, 4, 7, 10, 14],
        ["add9"] = [0, 4, 7, 14],
        ["maj9"] = [0, 4, 7, 11, 14],
        ["m7b5"] = [0, 3, 6, 10],
        ["7b9"] = [0, 4, 7, 10, 13],
        ["7#11"] = [0, 4, 7, 10, 18],
        ["6"] = [0, 4, 7, 9],
        ["m6"] = [0, 3, 7, 9],
        ["dim7"] = [0, 3, 6, 9]
    };
    public string? Bass { get; init; }
    public string Label => Tonic + Quality + (Bass == null ? "" : "/" + Bass);
    public int BassRoot => Bass == null ? Root : Parse(Bass)!.Root;
    public string ShiftBass(int delta) => Bass == null ? "" : "/" + Names[(BassRoot + delta + 12) % 12];
    public static IEnumerable<string> Qualities => Forms.Keys;
    public bool Major => Intervals.Contains(4);
    public bool Minor => Intervals.Contains(3) && !Intervals.Contains(6);
    public bool Dominant => Major && Intervals.Contains(10);
    public bool Has(int pitch) => Intervals.Any(d => (Root + d) % 12 == pitch);
    public string Move(int semitones) => Names[((Root + semitones) % 12 + 12) % 12] + Quality + ShiftBass(semitones);
    public static JamChord? Parse(string? s)
    {
        if (string.IsNullOrWhiteSpace(s) || s.Length > 30) return null;
        string? bass = null;
        int slash = s.IndexOf('/');
        if (slash >= 0)
        {
            if (s.LastIndexOf('/') != slash || Parse(s[(slash + 1)..]) is not { Quality: "" } low || slash == 0) return null;
            bass = low.Tonic;
            s = s[..slash];
        }
        s = char.ToUpperInvariant(s[0]) + s[1..];
        int r = Array.IndexOf(Names, s[..1]);
        if (r < 0) return null;
        int shift = s.ElementAtOrDefault(1) switch { '♯' or '#' => 1, '♭' or 'b' => -1, _ => 0 };
        int i = shift == 0 ? 1 : 2;
        string q = s[i..].Replace('♯', '#').Replace('♭', 'b').Replace("ø7", "m7b5");
        q = q switch { "maj" => "", "min" => "m", "min7" => "m7", "M7" or "Δ7" => "maj7", "sus" => "sus4", "°" => "dim", "°7" => "dim7", "+" => "aug", _ => q };
        return Forms.TryGetValue(q, out var intervals) ? new((r + shift + 12) % 12, q, intervals, s[..i].Replace('#', '♯').Replace('b', '♭')) { Bass = bass } : null;
    }
}

public record JamMode(string Id, string Name, string Formula, string Character, string Tip);
public record JamScale(JamMode Mode, int[] Pitches, string[] Labels, string[] Degrees, bool[] Color, string Reason)
{
    public string Name => Labels[0] + " · " + Mode.Name;
}
public record JamMove(int From, int To, string Label, string Reason, int String, int Fret, int End);
public record JamLesson(JamChord? Chord, JamChord? Next, JamScale[] Options, string Numerals);

public static class JamTheory
{
    public static readonly JamMode[] Modes =
    [
        new("ion", "Ионийский", "1 2 3 4 5 6 7", "3 7", "Большая терция даёт мажорную опору. Сыграй 7 перед тоникой и заметь, как близко они звучат."),
        new("dor", "Дорийский", "1 2 ♭3 4 5 6 ♭7", "♭3 6", "Большая секста осветляет минор. Задержись на 6 и вернись к 5, сохранив малую терцию в мелодии."),
        new("phr", "Фригийский", "1 ♭2 ♭3 4 5 ♭6 ♭7", "♭2 ♭3", "Малая секунда трётся о тонику. Попробуй короткое движение 1 – ♭2 – 1 на одной струне."),
        new("lyd", "Лидийский", "1 2 3 ♯4 5 6 7", "3 ♯4", "Повышенная четвёртая ступень придаёт мажору ощущение простора. Подтяни ♯4 к квинте или оставь её звучать над аккордом."),
        new("mix", "Миксолидийский", "1 2 3 4 5 6 ♭7", "3 ♭7", "Большая терция и малая септима задают доминантовую окраску. Ответь на фразу от 3 коротким ходом ♭7 – 6 – 5."),
        new("aeo", "Эолийский", "1 2 ♭3 4 5 ♭6 ♭7", "♭3 ♭6", "Малая секста отличает натуральный минор от дорийского. Сыграй ♭6 – 5 и сравни с 6 – 5."),
        new("loc", "Локрийский", "1 ♭2 ♭3 4 ♭5 ♭6 ♭7", "♭2 ♭5", "Опирайся на уменьшённую квинту и малую терцию. Коснись ♭2 перед возвращением на основной тон."),
        new("loc2", "Локрийский ♮2", "1 2 ♭3 4 ♭5 ♭6 ♭7", "2 ♭5", "Сохрани уменьшённую квинту и попробуй большую секунду. Ход 1 – 2 – ♭3 звучит мягче, чем с ♭2."),
        new("hm", "Гармонический минор", "1 2 ♭3 4 5 ♭6 7", "♭6 7", "Сравни натуральную 7 с минорной ♭7. На подходе к тонике сыграй ♭6 – 7 – 1."),
        new("mm", "Мелодический минор", "1 2 ♭3 4 5 6 7", "6 7", "В джазовом варианте 6 и 7 остаются большими в обоих направлениях. Сыграй 5 – 6 – 7 – 1 и обратно."),
        new("phd", "Фригийский доминантовый", "1 ♭2 3 4 5 ♭6 ♭7", "♭2 3", "Малая секунда рядом с большой терцией даёт резкий контраст. Попробуй 1 – ♭2 – 3, затем задержись на терции."),
        new("mix6", "Миксолидийский ♭6", "1 2 3 4 5 ♭6 ♭7", "2 ♭6", "Большая секунда смягчает подход к терции. Малая секста сохраняет связь с минорным разрешением."),
        new("lyd7", "Лидийский доминантовый", "1 2 3 ♯4 5 6 ♭7", "♯4 ♭7", "На фоне малой септимы попробуй ♯4 как надстройку ♯11. Сдвинь её на полтона вверх к квинте."),
        new("pent", "Минорная пентатоника", "1 ♭3 4 5 ♭7", "♭3 ♭7", "Оставь место между фразами. Начни с 1 – ♭3 – 4, ответь движением ♭7 – 5."),
        new("pentM", "Мажорная пентатоника", "1 2 3 5 6", "3 6", "Без четвёртой и седьмой легче опираться на трезвучие. Попробуй 6 – 5 – 3."),
        new("blues", "Блюзовая", "1 ♭3 4 ♭5 5 ♭7", "♭3 ♭5", "Между 4 и 5 добавь короткую ♭5. Сравни с прямым ходом 4 – 5 и послушай разницу в напряжении."),
        new("bluesM", "Блюзовый мажор", "1 2 ♭3 3 5 6", "♭3 3", "Сыграй малую терцию и сдвинь её на полтона вверх к большой терции."),
        new("whole", "Целотонная", "1 2 3 ♯4 ♯5 ♭7", "♯4 ♯5", "Двигайся по два лада на одной струне. На смене аккорда попробуй разрешить повышенную квинту на полтона вверх или вниз."),
        new("dim", "Уменьшённая", "1 2 ♭3 4 ♭5 ♭6 𝄫7 7", "♭5 𝄫7", "Чередуй тон и полутон. Каждая вторая нота складывается в уменьшённый септаккорд."),
    ];
    public static int OpenString(int index, bool dropD) => Models.Harmony.OpenNote(5 - index, dropD) % 12;
    public static readonly int[] Strings = [4, 11, 7, 2, 9, 4];
    static readonly int[] Natural = [0, 2, 4, 5, 7, 9, 11];
    const string Letters = "CDEFGAB";

    public static string[] ChordNotes(JamChord chord)
    {
        int root = Letters.IndexOf(chord.Tonic[0]);
        return chord.Intervals.Select(d =>
        {
            int degree = d switch
            {
                0 => 0, 2 or 13 or 14 => 1, 3 or 4 => 2, 5 or 18 => 3, 6 or 7 or 8 => 4,
                9 when chord.Quality != "dim7" => 5, _ => 6
            };
            return Spell((root + degree) % 7, (chord.Root + d) % 12);
        }).ToArray();
    }

    static string Spell(int letter, int pitch)
    {
        int d = (pitch - Natural[letter] + 18) % 12 - 6;
        return Math.Abs(d) > 2 ? JamChord.Names[pitch] :
            Letters[letter] + new string(d < 0 ? '♭' : '♯', Math.Abs(d));
    }

    public static JamScale At(string id, int root, string? tonic = null, string why = "")
    {
        var mode = Modes.FirstOrDefault(x => x.Id == id) ?? Modes[0];
        string[] degrees = mode.Formula.Split(' ');
        int start = Letters.IndexOf((tonic ?? JamChord.Names[root])[0]);
        int[] pitches = degrees.Select(d => (root + Natural[d[^1] - '1'] + 12 +
            (d.StartsWith('♯') ? 1 : d.StartsWith('♭') ? -1 : d.StartsWith("𝄫") ? -2 : 0)) % 12).ToArray();
        var labels = degrees.Select((d, i) => Spell((start + d[^1] - '1') % 7, pitches[i])).ToArray();
        var marks = mode.Character.Split(' ');
        return new(mode, pitches, labels, degrees, degrees.Select(d => marks.Contains(d)).ToArray(), why);
    }

    public static string Roman(JamChord key, JamChord c)
    {
        var names = key.Minor ? "I ♭II II III ♯III IV ♯IV V VI ♯VI VII ♯VII" : "I ♭II II ♭III III IV ♯IV V ♭VI VI ♭VII VII";
        string num = names.Split(' ')[(c.Root - key.Root + 12) % 12];
        return c.Quality switch
        {
            "m7b5" => num.ToLowerInvariant() + "ø7",
            "dim" or "dim7" => num.ToLowerInvariant() + "°" + c.Quality[3..],
            _ when c.Minor => num.ToLowerInvariant() + c.Quality[1..],
            _ => num + c.Quality
        };
    }

    public static JamLesson Analyze(JamChart chart, int bar)
    {
        int beats = chart.Beats;
        var changes = JamNotation.Read(chart.Bars[bar], beats);
        return Analyze(chart, changes[0].Symbol, changes.Length > 1 ? changes[1].Symbol :
            JamNotation.Read(chart.Bars[chart.Next(bar)], beats)[0].Symbol);
    }

    public static JamLesson Analyze(JamChart chart, string s, string t)
    {
        var c = JamChord.Parse(s);
        var n = s == t ? null : JamChord.Parse(t);
        if (c == null) return new(null, n, [], "");
        var key = JamChord.Parse(chart.Key)!;
        var home = At(key.Minor ? "aeo" : "ion", key.Root, key.Tonic);
        int ci = Array.IndexOf(home.Pitches, c.Root);
        int step = n == null ? -1 : (n.Root - c.Root + 12) % 12;
        bool power = c.Quality == "5", fifth = step == 5 && c.Major && !c.Intervals.Contains(11);
        string numeral = Roman(key, c);
        if (n != null)
        {
            if (fifth && c.Dominant && !n.Dominant && n.Root != key.Root && c.Root != key.Root && (n.Major || n.Minor))
                numeral = "V" + c.Quality + "/" + Roman(key, n with { Quality = n.Minor ? "m" : "" });
            numeral += " → " + Roman(key, n);
        }
        List<JamScale> list = [];
        if (chart.SourceMode is { } source)
        {
            var original = At(source, key.Root, key.Tonic, "Это исходный лад из «Прогрессий». Сравни его с вариантами от основного тона аккорда.");
            if (original.Mode.Id == source && (c.Root == key.Root ||
                c.Intervals.All(d => original.Pitches.Contains((c.Root + d) % 12))))
                list.Add(original);
        }
        void Add(string id, string reason, bool destination = false)
        {
            var a = destination ? n! : c;
            if (list.Any(x => x.Mode.Id == id && x.Pitches[0] == a.Root)) return;
            var scale = At(id, a.Root, !destination && ci >= 0 ? home.Labels[ci] : a.Tonic, reason);
            if (!c.Intervals.All(d => scale.Pitches.Contains((c.Root + d) % 12)))
            {
                if (id is not ("pent" or "pentM" or "blues")) return;
                scale = scale with { Reason = reason + " Часть звуков аккорда лежит за пределами этой гаммы." };
            }
            list.Add(scale);
        }
        if (c.Quality == "aug") Add("whole", "В целотонной гамме есть все три ноты увеличенного трезвучия.");
        if (fifth && n!.Minor)
        {
            Add("phd", $"Терция {s} ведёт на полтона вверх к {n.Tonic}. Сыграй короткую ♭2 перед терцией.");
            Add("hm", $"Те же ноты, что у фригийского доминантового от {c.Tonic}. Отсчитывай ступени от цели {n.Tonic}.", true);
            Add("mix6", "Попробуй большую секунду вместо ♭2 над доминантой.");
            Add("mm", "Большая секста мелодического минора даёт большую нону над доминантой.", true);
        }
        if (c.Intervals.Contains(6))
        {
            if (c.Quality == "dim7") Add("dim", "Звуки уменьшённого септаккорда делят октаву на четыре малые терции.");
            Add("loc", step == 1 ? "Основной тон ведёт вверх на полтона." : "Квинта уже понижена в самом аккорде.");
            Add("loc2", "Попробуй большую секунду над уменьшённым трезвучием.");
        }
        if (fifth && n!.Major)
        {
            Add("mix", n.Dominant ? "Терция может спуститься к малой септиме следующего аккорда." : $"Подведи фразу к {t} через терцию {s}.");
            if (!n.Dominant) Add("ion", "Сыграй те же звуки от основного тона следующего аккорда.", true);
        }
        if (c.Minor || power)
        {
            if (step == 5 && n!.Major) Add("dor", $"Большая секста над {s} становится терцией {t}. Удержи её при смене аккорда.");
            if (step == 8 && (n!.Major || n.Quality == "5")) Add("aeo", $"Малая секста становится основным тоном {t}. Выдержи её через смену аккорда.");
            if (step == 1) Add("phr", $"Соседняя ♭2 станет основным тоном {t}.");
            if (chart.Source == JamSource.Band && chart.Genre is 5 or 9) Add("dor", "Чередуй малую терцию и большую сексту на слабых долях.");
        }
        if (c.Major || power)
        {
            if (step == 2 && n!.Major) Add("lyd", $"Повышенная четвёртая ступень совпадает с терцией {t}.");
            if (step == 10 && n!.Major) Add("mix", $"Пониженная седьмая становится основным тоном {t}.");
        }
        if (c.Dominant) Add("mix", "Начни с терции и малой септимы аккорда.");
        if (ci >= 0)
        {
            var modes = key.Minor ? "aeo loc ion dor phr lyd mix" : "ion dor phr lyd mix aeo loc";
            Add(modes.Split(' ')[ci], $"Сохрани ноты тональности {chart.Key}, а опору фразы перенеси на {c.Tonic}.");
        }
        if (chart.Source == JamSource.Band && chart.Genre is 0 or 4 && (c.Dominant || c.Minor || power))
            Add("blues", c.Major ? "Малая терция спорит с большой. Попробуй подтяжку к большой терции." : "Попробуй проходящую ♭5 между квартой и квинтой.");
        if (c.Minor || power)
        {
            Add("aeo", "Попробуй малую сексту рядом с квинтой.");
            if (chart.Genre is 2 or 3) Add("phr", "Полутоновое движение от основного тона удобно для тяжёлого риффа.");
            Add("dor", "Большая секста даёт альтернативу натуральному минору.");
            Add("pent", "Оставь паузу после короткого ответа на пяти нотах.");
            if (c.Minor) Add("mm", "Большая септима подчёркивает возвращение к первой ступени.");
        }
        if (c.Major || c.Quality.StartsWith("sus"))
        {
            Add("ion", "Начни с мажорной гаммы от основного тона.");
            Add("lyd", "Попробуй протянуть ♯4 над мажорной гармонией.");
            Add("mix", "Малая септима добавит роковую окраску.");
            Add("lyd7", "Попробуй ♯4 над доминантой как краску ♯11.");
            Add("phd", "Малая секунда над доминантой звучит как ♭9.");
            if (!c.Dominant) Add("pentM", "Убери полутоновые ходы.");
        }
        return new(c, n, [.. list], numeral);
    }

    public static JamMove[] Moves(JamLesson lesson, JamScale scale, bool dropD = false)
    {
        if (lesson.Chord is not { } c || lesson.Next is not { } n) return [];
        List<JamMove> result = [];
        void Add(int from, int to, string reason)
        {
            int x = (c.Root + from) % 12, y = (n.Root + to) % 12, d = (y - x + 18) % 12 - 6;
            int k = Array.IndexOf(scale.Pitches, x);
            if (k < 0 || !n.Has(y) || Math.Abs(d) > 2 || result.Count >= 2 || result.Any(m => m.From == x && m.To == y)) return;
            var best = (from f in Enumerable.Range(1, 22)
                        from j in Enumerable.Range(0, 6)
                        where (OpenString(j, dropD) + f) % 12 == x && f + d > 0
                        orderby Math.Abs(f - 6) + j * .45
                        select (f, j)).First();
            int degree = to switch { 0 => 0, 2 => 1, 3 or 4 => 2, 5 => 3, 6 or 7 or 8 => 4, 9 => 5, _ => 6 };
            string target = Spell((Letters.IndexOf(n.Tonic[0]) + degree) % 7, y);
            result.Add(new(x, y, scale.Labels[k] + " → " + target, reason, best.j, best.f, best.f + d));
        }
        int step = (n.Root - c.Root + 12) % 12;
        if (step == 5 && c.Major)
        {
            if (n.Dominant) Add(4, 10, "Терция переходит в малую септиму.");
            Add(4, 0, "Терция ведёт на полтона вверх к основному тону.");
            if (c.Dominant) Add(10, n.Minor ? 3 : 4, "Септима спускается к терции.");
            if (n.Minor) Add(1, 7, "Сними напряжение ♭9 ходом к квинте.");
        }
        if (step == 0 && c.Quality.StartsWith("sus")) Add(c.Quality == "sus4" ? 5 : 2, n.Major ? 4 : 3, "Разреши задержание в терцию.");
        if (step == 5 && c.Minor && n.Major) Add(9, 4, "Удержи будущую терцию.");
        if (step == 8 && c.Minor) Add(8, 0, "Малая секста становится основным тоном.");
        if (step == 2 && c.Major && n.Major) Add(6, 4, "Оставь ♯4 звучать как терцию.");
        if (step == 1) Add(0, 0, "Подними основной тон на полтона.");
        if (step == 10) Add(10, 0, "Заранее сыграй основной тон следующего аккорда.");
        foreach (int distance in new[] { 1, 2, 0 })
            foreach (int a in c.Intervals.Concat(scale.Pitches.Select(x => (x + 12 - c.Root) % 12)))
                foreach (int b in n.Intervals.Where(x => x < 12))
                    if (Math.Abs((n.Root + b - c.Root - a + 30) % 12 - 6) == distance)
                        Add(a, b, distance == 0 ? "Удержи общую ноту." : distance == 1 ? "Шаг на полтона." : "Шаг на тон.");
        return [.. result];
    }
}
