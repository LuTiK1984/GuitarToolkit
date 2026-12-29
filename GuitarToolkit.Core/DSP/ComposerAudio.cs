using GuitarToolkit.Core.Models;

namespace GuitarToolkit.Core.DSP;

public enum ScorePart { Both, Melody, Chords }

public static class ComposerAudio
{
    public static float[] Render(ComposerScore score, ScorePart mix, int rate)
    {
        int At(int tick) => (int)Math.Round((double)tick * rate * 15 / score.Tempo);
        var audio = new float[At(score.Ticks * score.Bars.Count)];
        void Mix(int offset, float[] samples, float gain)
        {
            for (int j = 0; j < samples.Length && offset + j < audio.Length; j++)
                audio[offset + j] += samples[j] * gain;
        }
        var chords = new Dictionary<string, float[]>();
        for (int i = 0; i < score.Bars.Count; i++)
        {
            int start = i * score.Ticks;
            var bar = score.Bars[i];
            if (mix != ScorePart.Melody)
            {
                if (!chords.TryGetValue(bar.Roman, out var strum))
                {
                    var fingering = ComposerScore.Shape(score.Resolve(bar.Roman));
                    strum = ChordPlayer.Synthesize(fingering.Chord, rate, (float)score.Seconds);
                    chords.Add(bar.Roman, strum);
                }
                Mix(At(start), strum, score.ChordVolume / 100f);
            }
            if (mix == ScorePart.Chords) continue;
            foreach (var note in bar.Notes)
            {
                var samples = NoteSynth.GenerateNote(IntervalTrainer.Frequency(note.Midi), rate,
                    (float)(note.Length * 15.0 / score.Tempo), .28f);
                Mix(At(start + note.Start), samples, score.NoteVolume / 100f);
            }
        }
        return audio;
    }
}
