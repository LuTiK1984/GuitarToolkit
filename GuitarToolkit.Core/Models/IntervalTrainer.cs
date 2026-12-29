namespace GuitarToolkit.Core.Models;

/// <summary>
/// Определение музыкального интервала.
/// </summary>
public record IntervalInfo(int Semitones, string Name, string ShortName);

/// <summary>
/// Логика тренажёра интервалов: генерация заданий, проверка ответов, статистика.
/// </summary>
public class IntervalTrainer
{
    public static readonly IntervalInfo[] AllIntervals = new[]
    {
        new IntervalInfo(0,  "Унисон",            "ч1"),
        new IntervalInfo(1,  "Малая секунда",     "м2"),
        new IntervalInfo(2,  "Большая секунда",   "б2"),
        new IntervalInfo(3,  "Малая терция",      "м3"),
        new IntervalInfo(4,  "Большая терция",    "б3"),
        new IntervalInfo(5,  "Чистая кварта",     "ч4"),
        new IntervalInfo(6,  "Тритон",            "тт"),
        new IntervalInfo(7,  "Чистая квинта",     "ч5"),
        new IntervalInfo(8,  "Малая секста",      "м6"),
        new IntervalInfo(9,  "Большая секста",    "б6"),
        new IntervalInfo(10, "Малая септима",     "м7"),
        new IntervalInfo(11, "Большая септима",   "б7"),
        new IntervalInfo(12, "Октава",            "ч8"),
    };

    public const int ExamLength = 10;
    public IntervalShape Shape { get; private set; } = new(new(1, 3), new(2, 5));
    public int CurrentBaseSemitone => Shape.Low.Midi;
    public int CurrentIntervalIndex => Shape.Distance;
    public IntervalInfo CurrentInterval => AllIntervals[CurrentIntervalIndex];
    public int? Answer { get; private set; }
    public IntervalDirection Direction { get; private set; }
    public TrainingMode Mode { get; private set; }
    public IntervalScore[] Scores { get; }
    public IntervalScore[] Exam { get; private set; } = EmptyScores();
    public int TotalAnswers => Scores.Sum(s => s.Total);
    public int CorrectAnswers => Scores.Sum(s => s.Correct);
    public float Accuracy => TotalAnswers == 0 ? 0 : 100f * CorrectAnswers / TotalAnswers;
    public int ExamCount => Exam.Sum(s => s.Total);
    public int[] Missed => Enumerable.Range(0, 13).Where(i => Scores[i].Missed).ToArray();
    public int[] Pool { get; private set; } = Enumerable.Range(1, 12).ToArray();
    public int[] Choices => Mode == TrainingMode.Review
        ? Pool.Concat(Missed).Append(CurrentIntervalIndex).Distinct().Order().ToArray() : Pool;
    public IntervalShape[] Alternatives => IntervalShape.For(Shape.Distance, Direction)
        .Where(pair => pair.Low.Midi == Shape.Low.Midi).ToArray();

    private static IntervalScore[] EmptyScores() => Enumerable.Repeat(new IntervalScore(), 13).ToArray();

    public IntervalTrainer(IntervalScore[]? saved = null)
    {
        Scores = saved is { Length: 13 } && saved.All(s => s is { Correct: >= 0 } && s.Correct <= s.Total)
            ? saved : EmptyScores();
    }

    public void SetDirection(IntervalDirection direction)
    {
        Direction = direction;
        if (direction == IntervalDirection.Together && Shape.Low.String == Shape.High.String)
            Shape = Alternatives[0];
    }

    public void ChangeShape()
    {
        var shapes = Alternatives;
        Shape = shapes[(Array.IndexOf(shapes, Shape) + 1) % shapes.Length];
    }

    public bool Start(TrainingMode mode, IEnumerable<int>? selected = null)
    {
        if (mode == TrainingMode.Review && Missed.Length == 0) return false;
        if (selected != null)
        {
            var pool = selected.Where(i => i is >= 0 and <= 12).Distinct().Order().ToArray();
            if (pool.Length < 2) return false;
            Pool = pool;
        }
        Mode = mode;
        if (mode == TrainingMode.Exam) Exam = EmptyScores();
        Next();
        return true;
    }

    public void Next()
    {
        if (Mode == TrainingMode.Review && Missed.Length == 0 || Mode == TrainingMode.Exam && ExamCount >= ExamLength)
            Mode = TrainingMode.Practice;
        var pool = Mode == TrainingMode.Review ? Missed : Pool;
        var options = pool.Length == 1 ? pool : pool.Where(i => i != Shape.Distance).ToArray();
        int n = options[Random.Shared.Next(options.Length)];
        var shapes = IntervalShape.For(n, Direction);
        int target = Random.Shared.Next(shapes.Sum(p => p.Weight));
        foreach (var shape in shapes)
        {
            target -= shape.Weight;
            if (target >= 0) continue;
            Shape = shape;
            break;
        }
        Answer = null;
    }

    public bool CheckAnswer(int semitones)
    {
        if (Answer != null || semitones is < 0 or > 12) return false;
        Answer = semitones;
        int n = Shape.Distance;
        bool correct = n == semitones;
        Scores[n] = Scores[n].Add(correct);
        if (Mode == TrainingMode.Exam) Exam[n] = Exam[n].Add(correct);
        return correct;
    }

    public void ResetStats()
    {
        Array.Fill(Scores, new IntervalScore());
        Start(TrainingMode.Practice);
    }

    public bool IncludeUnison { get; set; }
    public int MaxSemitones { get; set; } = 12;

    public (float Freq1, float Freq2) GenerateQuestion()
    {
        int min = IncludeUnison ? 0 : 1;
        Pool = Enumerable.Range(min, Math.Clamp(MaxSemitones, 1, 12) + 1 - min).ToArray();
        Start(TrainingMode.Practice);
        var (a, b) = Shape.Ordered(Direction);
        return (Frequency(a.Midi), Frequency(b.Midi));
    }

    public static float Frequency(int midi) => 440f * MathF.Pow(2f, (midi - 69) / 12f);
}
