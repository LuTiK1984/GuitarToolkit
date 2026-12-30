namespace GuitarToolkit.Core.DSP;

// One producer (the audio callback), one observer (the editor). The sequence
// is replaced as a unit when the user stops playback or chooses another note.
public sealed class SampleSequence(float[] samples)
{
    private long start = -1;
    private long rendered;
    private int offset;
    public volatile bool Loop;
    public int Length => samples.Length;
    public bool Finished => offset >= Length;

    public int Read(Span<float> output, long outputFrame = 0)
    {
        if (Finished) return 0;
        if (start < 0) Volatile.Write(ref start, outputFrame);
        int written = 0;
        while (written < output.Length && !Finished)
        {
            int count = Math.Min(Length - offset, output.Length - written);
            samples.AsSpan(offset, count).CopyTo(output[written..]);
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
