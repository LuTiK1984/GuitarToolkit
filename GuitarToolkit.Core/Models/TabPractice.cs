namespace GuitarToolkit.Core.Models;

public sealed record TabBookmark(string Path, string Name, int Track, int From, int To, int Speed, int Target, bool Done = false)
{
    public Guid Id { get; init; } = Guid.NewGuid();
}

public enum PracticeMode { Off, Accelerate, Alternate }

public sealed class TabPractice
{
    public int Speed { get; private set; } = 100;
    public (int A, int B)? Loop { get; private set; }

    public void SetSpeed(int percent)
    {
        Speed = Math.Clamp(percent, 25, 200);
        Stop();
    }

    public bool SelectLoop(int from, int to, int measures)
    {
        if (from < 0 || from > to || to >= measures) return false;
        Loop = (from, to);
        return true;
    }

    public void ClearLoop()
    {
        Loop = null;
        Stop();
    }

    public void CompletePass() => Speed = Complete(Speed);

    public Guid[] MatchingBookmarks(IEnumerable<TabBookmark> marks, int track, bool pending)
    {
        if (Loop is not { } loop) return [];
        return marks.Where(m => m.Track == track && m.From == loop.A && m.To == loop.B)
            .Where(m => pending || m.Speed != Speed || (Mode == PracticeMode.Accelerate && m.Target != Target))
            .Select(m => m.Id).ToArray();
    }

    public PracticeMode Mode { get; private set; }
    public int Repeats { get; private set; }
    public int Every { get; private set; } = 2;
    public int Step { get; private set; } = 5;
    public int Target { get; private set; } = 100;
    public bool MyTurn => Mode == PracticeMode.Alternate && Repeats / Every % 2 == 1;

    public void Start(PracticeMode mode, int every, int step, int target)
    {
        Repeats = 0;
        Mode = mode;
        Every = Math.Clamp(every, 1, 20);
        Step = Math.Clamp(step, 1, 100);
        Target = Math.Clamp(target, 25, 200);
    }

    public void Stop() { Repeats = 0; Mode = PracticeMode.Off; }

    public int Complete(int speed)
    {
        if (Mode == PracticeMode.Off) return speed;
        Repeats++;
        if (Mode == PracticeMode.Accelerate && Repeats % Every == 0)
        {
            speed = Math.Max(speed, Math.Min(Target, speed + Step));
            if (speed >= Target) Mode = PracticeMode.Off;
        }
        return speed;
    }

    // The playback sequence includes repeated measures and alternate endings.
    public static int Locate(IReadOnlyList<double> starts, double tick)
    {
        int lo = 0, hi = starts.Count;
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            if (starts[mid] <= tick) lo = mid + 1;
            else hi = mid;
        }
        return Math.Max(0, lo - 1);
    }
}
