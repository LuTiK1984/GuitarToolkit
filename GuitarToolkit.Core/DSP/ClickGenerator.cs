namespace GuitarToolkit.Core.DSP;

public enum ClickSound { Wood, Click, Sine, Kick, HiHat, Bell }

/// <summary>Render the prototype's oscillator layers once, outside the audio callback.</summary>
internal static class ClickGenerator
{
    private enum Wave { Sine, Triangle, Square }

    internal static float[] Render(ClickSound sound, int strength, int sampleRate)
    {
        double f = strength switch { 0 => .77, 1 => 1, _ => 1.44 };
        double amp = strength switch { 0 => .105, 1 => .235, _ => .38 };
        double duration = sound switch
        {
            ClickSound.Wood => .069, ClickSound.Click => .023, ClickSound.Sine => .062,
            ClickSound.Kick => .16, ClickSound.HiHat => .052, _ => .21
        };
        var buffer = new float[(int)Math.Ceiling(sampleRate * duration)];

        void Tone(double hz, double decay, double gain, Wave wave = Wave.Sine, double bend = 1)
        {
            double phase = 0;
            double pitch = hz * f * bend / sampleRate;
            double pitchRatio = Math.Pow(1 / bend, 1 / (.009 * sampleRate));
            double level = amp * gain;
            double decayRatio = Math.Pow(.0001 / level, 1 / ((decay - .001) * sampleRate));
            for (int i = 0; i < decay * sampleRate; i++)
            {
                double t = (double)i / sampleRate;
                double value = wave switch
                {
                    Wave.Triangle => 1 - 4 * Math.Abs(phase - .25 - Math.Floor(phase + .25)),
                    Wave.Square => Square(phase, pitch),
                    _ => Math.Sin(Math.Tau * phase)
                };
                buffer[i] += (float)(value * level * Math.Min(1, t / .001));
                phase += pitch;
                phase -= Math.Floor(phase);
                if (t < .009) pitch = Math.Max(hz * f / sampleRate, pitch * pitchRatio);
                if (t >= .001) level *= decayRatio;
            }
        }

        switch (sound)
        {
            case ClickSound.Wood:
                Tone(735, .069, 1, Wave.Sine, 1.45);
                Tone(1290, .026, .52, Wave.Triangle, 1.3);
                break;
            case ClickSound.Click: Tone(1290, .023, 1, Wave.Triangle, 1.75); break;
            case ClickSound.Sine: Tone(720, .062, 1); break;
            case ClickSound.Kick:
                Tone(86, .16, 1.35, Wave.Sine, 3.6);
                Tone(490, .019, .52, Wave.Triangle, 1.8);
                break;
            case ClickSound.HiHat:
                foreach (int hz in new[] { 3160, 4190, 5380, 6310, 7710 })
                    Tone(hz, .052, .21, Wave.Square, 1.03);
                break;
            case ClickSound.Bell:
                Tone(865, .21, .7);
                Tone(2028, .124, .32);
                Tone(3345, .074, .19);
                break;
        }
        return buffer;
    }

    // PolyBLEP at both edges of the square wave reduces aliasing in the hi-hat.
    private static double Square(double phase, double step)
    {
        double Edge(double p)
        {
            if (p < step) return -Math.Pow(p / step - 1, 2);
            if (p > 1 - step) return Math.Pow((p - 1) / step + 1, 2);
            return 0;
        }
        return (phase < .5 ? 1 : -1) + Edge(phase) - Edge((phase + .5) % 1);
    }
}
