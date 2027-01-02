using GuitarToolkit.Core.DSP;

namespace GuitarToolkit.Core.Jam;

// A score and instrument references are prepared before handing the stream to the host.
// All mutable voice and transport state has one writer, the audio thread.
public sealed class JamStream : IPlaybackStream
{
    readonly record struct Hit(JamNote Note, InstrumentBank.Sample Sound);
    struct Voice
    {
        public InstrumentBank.Sample Sample;
        public double Offset, Remaining, Gain, Speed;
        public int Track;
    }

    private readonly JamChart chart;
    private readonly JamMeasure[] measures;
    private readonly JamRecording? recording;
    private readonly Hit[][] hits;
    private readonly Voice[] voices = new Voice[72];
    private readonly InstrumentBank.Sample click = InstrumentBank.Get(VoiceKind.Click, 0);
    private float[] gains = [];
    private int bar, eventIndex, voiceCount, cycles, count, previousClick = -1;
    private double phase, seconds, factor = 1;
    private long position;
    private volatile bool done;
    private volatile int tempo;
    private bool silent;
    public bool Finished => done;
    public int Tempo { get => tempo; set => tempo = Math.Clamp(value, 30, 260); }

    public JamStream(JamChart source, JamMedia? media, int start, double fraction, int countIn)
    {
        chart = source.Copy();
        if (!chart.Valid()) throw new ArgumentException("Некорректный джем");
        bar = chart.Contains(start) ? start : chart.Start;
        count = Math.Clamp(countIn, 0, 2);
        phase = count > 0 ? 0 : Math.Clamp(fraction, 0, .999999);
        recording = media?.Recording;
        measures = media?.Measures ?? JamArrangement.Build(chart);
        if (measures.Length != chart.Bars.Length) throw new ArgumentException("Длина партитуры изменилась");
        hits = measures.Select(m => m.Notes.Select(n => new Hit(n, InstrumentBank.Get(n.Voice, n.Midi))).ToArray()).ToArray();
        Tempo = chart.Tempo;
        SetMix(chart.Parts);
        BeginBar();
        var measure = measures[bar];
        seconds = 60 * measure.Quarters / (tempo * measure.TempoRatio);
        while (eventIndex < hits[bar].Length && hits[bar][eventIndex].Note.At < phase - 1e-8)
        {
            var e = hits[bar][eventIndex++];
            double elapsed = (phase - e.Note.At) * seconds;
            double remaining = e.Note.Duration * seconds - elapsed;
            if (remaining > 0 && voiceCount < voices.Length)
            {
                Start(e.Sound, e.Note.Track, e.Note.Gain, remaining, e.Note.Voice >= VoiceKind.Kick ? 1 : factor);
                voices[voiceCount - 1].Offset = elapsed * voices[voiceCount - 1].Speed;
            }
        }
        Publish();
    }

    public void SetMix(JamPart[] parts)
    {
        if (parts.Length != chart.Parts.Length) return;
        bool solo = parts.Any(p => p.Solo);
        Volatile.Write(ref gains, parts.Select(p => p.Mute || solo && !p.Solo ? 0f : p.Volume * .01f).ToArray());
    }

    // One atomic snapshot. 14 bits for the bar, 20 fractional bits, 2 count-in bits.
    void Publish() => Volatile.Write(ref position, ((long)cycles << 36) | ((long)count << 34)
        | ((long)bar << 20) | (long)(Math.Clamp(phase, 0, .99999999) * 1048576));
    public (int Bar, double Fraction, int Count, int Cycles) Position
    {
        get
        {
            long v = Volatile.Read(ref position);
            return ((int)(v >> 20 & 16383), (v & 1048575) / 1048576d, (int)(v >> 34 & 3), (int)(v >> 36));
        }
    }

    void BeginBar()
    {
        int delta = chart.Source == JamSource.Tab ? chart.Shift : 0;
        if (chart.Coach == 4) delta += ((cycles % 12) * 7 + 6) % 12 - 6;
        factor = Math.Pow(2, delta / 12d);
        silent = chart.Coach == 1 && ((long)cycles * chart.Length + chart.Offset(bar)) / 4 % 2 == 1;
        if (silent) voiceCount = 0;
        eventIndex = 0;
        previousClick = -1;
    }

    void Start(InstrumentBank.Sample sample, int track, double gain, double length, double pitch)
    {
        if (voiceCount == voices.Length) return;
        voices[voiceCount++] = new Voice { Sample = sample, Track = track, Gain = gain, Remaining = length, Speed = sample.Speed * pitch };
    }

    public int Render(Span<float> output, int rate, long frame)
    {
        if (done || rate <= 0) return 0;
        var mix = Volatile.Read(ref gains);
        int written = 0;
        double dt = 1d / rate;
        while (written < output.Length && !done)
        {
            var measure = measures[bar];
            seconds = 60 * measure.Quarters / (tempo * measure.TempoRatio);
            double interval = dt / seconds;
            double level = chart.Coach == 3 ? Math.Min(1.45, .65 + cycles * .10) : 1;
            var events = hits[bar];
            while (written < output.Length && phase < 1)
            {
                double sum = 0;
                if (count > 0)
                {
                    int beat = (int)(phase * measure.Beats);
                    if (beat != previousClick)
                    {
                        Start(click, -1, .27, .12, beat == 0 ? 1.38 : 1);
                        previousClick = beat;
                    }
                }
                else if (!silent && recording != null)
                {
                    double index = (bar + phase) * 60 * measure.Quarters / chart.OriginalTempo * recording.Rate;
                    int k = (int)index;
                    if (k >= 0 && k < recording.Data.Length - 1)
                        sum = (recording.Data[k] + (recording.Data[k + 1] - recording.Data[k]) * (index - k)) * mix[0];
                    else phase = 1;
                }
                else if (!silent)
                {
                    while (eventIndex < events.Length && events[eventIndex].Note.At <= phase)
                    {
                        var e = events[eventIndex++];
                        Start(e.Sound, e.Note.Track, e.Note.Gain, e.Note.Duration * seconds,
                            e.Note.Voice >= VoiceKind.Kick ? 1 : factor);
                    }
                }
                for (int j = voiceCount - 1; j >= 0; j--)
                {
                    ref Voice v = ref voices[j];
                    int k = (int)v.Offset;
                    var wave = v.Sample.Wave;
                    if (k >= wave.Length - 1 || v.Remaining <= 0)
                    {
                        voices[j] = voices[--voiceCount];
                        continue;
                    }
                    double sample = wave[k] + (wave[k + 1] - wave[k]) * (v.Offset - k);
                    sum += sample * v.Gain * Math.Min(1, 40 * v.Remaining) * (v.Track < 0 ? 1 : mix[v.Track]);
                    v.Remaining -= dt;
                    v.Offset += dt * v.Speed;
                }
                sum *= level;
                output[written++] = (float)(sum / (1 + .38 * Math.Abs(sum) + .13 * sum * sum));
                phase += interval;
            }
            if (phase < 1) break;
            phase -= 1;
            if (count > 0) count--;
            else if (bar != chart.End) bar = chart.Next(bar);
            else if (!chart.Loop) { done = true; break; }
            else
            {
                cycles++;
                bar = chart.Start;
                if (chart.Coach == 2 && tempo < chart.Target) Tempo = Math.Min(chart.Target, tempo + chart.Step);
            }
            BeginBar();
        }
        Publish();
        return written;
    }
}
