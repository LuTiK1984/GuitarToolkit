using System.Numerics;
using GuitarToolkit.Core.DSP;

namespace GuitarToolkit.Core.Services;

/// <summary>One audio writer, one display reader. Only the reader runs pitch analysis.</summary>
public sealed class TunerEngine
{
    private const int Capacity = 16384;
    private readonly float[] _ring = new float[Capacity];
    private readonly float[] _frame = new float[Capacity];
    private long _written;
    private int _version;
    private long _lastRead;
    private long _start, _rateStart, _readRateStart;
    private int _rate;
    private float _previous;
    private float _smoothed;

    public float Gain { get; set; } = 1;

    // PCM16 from Desktop, normalized doubles from the DAW. No conversion buffer.
    public void ProcessSamples<T>(ReadOnlySpan<T> input, float scale = 1, int sampleRate = 0) where T : INumberBase<T>
    {
        if (input.IsEmpty) return;

        // An odd version marks a write in progress. Publish once per block.
        Interlocked.Increment(ref _version);
        if (sampleRate != _rate)
        {
            _rate = sampleRate;
            _rateStart = _written;
        }
        long end = _written + input.Length;
        for (int i = Math.Max(0, input.Length - _ring.Length); i < input.Length; i++)
            _ring[(int)((_written + i) & (Capacity - 1))] = float.CreateTruncating(input[i]) * scale;
        _written = end;
        Interlocked.Increment(ref _version);
    }

    public bool TryRead(int sampleRate, out float frequency, out float volume)
    {
        frequency = volume = 0;
        int length = sampleRate / 20; // 50 ms, independent of host buffer size.
        if (length <= 0 || length > _frame.Length) return false;

        int version = Volatile.Read(ref _version);
        long end = Volatile.Read(ref _written);
        long rateStart = _rateStart;
        if ((version & 1) != 0 || end == _lastRead || end - Math.Max(_start, rateStart) < length ||
            (_rate > 0 && _rate != sampleRate)) return false;

        int offset = (int)((end - length) % _ring.Length);
        int first = Math.Min(length, _ring.Length - offset);
        var frame = _frame.AsSpan(0, length);
        _ring.AsSpan(offset, first).CopyTo(frame);
        _ring.AsSpan(0, length - first).CopyTo(frame[first..]);

        // Discard a concurrent write rather than blocking the audio thread.
        Interlocked.MemoryBarrier();
        if (Volatile.Read(ref _version) != version) return false;
        if (_readRateStart != rateStart)
        {
            _previous = _smoothed = 0;
            _readRateStart = rateStart;
        }
        _lastRead = end;

        double sum = 0;
        foreach (float sample in frame) sum += sample * sample;
        volume = (float)Math.Sqrt(sum / length) * Gain;
        if (!float.IsFinite(volume)) volume = 0;

        float pitch = volume >= 0.005f ? PitchDetector.DetectPitch(frame, sampleRate) : 0;
        // Confirm a new pitch on the next frame. Never blend across a string change.
        if (pitch == 0 || Math.Abs(pitch - _previous) > _previous * 0.03f)
            _smoothed = 0;
        else
            frequency = _smoothed = _smoothed == 0 ? pitch : 0.6f * pitch + 0.4f * _smoothed;

        _previous = pitch;
        return true;
    }

    public void Reset()
    {
        _start = _lastRead = Volatile.Read(ref _written);
        _previous = _smoothed = 0;
    }
}
