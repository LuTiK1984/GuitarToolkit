using GuitarToolkit.Core.DSP;
using GuitarToolkit.Core.Models;
using GuitarToolkit.Core.Services;
using Xunit;

namespace GuitarToolkit.Tests;

public class PitchDetectionTests
{
    private static float[] Tone(double hz, int rate, bool harmonics = false)
    {
        var samples = new float[rate / 20];
        for (int i = 0; i < samples.Length; i++)
        {
            double phase = 2 * Math.PI * hz * i / rate;
            double signal = Math.Sin(phase);
            if (harmonics)
                signal += 0.5 * Math.Sin(2 * phase) + 0.25 * Math.Sin(3 * phase) + 0.125 * Math.Sin(4 * phase);
            samples[i] = (float)(0.4 * signal);
        }
        return samples;
    }

    private static void AssertPitch(double expected, float actual, double tolerance = 1)
    {
        double error = 1200 * Math.Log2(actual / expected);
        Assert.True(Math.Abs(error) <= tolerance, $"{expected:F3} Hz -> {actual:F3} Hz ({error:F2} cents)");
    }

    [Theory]
    [InlineData(44100)]
    [InlineData(48000)]
    [InlineData(96000)]
    public void PureSine_TracksChromaticNotesAndOctaves(int rate)
    {
        for (int midi = 36; midi <= 88; midi++)
        {
            double hz = 440 * Math.Pow(2, (midi - 69) / 12d);
            AssertPitch(hz, PitchDetector.DetectPitch(Tone(hz, rate), rate));
        }
    }

    [Theory]
    [InlineData(44100)]
    [InlineData(48000)]
    [InlineData(96000)]
    public void AllTunings_MeasureSmallDeviationsFromOpenStrings(int rate)
    {
        foreach (var strings in Tunings.All.Values)
        for (int i = 0; i < strings.Length; i++)
        foreach (int cents in new[] { -10, -5, 0, 5, 10 })
        {
            double hz = NoteUtils.NoteToFrequency(strings[i]) * Math.Pow(2, cents / 1200d);
            float pitch = PitchDetector.DetectPitch(Tone(hz, rate, harmonics: true), rate);
            AssertPitch(hz, pitch);
            var (index, error) = Tunings.ClosestString(pitch, strings, 440);
            Assert.Equal(i, index);
            Assert.InRange(error, cents - 1f, cents + 1f);
        }
    }

    [Theory]
    [InlineData(44100, 1102, 82.40689)]
    [InlineData(44100, 1024, 110)]
    [InlineData(48000, 64, 110)]
    [InlineData(48000, 128, 65.40639)]
    [InlineData(96000, 512, 73.41619)]
    [InlineData(192000, 4096, 329.62756)]
    public void Stream_TracksDecayingStringWithNoiseAcrossRingWraps(int rate, int block, double hz)
    {
        var tuner = new TunerEngine();
        var random = new Random(31);
        var samples = new double[block];
        int readings = 0;
        int nextRead = rate / 20;
        for (int start = 0; start < rate; start += block)
        {
            for (int i = 0; i < block; i++)
            {
                double time = (start + i) / (double)rate;
                double phase = 2 * Math.PI * hz * time;
                samples[i] = Math.Exp(-2 * time) * (0.25 * Math.Sin(phase) +
                    0.4 * Math.Sin(2 * phase) + 0.1 * Math.Sin(3 * phase)) + 0.002 * (random.NextDouble() - 0.5);
            }

            tuner.ProcessSamples<double>(samples);
            if (start + block < nextRead) continue;
            nextRead += rate / 25;
            Assert.True(tuner.TryRead(rate, out float frequency, out float volume));
            Assert.True(volume > 0);
            if (++readings > 1) AssertPitch(hz, frequency, 2);
        }
        Assert.True(readings >= 20);
    }

    [Fact]
    public void Stream_RejectsSilenceNoiseDcAndInvalidAudio()
    {
        const int rate = 44100;
        var random = new Random(31);
        var tuner = new TunerEngine();
        var samples = new float[rate / 20];
        for (int frame = 0; frame < 100; frame++)
        {
            for (int i = 0; i < samples.Length; i++)
                samples[i] = frame switch
                {
                    0 => 0,
                    1 => 0.2f,
                    2 => float.NaN,
                    _ => (float)(random.NextDouble() - 0.5) * 0.04f
                };
            tuner.ProcessSamples<float>(samples);
            Assert.True(tuner.TryRead(rate, out float pitch, out float volume));
            Assert.Equal(0, pitch);
            Assert.True(float.IsFinite(volume));
        }
    }

    [Fact]
    public void Stream_SteadyStateUsesNoManagedAllocations()
    {
        var tuner = new TunerEngine();
        var block = Tone(110, 48000, true).Select(x => (double)x).ToArray();
        tuner.ProcessSamples<double>(block);
        tuner.TryRead(48000, out _, out _);

        long start = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 10; i++)
        {
            tuner.ProcessSamples<double>(block);
            tuner.TryRead(48000, out _, out _);
        }
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - start);
    }

    [Fact]
    public void Stream_ClearsOldPitchOnStringChangeSilenceAndReset()
    {
        var tuner = new TunerEngine();
        float Read(int hz)
        {
            tuner.ProcessSamples<float>(Tone(hz, 48000));
            Assert.True(tuner.TryRead(48000, out float pitch, out _));
            Assert.False(tuner.TryRead(48000, out _, out _));
            return pitch;
        }

        Assert.Equal(0, Read(110));
        AssertPitch(110, Read(110));
        Assert.Equal(0, Read(196));
        AssertPitch(196, Read(196));
        Assert.Equal(0, Read(0));
        Assert.Equal(0, Read(110));
        AssertPitch(110, Read(110));
        tuner.Reset();
        Assert.Equal(0, Read(110));
    }

    [Fact]
    public void DesktopPcm16_GainEnablesQuietStringWithoutShiftingPitch()
    {
        var tuner = new TunerEngine();
        var samples = Tone(110, 44100).Select(x => (short)(x * 100)).ToArray();
        foreach (float gain in new[] { 1f, 10f })
        {
            tuner.Gain = gain;
            for (int i = 0; i < 2; i++)
            {
                tuner.ProcessSamples<short>(samples, 1f / 32768);
                Assert.True(tuner.TryRead(44100, out float pitch, out _));
                if (gain == 1 || i == 0) Assert.Equal(0, pitch);
                else AssertPitch(110, pitch);
            }
        }
    }

    [Fact]
    public void GuitarTarget_UsesSelectedTuningAndReferenceInsteadOfNearestSemitone()
    {
        var standard = Tunings.All["Стандарт (EADGBe)"];
        var dropD = Tunings.All["Drop D (DADGBe)"];
        float e2 = NoteUtils.NoteToFrequency("E2", 432);
        Assert.InRange(Tunings.ClosestString(e2, standard, 432).Cents, -0.01f, 0.01f);
        Assert.InRange(Tunings.ClosestString(e2, dropD, 432).Cents, 199.99f, 200.01f);
        Assert.Equal(-1, Tunings.ClosestString(440, standard, 440).Index);
        Assert.Equal("E2", NoteUtils.FrequencyToNote(e2, 432, true).Note);
        Assert.Equal("E4", NoteUtils.FrequencyToNote(329.628f, 440, true).Note);
    }

    [Theory]
    [InlineData(440, 0)]
    [InlineData(441.27, 5)]
    [InlineData(438.74, -5)]
    [InlineData(445, 19.56)]
    public void Chromatic_MeasuresCentsFromAudio(double hz, double expected)
    {
        float frequency = PitchDetector.DetectPitch(Tone(hz, 44100, true), 44100);
        var (note, cents) = NoteUtils.FrequencyToNote(frequency, includeOctave: true);
        Assert.Equal("A4", note);
        Assert.InRange(cents, expected - 0.5, expected + 0.5);
    }
}
