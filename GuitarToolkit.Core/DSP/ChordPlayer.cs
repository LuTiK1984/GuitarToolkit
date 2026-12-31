using GuitarToolkit.Core.Models;

namespace GuitarToolkit.Core.DSP;

/// <summary>
/// Синтезатор звучания аккордов с плавным затуханием.
/// </summary>
public static class ChordPlayer
{
    private static readonly float[] OpenStringFreqs =
    {
        82.41f, 110.00f, 146.83f, 196.00f, 246.94f, 329.63f
    };

    public static float[] Synthesize(
        ChordDefinition chord,
        int sampleRate = 44100,
        float duration = 2.0f,
        float strumDelay = 0.025f)
    {
        int totalSamples = (int)(duration * sampleRate);
        float[] buffer = new float[totalSamples];

        for (int s = 0; s < 6; s++)
        {
            int fret = chord.Frets[s];
            if (fret < 0) continue;

            float freq = OpenStringFreqs[s] * MathF.Pow(2f, fret / 12f);
            int offset = (int)(s * strumDelay * sampleRate);

            if (offset >= 0 && offset < totalSamples)
                InstrumentBank.Mix(buffer.AsSpan(offset), VoiceKind.Guitar, freq, sampleRate, .13f);
        }

        return buffer;
    }
}
