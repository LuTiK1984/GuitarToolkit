using GuitarToolkit.Core.Models;
using GuitarToolkit.Core.Jam;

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

    public static GuitarFingering? Fingering(JamChord chord)
    {
        string type = chord.Quality == "" ? "Major" : chord.Quality;
        if (!ChordTheory.Formulas.ContainsKey(type)) return null;
        return GuitarFingering.For(chord.Root, type).FirstOrDefault(f =>
            chord.Bass == null || f.Pitch(Array.FindIndex(f.Chord.Frets, fret => fret >= 0)) == chord.BassRoot);
    }

    private static float[] Strum(JamChord chord, int frames, int rate)
    {
        if (Fingering(chord) is { } shape)
            return ChordPlayer.Synthesize(shape.Chord, rate, (frames + .5f) / rate);

        // A pitch-accurate voicing for extensions without a catalog fingering.
        var samples = new float[frames];
        int bass = 36 + chord.BassRoot;
        var notes = chord.Intervals.Select(d => 48 + chord.Root + d)
            .Where(n => n % 12 != chord.BassRoot).Prepend(bass);
        int start = 0;
        foreach (var midi in notes)
        {
            InstrumentBank.Mix(samples.AsSpan(start), VoiceKind.Guitar, IntervalTrainer.Frequency(midi), rate, .13f);
            start += Math.Min(rate / 48, frames / 8);
        }
        return samples;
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
        var chords = new Dictionary<(string, int), float[]>();
        for (int i = 0; i < score.Bars.Count; i++)
        {
            token.ThrowIfCancellationRequested();
            int start = i * score.Ticks;
            var bar = score.Bars[i];
            if (mix != ScorePart.Melody)
            {
                foreach (var change in score.Changes(i))
                {
                    if (JamChord.Parse(change.Symbol) is not { } chord) continue;
                    int first = At(start + change.Beat * score.Ticks / score.Beats);
                    int length = At(start + change.End * score.Ticks / score.Beats) - first;
                    var key = (change.Symbol, length);
                    if (!chords.TryGetValue(key, out var strum)) chords[key] = strum = Strum(chord, length, rate);
                    Mix(first, strum, score.ChordVolume / 100f);
                }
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
