using GuitarToolkit.Core.DSP;

namespace GuitarToolkit.Core.Services;

// A UI observer. Audio advances on the device or host, scores on alphaTab.
// A disconnected output invalidates the old clock, including queued samples.
public sealed class PlaybackTransport
{
    private int _generation;
    private double? _previousTick;
    public SampleSequence? Clip { get; private set; }
    public int BeatFrames { get; private set; }

    public SampleSequence Start(float[] samples, int rate, int generation)
    {
        _generation = generation;
        BeatFrames = 0;
        return Clip = new SampleSequence(samples, rate);
    }

    public SampleSequence CountIn(int rate, int generation, double bpm, int speed,
        int numerator, int denominator, int bars, int volume)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rate);
        double seconds = 240 / Math.Max(1, bpm) / Math.Max(1, denominator) / Ratio(speed);
        if (!double.IsFinite(seconds)) throw new ArgumentOutOfRangeException(nameof(bpm));
        int beats = Math.Clamp(numerator, 1, 255) * Math.Clamp(bars, 1, 2);
        BeatFrames = Math.Clamp((int)Math.Round(rate * Math.Clamp(seconds, .04, 10)), 1, int.MaxValue / (beats + 1));
        // Share a single beat even at very slow tempos. No click depends on a UI tick.
        var beat = new float[BeatFrames];
        int length = Math.Min(rate / 30, BeatFrames);
        for (int i = 0; i < length; i++)
            beat[i] = (float)(.004 * Math.Clamp(volume, 0, 100) * Math.Sin(2 * Math.PI * 960 * i / rate)
                * Math.Exp(-6d * i / length));
        _generation = generation;
        return Clip = new SampleSequence(beat, rate, beats);
    }

    public int? Position(int generation, long? deviceFrame) =>
        generation == _generation ? Clip?.Position(deviceFrame) : null;

    public void Pause()
    {
        Clip = null;
        BeatFrames = 0;
        _previousTick = null;
    }

    public void Seek(double tick) => _previousTick = tick;

    public bool Advance(double tick, double loopStart, double loopEnd)
    {
        bool wrap = loopEnd > loopStart && _previousTick is double previous &&
            previous >= loopStart && tick < loopEnd && previous - tick > (loopEnd - loopStart) * .45;
        _previousTick = tick;
        return wrap;
    }

    public static double Ratio(int percent) => Math.Clamp(percent, 25, 200) / 100d;

    // Apply the tempo of this position event, even if the trainer just changed speed.
    public static double? RecordingPosition(double elapsedMs, double original, double modified,
        int speed, double offsetMs, double? durationMs)
    {
        double ratio = original > 0 && modified > 0 ? modified / original : Ratio(speed);
        double target = elapsedMs * ratio + offsetMs;
        return double.IsFinite(target) && target >= 0 && !(target >= durationMs) ? target : null;
    }
}
