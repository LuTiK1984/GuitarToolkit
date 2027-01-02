using GuitarToolkit.Core.DSP;

namespace GuitarToolkit.Core.Jam;

public readonly record struct JamNote(double At, double Duration, int Track, VoiceKind Voice, int Midi, double Gain);
public record JamMeasure(double Quarters, int Beats, double TempoRatio, JamNote[] Notes);
public record JamRecording(float[] Data, int Rate);
public record JamMedia(JamMeasure[]? Measures = null, JamRecording? Recording = null);

public static class JamArrangement
{
    // One rhythmic cell per genre. A dot leaves space for the player.
    static readonly string[] Kicks = ["x.....x.x..x....","x.......x.x.....","x..x..x.x..x..x.","x.x.xx..x.x.xx..","x.......x.....x.",
        "x..x..x..x...x..","x...x...x...x...","x...............","x.......x.......","x.....x....x..x."];
    static readonly string[] Strums = ["x.....x...x...x.","x...x.xx..x.x.x.","x.x.x.x.x...x.x.","x.xx..x.x.xx..x.","x...x...x...x...",
        "...x..xx.x...xx.","x.....x.x.....x.","x...............","x.......x.......","..x....x..x....x"];

    public static JamMeasure[] Build(JamChart chart)
    {
        int g = chart.Genre;
        string[] meter = chart.Meter.Split('/');
        int beats = int.Parse(meter[0]), unit = int.Parse(meter[1]);
        double quarters = beats * 4d / unit;
        if (chart.Source == JamSource.Audio)
            return Enumerable.Repeat(new JamMeasure(quarters, beats, 1, []), chart.Bars.Length).ToArray();
        int steps = beats * (unit == 4 ? 4 : 2);
        double energy = chart.Feel[0] / 100d, density = chart.Feel[1] / 100d, variation = chart.Feel[2] / 100d, feel = chart.Feel[3] / 100d;
        var random = new Random(412 + g);
        return chart.Bars.Select((name, bar) =>
        {
            var changes = JamNotation.Read(name, beats);
            int index = 0, stride = steps / beats;
            var chord = JamChord.Parse(changes[0].Symbol);
            var next = JamChord.Parse(JamNotation.Read(chart.Bars[chart.Next(bar)], beats)[0].Symbol);
            var notes = new List<JamNote>();
            bool fill = bar % 4 == 3 || chart.Sections.ContainsKey(bar + 1);
            void Hit(double step, double length, int track, VoiceKind kind, int midi, double gain)
            {
                double offset = (step > 0 ? (random.NextDouble() - .5) * .11 * feel : 0);
                if (g is 4 or 9 && (int)step % 4 == 2) offset += g == 4 ? .64 : .23;
                var current = changes[index];
                if (track != 0 && step == current.Beat * stride) offset = 0;
                double begin = track == 0 ? 0 : (double)current.Beat / beats;
                double end = track == 0 ? 1 : (double)current.End / beats;
                double onset = Math.Clamp((step + offset) / steps, begin, end - .002);
                notes.Add(new(onset, Math.Min(end - onset, length / steps), track, kind, midi,
                    gain * (1 - feel * random.NextDouble() * .17) * (.68 + .38 * energy)));
            }
            for (int j = 0; j < steps; j++)
            {
                int slot = j % 16;
                bool kick = Kicks[g][slot] == 'x';
                bool snare = unit == 8 ? j % 12 == 6 : beats == 3 ? j == 4 : j % 8 == 4;
                if (kick) Hit(j, 4, 0, VoiceKind.Kick, 0, .61);
                if (snare && g != 7) Hit(j, 3, 0, VoiceKind.Snare, 0, .47);
                if (j % 2 == 0 && g != 7 && (j % 4 == 0 || density > .35))
                    Hit(j, 2, 0, j == steps - 2 && fill ? VoiceKind.OpenHat : VoiceKind.Hat, 0, j % 4 == 0 ? .23 : .14);
                if (fill && j >= steps - 3 && random.NextDouble() < variation)
                    Hit(j, 2, 0, j == steps - 1 ? VoiceKind.Tom : VoiceKind.Snare, 0, .27);
                if (j == changes[index].End * stride) chord = JamChord.Parse(changes[++index].Symbol);
                if (chord == null) continue;
                bool attack = j == changes[index].Beat * stride;
                int bass = 28 + (chord.Root + 8) % 12;
                if (attack || kick && density > .35 || j % 4 == 0 && g is 4 or 5)
                {
                    int midi = 28 + (chord.BassRoot + 8) % 12;
                    if (!attack && chord.Bass == null && random.NextDouble() < variation) midi += random.Next(2) == 0 ? 12 : chord.Intervals[Math.Min(2, chord.Intervals.Length - 1)];
                    if (!attack && chord.Bass == null && index == changes.Length - 1 && j == steps - 4 && next != null && g == 4) midi = 28 + (next.Root + 7) % 12;
                    Hit(j, g is 5 or 3 ? 1.8 : 3.85, 1, VoiceKind.Bass, midi, .45);
                }
                bool heavy = g is 2 or 3;
                if (attack && j > 0 || Strums[g][slot] == 'x' && (density > .38 || j == 0 || j % 8 == 0))
                {
                    int k = 0;
                    foreach (int interval in chord.Intervals)
                    {
                        if (heavy && interval is not (0 or 7)) continue;
                        Hit(j + .054 * k++, heavy ? 1.55 : g == 5 ? 1.28 : g is 7 or 8 ? 8 : 4, 2,
                            heavy ? VoiceKind.Drive : VoiceKind.Guitar, bass + 12 + interval, heavy ? .27 : g == 7 ? .08 : .14);
                    }
                }
                if (attack || j == steps / 2 && density > .6)
                {
                    foreach (int d in chord.Intervals)
                    {
                        int midi = 53 + (chord.Root + d + 7) % 12;
                        Hit(j, steps * .55, 3, VoiceKind.Keys, midi, g is 7 or 9 ? .21 : .105);
                        if (attack) Hit(j, steps, 4, VoiceKind.Pad, midi, g == 7 ? .23 : .09);
                    }
                }
            }
            return new JamMeasure(quarters, beats, 1, notes.OrderBy(n => n.At).ToArray());
        }).ToArray();
    }
}
