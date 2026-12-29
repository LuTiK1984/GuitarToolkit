using GuitarToolkit.Core.Services;
using GuitarToolkit.Core.DSP;
using Xunit;

namespace GuitarToolkit.Tests;

public class MetronomeEngineTests
{
    private static MetronomeEngine Create(string levels, int division = 1, PracticePlan? plan = null)
    {
        var engine = new MetronomeEngine();
        engine.Initialize(48000);
        engine.SetRhythm(levels.Length, division, levels, plan);
        engine.Start();
        return engine;
    }

    [Theory]
    [InlineData(44100, 137, 6)]
    [InlineData(48000, 173, 7)]
    [InlineData(48000, 300, 16)]
    public void SubdivisionsDoNotDriftAcrossAudioBlocks(int sampleRate, int bpm, int division)
    {
        var engine = new MetronomeEngine { BPM = bpm, Sound = ClickSound.Click };
        engine.Initialize(sampleRate);
        engine.SetRhythm(11, division, "21121112111", null);
        engine.Start();
        float[] audio = new float[10 * sampleRate];
        for (int i = 0; i < audio.Length; i += 257)
            engine.ProcessBlock(audio.AsSpan(i, Math.Min(257, audio.Length - i)));
        for (int n = 0; ; n++)
        {
            int position = (int)Math.Ceiling(n * 60d * sampleRate / bpm / division);
            if (position + 2 >= audio.Length) break;
            Assert.True(Math.Abs(audio[position + 1]) > .00001f, $"Missing hit {n} at {position}");
            if (division < 16) Assert.Equal(0f, audio[position]);
        }
    }

    [Fact]
    public void EditingAccentsDoesNotRestartMeasureAndRestMutesSubdivisions()
    {
        var engine = Create("211", 6);
        engine.ProcessBlock(new float[24000], 24000);
        engine.CycleBeat(1);
        engine.CycleBeat(1);
        var rest = new float[24000];
        engine.ProcessBlock(rest, rest.Length);
        Assert.Equal(1, engine.CurrentBeat);
        Assert.True(rest.All(s => s == 0));
        engine.ProcessBlock(rest, rest.Length);
        Assert.Equal(2, engine.CurrentBeat);
        Assert.Contains(rest, s => s != 0);
    }

    [Fact]
    public void CountInSilentBarsRampAndRestartShareTheSameClock()
    {
        var engine = Create("21", 3, new(1, true, 5, 1, 128, 2));
        float[] bar = new float[48000];
        engine.ProcessBlock(bar, bar.Length);
        Assert.Equal(-1, engine.CurrentBar);
        Assert.Equal(0, bar[8001]);
        Array.Clear(bar);
        engine.ProcessBlock(bar, bar.Length);
        Assert.Equal(0, engine.CurrentBar);
        Assert.NotEqual(0, bar[8001]);
        Array.Clear(bar);
        engine.ProcessBlock(bar, 46080);
        Assert.True(bar.All(x => x == 0));
        Assert.Equal(-1, engine.CurrentBeat);
        Assert.Equal(125, engine.CurrentTempo);
        engine.ProcessBlock(bar, 128);
        Assert.Equal(128, engine.CurrentTempo);
        Assert.Equal(2, engine.CurrentBar);
        Assert.Equal(0, engine.CurrentBeat);
        engine.Stop();
        engine.Start();
        engine.ProcessBlock(bar, 128);
        Assert.Equal(-1, engine.CurrentBar);
        Assert.Equal(120, engine.CurrentTempo);
    }

    [Fact]
    public void TempoChangePreservesElapsedFractionOfBeat()
    {
        var engine = Create("2111");
        var audio = new float[12000];
        engine.ProcessBlock(audio, 12000);
        engine.BPM = 240;
        Assert.Equal(240, engine.CurrentTempo);
        engine.ProcessBlock(audio, 6000);
        Assert.Equal(0, engine.CurrentBeat);
        engine.ProcessBlock(audio, 1);
        Assert.Equal(1, engine.CurrentBeat);
    }

    [Fact]
    public void EverySoundMixesWithoutClippingAndStopsWithoutTails()
    {
        var engine = Create("2", 16);
        engine.Volume = 1;
        engine.BPM = 300;
        var peaks = new HashSet<float>();
        foreach (var sound in Enum.GetValues<ClickSound>())
        {
            engine.Sound = sound;
            engine.Start();
            var samples = new float[24000];
            engine.ProcessBlock(samples, samples.Length);
            Assert.True(samples.All(v => float.IsFinite(v) && Math.Abs(v) < 1));
            Assert.True(peaks.Add(samples.Max()));
            engine.Stop();
            Array.Fill(samples, .2f);
            engine.ProcessBlock(samples, samples.Length);
            Assert.True(samples.All(v => v == .2f));
            engine.Preview();
            engine.ProcessBlock(samples, samples.Length);
            Assert.Contains(samples, v => v != .2f);
        }
    }

    [Fact]
    public void InvalidSavedValuesAreNormalized()
    {
        var engine = Create("x0?2", 50, new(8, true, -1, 0, 900, 42));
        Assert.Equal("2012", engine.Levels);
        Assert.Equal(16, engine.Subdivision);
        Assert.Equal(new PracticePlan(2, true, 1, 1, 300, 0), engine.Practice);
    }

    [Theory]
    [InlineData(10, 30)]
    [InlineData(120, 120)]
    [InlineData(500, 300)]
    public void BPM_ClampsToSupportedRange(int input, int expected)
    {
        var engine = new MetronomeEngine();

        engine.BPM = input;

        Assert.Equal(expected, engine.BPM);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(4, 4)]
    [InlineData(16, 16)]
    [InlineData(40, 32)]
    public void BeatsPerMeasure_ClampsToSupportedRange(int input, int expected)
    {
        var engine = new MetronomeEngine();

        engine.BeatsPerMeasure = input;

        Assert.Equal(expected, engine.BeatsPerMeasure);
    }

    [Theory]
    [InlineData(-1f, 0f)]
    [InlineData(0.5f, 0.5f)]
    [InlineData(2f, 1f)]
    public void Volume_ClampsToSupportedRange(float input, float expected)
    {
        var engine = new MetronomeEngine();

        engine.Volume = input;

        Assert.Equal(expected, engine.Volume);
    }

    [Fact]
    public void StartStop_UpdatesRunningState()
    {
        var engine = new MetronomeEngine();

        engine.Start();
        Assert.True(engine.IsRunning);

        engine.Stop();
        Assert.False(engine.IsRunning);
    }

    [Fact]
    public void ProcessBlock_WhenRunning_GeneratesClickAtStart()
    {
        var engine = new MetronomeEngine();
        float[] output = new float[2048];

        engine.Initialize(44100);
        engine.Start();
        engine.ProcessBlock(output, output.Length);

        Assert.Contains(output, sample => MathF.Abs(sample) > 0.0001f);
    }

    [Fact]
    public void ProcessBlock_WhenStopped_LeavesBufferUnchanged()
    {
        var engine = new MetronomeEngine();
        float[] output = Enumerable.Repeat(0.25f, 512).ToArray();

        engine.Initialize(44100);
        engine.ProcessBlock(output, output.Length);

        Assert.All(output, sample => Assert.Equal(0.25f, sample));
    }
}
