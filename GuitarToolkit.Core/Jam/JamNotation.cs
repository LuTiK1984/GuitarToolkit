namespace GuitarToolkit.Core.Jam;

// Bars remain strings on disk. Whitespace separates bars in legacy input,
// and separates changes when the line includes bar lines or explicit lengths.
public readonly record struct JamChange(string Symbol, int Beat, int Length)
{
    public int End => Beat + Length;
}

public static class JamNotation
{
    static readonly char[] Separators = [' ', ',', '\n', '\t', '\r', '\u00a0'];

    public static string Format(IEnumerable<string> bars) => "| " + string.Join(" | ", bars) + " |";

    public static string[] Parse(string line, Func<int, int> beats, int offset = 0, string? previous = null)
    {
        line = line.Trim().Replace('│', '|').Replace('｜', '|');
        if (line.Length > 200000) throw new FormatException("Слишком длинная строка.");
        // Each pasted staff line can have its own outer bar lines.
        var parts = line.Split(['\n', '\r'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .SelectMany(row => row.Contains('|') ? row.Trim('|').Split('|') :
                row.Contains(':') ? [row] : row.Split(Separators, StringSplitOptions.RemoveEmptyEntries))
            .ToArray();
        if (parts.Length == 0) throw new FormatException("Добавь хотя бы один аккорд.");
        if (parts.Length + offset > 10000) throw new FormatException("Максимум 10 000 тактов.");
        for (int i = 0; i < parts.Length; i++)
        {
            try
            {
                string input = parts[i].Trim();
                if (input == "%") input = previous ?? throw new FormatException("Перед % нужен такт для повтора.");
                var changes = Decode(input, beats(offset + i));
                parts[i] = previous = Encode(changes);
            }
            catch (FormatException e) { throw new FormatException($"Такт {offset + i + 1}. {e.Message}"); }
        }
        return parts;
    }

    public static string Encode(JamChange[] changes)
    {
        bool even = changes.All(c => c.Length == changes[0].Length);
        return string.Join(" ", changes.Select(c => even ? c.Symbol : $"{c.Symbol}:{c.Length}"));
    }

    public static JamChange[] Decode(string bar, int beats)
    {
        var tokens = bar.Split(Separators, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0) throw new FormatException("Пустой такт. Для паузы введи —.");
        if (tokens.Length > beats) throw new FormatException($"В такте только {beats} долей.");
        var result = new JamChange[tokens.Length];
        int free = beats, flexible = 0;
        for (int i = 0; i < tokens.Length; i++)
        {
            var fields = tokens[i].Split(':');
            string symbol = fields[0];
            if (symbol is "-" or "–" or "N.C." or "NC") symbol = "—";
            if (symbol != "—")
            {
                var chord = JamChord.Parse(symbol) ?? throw new FormatException($"Проверь аккорд «{symbol}».");
                symbol = chord.Label;
            }
            int length = 0;
            if (fields.Length == 1) flexible++;
            else if (fields.Length != 2 || !int.TryParse(fields[1], out length) || length < 1 || length > beats)
                throw new FormatException($"После двоеточия укажи от 1 до {beats} долей.");
            free -= length;
            result[i] = new(symbol, 0, length);
        }
        if (free < flexible || flexible == 0 && free != 0 || flexible > 0 && free % flexible != 0)
            throw new FormatException($"Распредели {beats} долей. Число после аккорда задаёт длительность, например Am:2.");
        int beat = 0;
        for (int i = 0; i < result.Length; i++)
        {
            var c = result[i];
            result[i] = c with { Beat = beat, Length = c.Length == 0 ? free / flexible : c.Length };
            beat += result[i].Length;
        }
        return result;
    }

    // Imported scores can carry arbitrary chord labels. Preserve those labels
    // for display without inferring playable notes from unknown notation.
    public static JamChange[] Read(string bar, int beats)
    {
        if (!bar.Contains(' ') && !bar.Contains(':')) return [new(bar, 0, beats)];
        try { return Decode(bar, beats); }
        catch (FormatException) { return [new(bar, 0, beats)]; }
    }
}
