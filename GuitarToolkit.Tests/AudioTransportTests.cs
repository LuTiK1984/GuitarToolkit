using GuitarToolkit.Core.DSP;
using GuitarToolkit.Core.Services;
using Xunit;

namespace GuitarToolkit.Tests;

public class AudioTransportTests
{
    [Theory]
    [InlineData(44100, 48000)]
    [InlineData(48000, 96000)]
    [InlineData(96000, 44100)]
    public void RateChangeKeepsFractionOfBeatAndActiveBar(int before, int after)
    {
        var engine = new MetronomeEngine();
        engine.Initialize(before);
        engine.Start();
        engine.ProcessBlock(new float[before / 4].AsSpan(), before);
        engine.ProcessBlock(new float[after / 4].AsSpan(), after);
        Assert.Equal(0, engine.CurrentBeat);
        engine.ProcessBlock(new float[1].AsSpan(), after);
        Assert.Equal(1, engine.CurrentBeat);
        Assert.Equal(0, engine.CurrentBar);
    }

    [Theory]
    [InlineData(44100, 96000)]
    [InlineData(96000, 44100)]
    [InlineData(48000, 44100)]
    public void CursorStaysInSourceFramesAndDoesNotDriftAcrossBlocks(int source, int output)
    {
        var sequence = new SampleSequence(new float[source], source) { Loop = true };
        var buffer = new float[127];
        for (int i = 0; i < output * 2; i += buffer.Length)
        {
            int n = Math.Min(buffer.Length, output * 2 - i);
            Assert.Equal(n, sequence.ReadAtRate(buffer.AsSpan(0, n), output));
        }
        Assert.Equal(0, sequence.Position());
        Assert.False(sequence.Finished);
        sequence.Loop = false;
        sequence.ReadAtRate(buffer, source);
        Assert.Equal(buffer.Length, sequence.Position());
    }

    [Fact]
    public void StreamKeepsFractionWhenHostReturnsToSourceRate()
    {
        IPlaybackStream stream = new SampleSequence([0, 1, 0, -1], 48000);
        float[] sample = new float[1];
        stream.Render(sample, 96000, 0);
        stream.Render(sample, 48000, 1);
        Assert.Equal(.5f, sample[0], 5);
    }

    [Fact]
    public void InterpolationUsesNextLoopAndFinishesWhenLoopIsReleased()
    {
        var sequence = new SampleSequence([0, 1, 0, -1], 48000) { Loop = true };
        var buffer = new float[8];
        Assert.Equal(8, sequence.ReadAtRate(buffer, 96000));
        Assert.Equal(new float[] { 0, .5f, 1, .5f, 0, -.5f, -1, -.5f }, buffer);
        sequence.Loop = false;
        Assert.Equal(2, sequence.ReadAtRate(buffer, 24000));
        Assert.Equal(4, sequence.Position());
        Assert.True(sequence.Finished);
    }

    [Fact]
    public void RateChangeDoesNotMixOldSamplesOrReusePitchConfirmation()
    {
        var tuner = new TunerEngine();
        static float[] Tone(int rate) => Enumerable.Range(0, rate / 20)
            .Select(i => (float)Math.Sin(2 * Math.PI * 220 * i / rate)).ToArray();
        var a = Tone(48000);
        var b = Tone(44100);
        tuner.ProcessSamples<float>(a, sampleRate: 48000);
        Assert.True(tuner.TryRead(48000, out _, out _));
        tuner.ProcessSamples<float>(b.AsSpan(0, 32), sampleRate: 44100);
        Assert.False(tuner.TryRead(44100, out _, out _));
        Assert.False(tuner.TryRead(48000, out _, out _));
        tuner.ProcessSamples<float>(b.AsSpan(32), sampleRate: 44100);
        Assert.True(tuner.TryRead(44100, out float first, out _));
        Assert.Equal(0, first);
        tuner.ProcessSamples<float>(b, sampleRate: 44100);
        Assert.True(tuner.TryRead(44100, out float second, out _));
        Assert.InRange(second, 219, 221);
    }

    [Theory]
    [InlineData(4, 4, 100, 24000)]
    [InlineData(6, 8, 50, 24000)]
    [InlineData(3, 4, 125, 19200)]
    public void CountInUsesDeviceFramesEvenIfUiNeverPolls(int beats, int unit, int speed, int period)
    {
        var transport = new PlaybackTransport();
        var clip = transport.CountIn(48000, 7, 120, speed, beats, unit, 2, 80);
        Assert.Equal(period * 2 * beats, clip.Length);
        var output = new float[clip.Length + 100];
        for (int i = 0; i < output.Length; i += 127)
            clip.Read(output.AsSpan(i, Math.Min(127, output.Length - i)), 300 + i);
        for (int i = 0; i < clip.Length; i += period)
        {
            Assert.True(output[i + 1] > .01f);
            Assert.Equal(0, output[i + period - 1]);
        }
        Assert.Equal(clip.Length - 100, transport.Position(7, clip.Length + 200));
        Assert.Equal(clip.Length, transport.Position(7, clip.Length + 300));
        Assert.Null(transport.Position(8, 0));
        transport.Pause();
        Assert.Null(transport.Position(7, 300));
    }

    [Fact]
    public void OnlyPlaybackWrapCountsAsARepeat()
    {
        var transport = new PlaybackTransport();
        Assert.False(transport.Advance(3999, 2000, 4000));
        Assert.True(transport.Advance(2010, 2000, 4000));
        transport.Seek(2000);
        Assert.False(transport.Advance(2001, 2000, 4000));
        transport.Advance(3920, 2000, 4000);
        transport.Pause();
        Assert.False(transport.Advance(2000, 2000, 4000));
    }

    [Fact]
    public void BackingUsesEventTempoAndOffsetEvenAfterTrainerStep()
    {
        Assert.Equal(4100, PlaybackTransport.RecordingPosition(5000, 120, 96, 90, 100, 6000));
        Assert.Equal(4400, PlaybackTransport.RecordingPosition(5000, 0, 0, 90, -100, null));
        Assert.Null(PlaybackTransport.RecordingPosition(0, 120, 120, 100, -100, null));
        Assert.Null(PlaybackTransport.RecordingPosition(5000, 120, 120, 100, 0, 5000));
    }

    [Fact]
    public void ReconnectedInputFollowsNameRatherThanReusingAnUnrelatedMic()
    {
        var profile = new UserSettings { LastInputDevice = 1 };
        Assert.Equal(-1, profile.ResolveInput([]));
        Assert.Equal(1, profile.ResolveInput(["Mic", "USB"]));
        profile.LastInputName = "USB";
        Assert.Equal(-1, profile.ResolveInput(["Mic", "Webcam"]));
        Assert.Equal(0, profile.ResolveInput(["USB", "Mic"]));
        Assert.Equal(1, profile.ResolveInput(["USB", "USB"]));
    }
}
