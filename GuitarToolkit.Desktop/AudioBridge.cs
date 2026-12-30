using System.Runtime.InteropServices;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using GuitarToolkit.Core.Services;
using GuitarToolkit.Core.DSP;
using GuitarToolkit.UI;

namespace GuitarToolkit.Desktop;

public class AudioBridge : IAudioPlayback, IDisposable
{
    private WaveInEvent? _waveIn;
    private WaveOutEvent? _waveOut;
    private MixingSampleProvider? _mixer;

    private readonly SequenceProvider _sequence = new();

    private static readonly WaveFormat Format = WaveFormat.CreateIeeeFloatWaveFormat(44100, 1);

    public TunerEngine Tuner { get; }
    public MetronomeEngine Metronome { get; }

    public int SampleRate => 44100;

    public void PlaySamples(float[] samples) => PlaySequence(new SampleSequence(samples));
    public void PlaySequence(SampleSequence sequence) => _sequence.Current = sequence;
    public void StopPlayback() => _sequence.Current = null;

    public long? DeviceFrame
    {
        get
        {
            try
            {
                if (_waveOut?.PlaybackState != PlaybackState.Playing) return null;
                return _waveOut.GetPosition() / Format.BlockAlign;
            }
            catch (NAudio.MmException) { return null; }
            catch (ObjectDisposedException) { return null; }
        }
    }

    public static List<string> GetInputDevices()
    {
        var devices = new List<string>();
        for (int i = 0; i < WaveIn.DeviceCount; i++)
        {
            var caps = WaveIn.GetCapabilities(i);
            devices.Add(caps.ProductName);
        }
        return devices;
    }

    // Stay in the mixer during silence so the first sample of every new
    // sequence has an absolute position in the waveOut stream.
    private sealed class SequenceProvider : ISampleProvider
    {
        private SampleSequence? current;
        public SampleSequence? Current
        {
            get => Volatile.Read(ref current);
            set => Volatile.Write(ref current, value);
        }
        private long submitted;
        public WaveFormat WaveFormat => Format;

        public int Read(float[] buffer, int offset, int count)
        {
            var span = buffer.AsSpan(offset, count);
            var sequence = Current;
            int n = sequence?.Read(span, submitted) ?? 0;
            span[n..].Clear();
            submitted += count;
            if (sequence is { Finished: true })
                Interlocked.CompareExchange(ref current, null, sequence);
            return count;
        }
    }

    private class MetronomeProvider : ISampleProvider
    {
        private readonly MetronomeEngine _engine;
        public WaveFormat WaveFormat { get; }

        public MetronomeProvider(MetronomeEngine engine, int sampleRate)
        {
            _engine = engine;
            WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, 1);
        }

        public int Read(float[] buffer, int offset, int count)
        {
            Array.Clear(buffer, offset, count);
            _engine.ProcessBlock(buffer.AsSpan(offset, count));
            return count;
        }
    }

    public AudioBridge()
    {
        Tuner = new TunerEngine();
        Metronome = new MetronomeEngine();
        Metronome.Initialize(SampleRate);

        _mixer = new MixingSampleProvider(Format) { ReadFully = true };
        _waveOut = new WaveOutEvent { DesiredLatency = 100 };
        _mixer.AddMixerInput(_sequence);
        _waveOut.Init(_mixer.ToWaveProvider());
        _waveOut.Play();

        _mixer.AddMixerInput(new MetronomeProvider(Metronome, SampleRate));
    }

    public bool StartInput(int deviceIndex)
    {
        StopInput();
        Tuner.Reset();

        try
        {
            _waveIn = new WaveInEvent
            {
                DeviceNumber = deviceIndex,
                WaveFormat = new WaveFormat(SampleRate, 1),
                BufferMilliseconds = 25
            };
            _waveIn.DataAvailable += OnDataAvailable;
            _waveIn.StartRecording();
            return true;
        }
        catch (Exception ex)
        {
            AppLogger.Error("Audio input startup failed.", ex);
            StopInput();
            return false;
        }
    }

    public void StopInput()
    {
        if (_waveIn == null) return;
        _waveIn.DataAvailable -= OnDataAvailable;
        _waveIn.StopRecording();
        _waveIn.Dispose();
        _waveIn = null;
    }

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        if (sender != _waveIn) return;
        var pcm = MemoryMarshal.Cast<byte, short>(e.Buffer.AsSpan(0, e.BytesRecorded));
        Tuner.ProcessSamples<short>(pcm, 1f / 32768);
    }

    public void Dispose()
    {
        StopInput();
        _waveOut?.Stop();
        _waveOut?.Dispose();
    }
}
