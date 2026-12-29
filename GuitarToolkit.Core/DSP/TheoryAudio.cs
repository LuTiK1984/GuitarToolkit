using GuitarToolkit.Core.Models;

namespace GuitarToolkit.Core.DSP;

public static class TheoryAudio
{
    public static float[] Interval(IntervalShape pair, IntervalDirection direction, int sampleRate)
    {
        var (a, b) = pair.Ordered(direction);
        float first = IntervalTrainer.Frequency(a.Midi), second = IntervalTrainer.Frequency(b.Midi);
        if (direction != IntervalDirection.Together)
            return NoteSynth.GenerateInterval(first, second, sampleRate, .72f, .14f);

        var low = NoteSynth.GenerateNote(first, sampleRate, 1.3f, .19f);
        var high = NoteSynth.GenerateNote(second, sampleRate, 1.3f, .19f);
        for (int i = 0; i < low.Length; i++) low[i] += high[i];
        return low;
    }

    public static float[] Scale(CircleKey key, int sampleRate)
    {
        int step = (int)(sampleRate * .45);
        var audio = new float[step * 8];
        int i = 0;
        foreach (int d in key.Scale.Intervals.Append(12))
            NoteSynth.GenerateNote(IntervalTrainer.Frequency(60 + key.Root + d), sampleRate, .4f, .25f)
                .CopyTo(audio, step * i++);
        return audio;
    }

    public static float[] Progression(IReadOnlyList<KeyChord> chords, int sampleRate)
    {
        int step = (int)(sampleRate * .85f);
        var audio = new float[step * chords.Count];
        for (int i = 0; i < chords.Count; i++)
        {
            var c = chords[i];
            var shape = GuitarFingering.For(c.Root, c.Type)[0];
            ChordPlayer.Synthesize(shape.Chord, sampleRate, .85f).AsSpan(0, step).CopyTo(audio.AsSpan(step * i));
        }
        return audio;
    }
}
