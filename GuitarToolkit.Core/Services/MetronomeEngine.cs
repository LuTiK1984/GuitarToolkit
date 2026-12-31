using GuitarToolkit.Core.DSP;

namespace GuitarToolkit.Core.Services;

public sealed record PracticePlan(int CountIn = 0, bool Ramp = false, int Increment = 5,
    int Interval = 4, int Goal = 160, int Silence = 0)
{
    public PracticePlan Normalize() => new(Math.Clamp(CountIn, 0, 2), Ramp, Math.Clamp(Increment, 1, 30),
        Math.Clamp(Interval, 1, 64), Math.Clamp(Goal, 30, 300), Silence is 2 or 4 or 8 ? Silence : 0);

    public bool IsSilent(int bar) => bar >= 0 && Silence > 0 && (bar + 1) % Silence == 0;
}

/// <summary>One BPM pulse per notated beat, subdivided evenly. Only the audio thread advances time.</summary>
public sealed class MetronomeEngine
{
    // One control thread publishes immutable snapshots. Edits to sound, level and tempo keep phase.
    private sealed record Settings(int Generation, bool Playing, int Tempo, string Levels,
        int Division, PracticePlan Practice, ClickSound Sound, int TempoRevision = 0);
    private volatile Settings _settings = new(0, false, 120, "2111", 1, new(), ClickSound.Wood);
    private volatile float _volume = .8f;
    private volatile bool _mute;
    private int _preview;
    private float[][] _bank = [];
    private int _sampleRate, _outputRate;

    private volatile Settings? _active;
    private int _bar, _step;
    private long _phase;
    private volatile int _tempo = 120, _displayBeat = -1, _displayBar;
    // At 300 BPM and 16 subdivisions, at most 17 tails of the 210 ms bell can overlap.
    private readonly Voice[] _voices = new Voice[18];
    private int _voiceCount;

    private struct Voice
    {
        public float[] Samples;
        public double Position;
    }

    public int BPM
    {
        get => _settings.Tempo;
        set => _settings = _settings with { Tempo = Math.Clamp(value, 30, 300), TempoRevision = _settings.TempoRevision + 1 };
    }

    public int BeatsPerMeasure
    {
        get => _settings.Levels.Length;
        set => SetRhythm(value, Subdivision, Levels, Practice);
    }

    public string Levels => _settings.Levels;
    public int Subdivision => _settings.Division;
    public PracticePlan Practice => _settings.Practice;
    public bool IsRunning => _settings.Playing;
    public bool Muted { get => _mute; set => _mute = value; }
    public float Volume { get => _volume; set => _volume = Math.Clamp(value, 0, 1); }
    public ClickSound Sound
    {
        get => _settings.Sound;
        set => _settings = _settings with { Sound = Enum.IsDefined(value) ? value : ClickSound.Wood };
    }

    private bool Started => IsRunning && _active?.Generation == _settings.Generation;
    public int CurrentTempo => Started && _active?.TempoRevision == _settings.TempoRevision ? _tempo : BPM;
    public int CurrentBeat => Started ? _displayBeat : -1;
    public int CurrentBar => Started ? _displayBar : -Practice.CountIn;

    public void SetRhythm(int beats, int division, string? levels, PracticePlan? practice)
    {
        var pattern = new char[Math.Clamp(beats, 1, 32)];
        for (int i = 0; i < pattern.Length; i++)
            pattern[i] = levels != null && i < levels.Length && levels[i] is >= '0' and <= '2'
                ? levels[i] : i == 0 ? '2' : '1';
        _settings = _settings with
        {
            Generation = _settings.Generation + 1, Levels = new string(pattern),
            Division = Math.Clamp(division, 1, 16), Practice = (practice ?? new()).Normalize()
        };
    }

    public void CycleBeat(int beat)
    {
        char[] levels = Levels.ToCharArray();
        levels[beat] = levels[beat] switch { '1' => '2', '2' => '0', _ => '1' };
        _settings = _settings with { Levels = new string(levels) };
    }

    public void Initialize(int sampleRate)
    {
        _outputRate = _sampleRate = sampleRate > 0 ? sampleRate : 44100;
        _bank = Enum.GetValues<ClickSound>().SelectMany(sound =>
            Enumerable.Range(0, 3).Select(level => ClickGenerator.Render(sound, level, _sampleRate))).ToArray();
        _active = null;
    }

    public void Start() => _settings = _settings with { Playing = true, Generation = _settings.Generation + 1 };
    public void Stop() => _settings = _settings with { Playing = false, Generation = _settings.Generation + 1 };
    public void Preview() => Interlocked.Exchange(ref _preview, 1);

    private void Trigger(ClickSound sound, int level)
    {
        if (_voiceCount < _voices.Length)
            _voices[_voiceCount++] = new Voice { Samples = _bank[(int)sound * 3 + level] };
    }

    private void Advance(Settings settings)
    {
        int beat = _step / settings.Division;
        bool down = _step % settings.Division == 0;
        var plan = settings.Practice;
        bool silent = plan.IsSilent(_bar);
        if (down)
        {
            if (beat == 0 && _bar > 0 && plan.Ramp && _bar % plan.Interval == 0 && _tempo < plan.Goal)
                _tempo = Math.Min(plan.Goal, _tempo + plan.Increment);
            _displayBar = _bar;
            _displayBeat = silent ? -1 : beat;
        }
        int level = _bar < 0 ? (beat == 0 ? 2 : 1) : settings.Levels[beat] - '0';
        if (!silent && level != 0 && (_bar >= 0 || down))
            Trigger(settings.Sound, down ? level : 0);

        if (++_step == settings.Levels.Length * settings.Division)
        {
            _step = 0;
            _bar++;
        }
    }

    public void ProcessBlock(float[] output, int numSamples) => ProcessBlock(output.AsSpan(0, numSamples));

    public void ProcessBlock(Span<float> output) => ProcessBlock(output, _sampleRate);

    public void ProcessBlock(Span<float> output, int sampleRate)
    {
        if (_bank.Length == 0 || sampleRate <= 0) return;
        if (sampleRate != _outputRate)
        {
            _phase = (long)Math.Round((double)_phase * sampleRate / _outputRate);
            _outputRate = sampleRate;
        }
        double step = (double)_sampleRate / sampleRate;
        var settings = _settings;
        long period = 60L * sampleRate;
        var active = _active;
        if (active?.Generation != settings.Generation)
        {
            _voiceCount = _step = 0;
            _phase = period;
            _bar = -settings.Practice.CountIn;
            _tempo = settings.Tempo;
        }
        else if (active.TempoRevision != settings.TempoRevision)
            _tempo = settings.Tempo;
        _active = settings;
        if (Interlocked.Exchange(ref _preview, 0) != 0 && !settings.Playing)
        {
            _voiceCount = 0;
            Trigger(settings.Sound, 1);
        }

        float volume = _mute ? 0 : _volume;
        foreach (ref float sample in output)
        {
            if (settings.Playing)
            {
                // Carry the fractional remainder across both subdivisions and host buffers.
                if (_phase >= period)
                {
                    _phase -= period;
                    Advance(settings);
                }
                _phase += _tempo * settings.Division;
            }
            else if (_voiceCount == 0) break;

            float mixed = 0;
            for (int j = _voiceCount - 1; j >= 0; j--)
            {
                ref var voice = ref _voices[j];
                int i = (int)voice.Position;
                float a = voice.Samples[i];
                float b = i + 1 < voice.Samples.Length ? voice.Samples[i + 1] : 0;
                mixed += a + (b - a) * (float)(voice.Position - i);
                voice.Position += step;
                if (voice.Position >= voice.Samples.Length)
                    voice = _voices[--_voiceCount];
            }
            sample += mixed * volume;
        }
    }
}
