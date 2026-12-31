namespace GuitarToolkit.Core.DSP;

/// <summary>
/// Синтез отдельных нот для тренажёра интервалов.
/// </summary>
public static class NoteSynth
{
    public static float[] GenerateNote(float frequency, int sampleRate = 44100,
        float duration = 0.8f, float volume = 0.3f)
    {
        float[] sound = new float[Math.Max(1, (int)(sampleRate * duration))];
        InstrumentBank.Mix(sound, VoiceKind.Keys, frequency, sampleRate, volume);
        return sound;
    }

    /// <summary>
    /// Синтезирует два звука последовательно (для интервалов).
    /// </summary>
    public static float[] GenerateInterval(float freq1, float freq2,
        int sampleRate = 44100, float noteDuration = 0.8f, float gap = 0.3f)
    {
        float[] note1 = GenerateNote(freq1, sampleRate, noteDuration);
        float[] note2 = GenerateNote(freq2, sampleRate, noteDuration);
        int gapSamples = (int)(gap * sampleRate);

        float[] result = new float[note1.Length + gapSamples + note2.Length];
        Array.Copy(note1, 0, result, 0, note1.Length);
        Array.Copy(note2, 0, result, note1.Length + gapSamples, note2.Length);

        return result;
    }
}
