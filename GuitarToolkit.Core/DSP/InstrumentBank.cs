namespace GuitarToolkit.Core.DSP;

public enum VoiceKind { Guitar, Bass, Keys, Pad, Drive, Kick, Snare, Hat, OpenHat, Tom, Click }

/// <summary>Shared, deterministic multisamples. Generate outside the audio callback.</summary>
public static class InstrumentBank
{
    const int Rate = 24000;
    static readonly Lazy<float[]>[] Samples = Enumerable.Range(0, 11 * 7)
        .Select(index => new Lazy<float[]>(() => Bake((VoiceKind)(index / 7), 24 + index % 7 * 12))).ToArray();

    public static double Frequency(double midi) => 440 * Math.Pow(2, (midi - 69) / 12);

    static float[] Bake(VoiceKind kind, int root)
    {
        bool drum = kind >= VoiceKind.Kick;
        double hz = Frequency(root);
        var data = new float[drum ? Rate : Rate * 5];
        var random = new Random(410 + (int)kind);
        double phase = 0, last = 0, filter = 0;
        for (int i = 0; i < data.Length; i++)
        {
            double t = (double)i / Rate;
            double noise = random.NextDouble() * 2 - 1;
            filter += .27 * (noise - filter);
            double high = (noise - last) * .55;
            last = noise;
            double x;
            if (drum)
            {
                phase += Math.Tau * (52 + 133 * Math.Exp(-t * 48)) / Rate;
                x = kind switch
                {
                    VoiceKind.Kick => .94 * Math.Sin(phase) * Math.Exp(-t * 8) + high * .3 * Math.Exp(-t * 300),
                    VoiceKind.Snare => (noise - filter) * .63 * Math.Exp(-t * 16) + Math.Sin(1180 * t) * .46 * Math.Exp(-t * 26),
                    VoiceKind.Tom => Math.Sin(phase * 2.35) * .9 * Math.Exp(-t * 9) + high * .14 * Math.Exp(-t * 60),
                    VoiceKind.Click => Math.Sin(9300 * t) * Math.Exp(-t * 64),
                    _ => high * Math.Exp(-t * (kind == VoiceKind.Hat ? 49 : 8))
                };
            }
            else
            {
                double a = t * Math.Tau * hz;
                double fundamental = Math.Sin(a);
                double pluck = .59 * fundamental + .18 * Math.Sin(a * 2.0007) + .12 * Math.Sin(a * 3.0016) * Math.Exp(-t * 2)
                    + (.08 * Math.Sin(a * 4.004) + .055 * Math.Sin(a * 5.006) + .06 * Math.Sin(a * 7.01)) * Math.Exp(-t * 5);
                x = kind switch
                {
                    VoiceKind.Bass => (.72 * fundamental + .21 * Math.Sin(2 * a) + .08 * Math.Sin(3 * a) * Math.Exp(-t * 6)) * Math.Exp(-1.6 * t),
                    VoiceKind.Keys => (.48 * fundamental + .23 * Math.Sin(a * 1.0019) + .14 * Math.Sin(a * 2.001)
                        + .075 * Math.Sin(a * 3.99) * Math.Exp(-t * 6)) * Math.Exp(-1.18 * t),
                    VoiceKind.Pad => (.45 * fundamental + .35 * Math.Sin(a * .996) + .12 * Math.Sin(a * 2.006)) * Math.Min(1, t * 3) * Math.Exp(-t * .45),
                    VoiceKind.Drive => .58 * Math.Tanh(pluck * 4) * Math.Exp(-t * 2.7),
                    _ => (pluck + .09 * Math.Sin(a * .998) + .07 * noise * Math.Exp(-t * 180)) * Math.Exp(-t * 2.1)
                };
            }
            data[i] = (float)(x * Math.Min(1, i / (drum ? 5d : 40d)) * Math.Min(1, (data.Length - i) / 500d));
        }
        return data;
    }

    public readonly record struct Sample(float[] Wave, double Speed);
    public static Sample Get(VoiceKind kind, double midi)
    {
        int octave = kind >= VoiceKind.Kick ? 0 : Math.Clamp((int)Math.Round((midi - 24) / 12), 0, 6);
        double speed = kind >= VoiceKind.Kick ? Rate : Rate * Math.Pow(2, (midi - 24 - octave * 12) / 12);
        return new(Samples[(int)kind * 7 + octave].Value, speed);
    }

    public static void Mix(Span<float> result, VoiceKind kind, double frequency, int rate, float volume)
    {
        if (frequency <= 0 || rate <= 0) return;
        var sample = Get(kind, 69 + 12 * Math.Log2(frequency / 440));
        double step = sample.Speed / rate;
        int fade = Math.Max(1, Math.Min(rate / 20, result.Length / 3));
        for (int i = 0; i < result.Length; i++)
        {
            double index = i * step;
            if (index >= sample.Wave.Length - 1) break;
            int k = (int)index;
            float v = sample.Wave[k] + (sample.Wave[k + 1] - sample.Wave[k]) * (float)(index - k);
            result[i] += volume * v * Math.Min(1, (result.Length - i) / (float)fade);
        }
    }
}
