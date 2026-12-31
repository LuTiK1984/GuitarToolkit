namespace GuitarToolkit.Core.DSP;

public interface IPlaybackStream
{
    bool Finished { get; }
    int Render(Span<float> output, int rate, long frame);
}

// One producer (the audio callback), one observer (the editor). The sequence
// is replaced as a unit when the user stops playback or chooses another note.
public sealed class SampleSequence(float[] samples, int sampleRate) : IPlaybackStream
{
    public SampleSequence(float[] samples) : this(samples, 0) { }

    internal SampleSequence(float[] beat, int sampleRate, int beats) : this(beat, sampleRate)
    {
        Length = checked(beat.Length * beats);
    }

    public int SampleRate { get; private set; } = sampleRate;
    public void BindRate(int rate)
    {
        if (SampleRate <= 0) SampleRate = rate;
    }

    private int fraction, previousRate;
    private long start = -1;
    private long rendered;
    private int offset;
    public volatile bool Loop;
    public int Length { get; } = samples.Length;
    public bool Finished => offset >= Length;

    // Host progress is always measured in source frames. Carry the remainder
    // through block boundaries so changing buffer size never changes pitch.
    public int ReadAtRate(Span<float> output, int rate) => Render(output, rate, 0);

    public int Render(Span<float> output, int rate, long frame)
    {
        if (Finished || rate <= 0) return 0;
        BindRate(rate);
        if (SampleRate == rate && fraction == 0) return Read(output, frame);
        if (previousRate != rate)
        {
            if (previousRate > 0) fraction = (int)((long)fraction * rate / previousRate);
            previousRate = rate;
        }
        int written = 0;
        long total = rendered;
        if (start < 0) Volatile.Write(ref start, frame);
        float unit = 1f / rate;
        while (written < output.Length && !Finished)
        {
            int i = Length == samples.Length ? offset : offset % samples.Length;
            float a = samples[i];
            float b = i + 1 < samples.Length ? samples[i + 1] : offset + 1 < Length || Loop ? samples[0] : a;
            output[written++] = a + (b - a) * (fraction * unit);
            fraction += SampleRate;
            if (fraction < rate) continue;
            int advance = fraction / rate;
            fraction -= advance * rate;
            if (!Loop) advance = Math.Min(advance, Length - offset);
            offset += advance;
            total += advance;
            if (offset >= Length && Loop) offset %= Length;
        }
        Volatile.Write(ref rendered, total);
        return written;
    }

    public int Read(Span<float> output, long outputFrame = 0)
    {
        if (Finished) return 0;
        if (start < 0) Volatile.Write(ref start, outputFrame);
        int written = 0;
        while (written < output.Length && !Finished)
        {
            int i = Length == samples.Length ? offset : offset % samples.Length;
            int count = Math.Min(samples.Length - i, output.Length - written);
            samples.AsSpan(i, count).CopyTo(output[written..]);
            written += count;
            offset += count;
            if (offset == Length && Loop) offset = 0;
        }
        Volatile.Write(ref rendered, rendered + written);
        return written;
    }

    // Desktop supplies the device clock to discount queued audio. Hosts without
    // a hardware clock report progress at the end of the last processed block.
    public int Position(long? deviceFrame = null)
    {
        long total = Volatile.Read(ref rendered);
        long origin = Volatile.Read(ref start);
        if (total == 0 || origin < 0) return 0;
        long heard = deviceFrame is long frame ? Math.Clamp(frame - origin, 0, total) : total;
        return heard == total && Finished ? Length : (int)(heard % Length);
    }
}
