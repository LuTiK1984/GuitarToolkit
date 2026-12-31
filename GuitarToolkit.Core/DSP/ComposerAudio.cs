using GuitarToolkit.Core.Models;

namespace GuitarToolkit.Core.DSP;

public enum ScorePart { Both, Melody, Chords }

public static class ComposerAudio
{
    public static int FrameAt(int tick, int rate, int tempo) =>
        checked((int)Math.Round((double)tick * rate * 15 / tempo));

    // A note starts on the same rounded sample used by Render, including
    // fractional beat lengths. Silence between notes clears the highlight.
    public static (double Position, ScoreNote? Note) Locate(ComposerScore score, int rate, int frame)
    {
        int count = score.Bars.Count;
        int ticks = score.Ticks;
        if (count == 0 || frame >= FrameAt(count * ticks, rate, score.Tempo)) return (count, null);
        frame = Math.Max(0, frame);
        int tick = (int)Math.Round(frame * (double)score.Tempo / (15d * rate));
        int At(int t) => FrameAt(t, rate, score.Tempo);
        if (At(tick) > frame) tick--;
        int bar = tick / ticks;
        double position = (tick + (frame - At(tick)) / (double)(At(tick + 1) - At(tick))) / ticks;
        int local = tick % ticks;
        foreach (var note in score.Bars[bar].Notes)
            if (note.Start <= local && local < note.Start + note.Length) return (position, note);
        return (position, null);
    }

    public static float[] Render(ComposerScore score, ScorePart mix, int rate, CancellationToken token = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rate);
        if (score.Tempo is < 35 or > 260) throw new ArgumentOutOfRangeException(nameof(score));
        token.ThrowIfCancellationRequested();
        int At(int tick) => FrameAt(tick, rate, score.Tempo);
        var audio = new float[At(score.Ticks * score.Bars.Count)];
        void Mix(int offset, float[] samples, float gain)
        {
            for (int j = 0; j < samples.Length && offset + j < audio.Length; j++)
                audio[offset + j] += samples[j] * gain;
        }
        var chords = new Dictionary<string, float[]>();
        for (int i = 0; i < score.Bars.Count; i++)
        {
            token.ThrowIfCancellationRequested();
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
                token.ThrowIfCancellationRequested();
                int first = At(start + note.Start);
                int frames = At(start + note.Start + note.Length) - first;
                var samples = NoteSynth.GenerateNote(IntervalTrainer.Frequency(note.Midi), rate,
                    (frames + .5f) / rate, .28f);
                Mix(first, samples, score.NoteVolume / 100f);
            }
        }
        return audio;
    }
}
