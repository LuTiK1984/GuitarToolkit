using System.Numerics;

namespace GuitarToolkit.Core.DSP;

/// <summary>Monophonic YIN (de Cheveigné & Kawahara, 2002). Zero means no reliable period.</summary>
public static class PitchDetector
{
    private const float MinHz = 55f;
    private const float MaxHz = 1400f;

    public static float DetectPitch(ReadOnlySpan<float> samples, int sampleRate)
    {
        // Keep YIN's quadratic work bounded even for 96/192 kHz DAW sessions.
        int step = sampleRate / 22050;
        if (step < 2) return Estimate(samples, sampleRate);

        int count = Math.Min(samples.Length, sampleRate / 20) / step;
        Span<float> reduced = stackalloc float[count];
        for (int i = 0; i < count; i++)
        {
            float sum = 0;
            for (int j = 0; j < step; j++) sum += samples[i * step + j];
            reduced[i] = sum / step;
        }
        return Estimate(reduced, (float)sampleRate / step);
    }

    private static float Estimate(ReadOnlySpan<float> samples, float sampleRate)
    {
        int maxLag = (int)Math.Ceiling(sampleRate / MinHz) + 1;
        if (sampleRate <= 2 * MaxHz || samples.Length < 2 * maxLag)
            return 0;

        // Compare equal-length windows at every lag. Keep only the neighbours of the dip.
        var window = samples[..(samples.Length - maxLag)];
        double sum = 0;
        float left = 0, middle = 0, previous = 1;
        for (int lag = 1; lag <= maxLag; lag++)
        {
            float right = SquaredDistance(window, samples[lag..]);
            sum += right;
            float normalized = sum > 0 ? (float)(right * lag / sum) : 1;

            // First convincing YIN minimum. Do not select a global minimum on noise.
            if (previous < 0.12f && normalized >= previous)
            {
                // Refine on the original difference curve, without the normalization bias.
                float curvature = left + right - 2 * middle;
                float shift = curvature > 0 ? 0.5f * (left - right) / curvature : 0;
                float hz = sampleRate / (lag - 1 + Math.Clamp(shift, -0.5f, 0.5f));
                return hz is >= MinHz and <= MaxHz ? hz : 0;
            }

            left = middle;
            middle = right;
            previous = normalized;
        }

        return 0;
    }

    private static float SquaredDistance(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
    {
        var sum = Vector<float>.Zero;
        int i = 0;
        for (; i <= a.Length - Vector<float>.Count; i += Vector<float>.Count)
        {
            var diff = new Vector<float>(a[i..]) - new Vector<float>(b[i..]);
            sum += diff * diff;
        }

        float result = Vector.Sum(sum);
        for (; i < a.Length; i++)
        {
            float diff = a[i] - b[i];
            result += diff * diff;
        }
        return result;
    }
}
