using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using GuitarToolkit.Core.Services;
using GuitarToolkit.Core.DSP;
using GuitarToolkit.UI;

namespace GuitarToolkit.Desktop;

public sealed class AudioBridge : IAudioPlayback, IDisposable
{
    private WaveInEvent? _waveIn;
    private IWavePlayer? _waveOut;
    private OutputStream? _stream;
    private string? _endpoint;
    private bool _outputFailure, _inputFailure;
    private long _lastInput;
    private uint _lastBytes;
    private long _playedBytes;
    private readonly Func<IWavePlayer> _createOutput;

    private static readonly WaveFormat Format = WaveFormat.CreateIeeeFloatWaveFormat(44100, 1);
    public TunerEngine Tuner { get; } = new();
    public MetronomeEngine Metronome { get; } = new();
    public int SampleRate => Format.SampleRate;
    public bool OutputAvailable => _waveOut?.PlaybackState == PlaybackState.Playing;
    public int OutputGeneration { get; private set; }

    public AudioBridge() : this(() => new WaveOutEvent { DesiredLatency = 100 }) { }

    internal AudioBridge(Func<IWavePlayer> createOutput)
    {
        _createOutput = createOutput;
        Metronome.Initialize(SampleRate);
    }

    public void PlaySamples(float[] samples) => PlaySequence(new SampleSequence(samples, SampleRate));
    public void PlaySequence(SampleSequence sequence) => PlayStream(sequence);
    public void PlayStream(IPlaybackStream sequence)
    {
        if (OutputAvailable && _stream != null) _stream.Current = sequence;
    }
    public void StopPlayback()
    {
        if (_stream != null) _stream.Current = null;
    }

    public long? DeviceFrame
    {
        get
        {
            if (!OutputAvailable || _waveOut is not IWavePosition clock) return null;
            try
            {
                // WinMM returns a 32-bit byte counter, including on x64.
                uint bytes = unchecked((uint)clock.GetPosition());
                _playedBytes += unchecked(bytes - _lastBytes);
                _lastBytes = bytes;
                return _playedBytes / Format.BlockAlign;
            }
            catch (NAudio.MmException) { return null; }
            catch (ObjectDisposedException) { return null; }
        }
    }

    public void RefreshOutput()
    {
        string? endpoint = null;
        if (WaveOut.DeviceCount > 0)
        {
            try
            {
                using var devices = new MMDeviceEnumerator();
                using var device = devices.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                endpoint = device.ID;
            }
            catch (COMException) { endpoint = _endpoint ?? "default"; }
        }
        ConnectOutput(endpoint);
    }

    internal void ConnectOutput(string? endpoint)
    {
        if (endpoint == _endpoint && OutputAvailable && _stream?.Alive == true) return;
        CloseOutput();
        if (endpoint == null) return;
        try
        {
            _waveOut = _createOutput();
            _stream = new OutputStream(Metronome);
            _waveOut.Init(_stream.ToWaveProvider());
            _waveOut.Play();
            _endpoint = endpoint;
            _outputFailure = false;
        }
        catch (Exception ex)
        {
            if (!_outputFailure) AppLogger.Warning("Audio output unavailable, will retry.", ex);
            _outputFailure = true;
            CloseOutput();
        }
    }

    private void CloseOutput()
    {
        if (_waveOut == null) return;
        var player = _waveOut;
        _waveOut = null;
        _endpoint = null;
        _stream = null;
        OutputGeneration++;
        _lastBytes = 0;
        _playedBytes = 0;
        try { player.Dispose(); }
        catch (Exception ex) { AppLogger.Warning("Audio output disconnected.", ex); }
    }

    private sealed class OutputStream(MetronomeEngine metronome) : ISampleProvider
    {
        private IPlaybackStream? current;
        private long submitted;
        private long lastRead = Environment.TickCount64;
        public bool Alive => Environment.TickCount64 - Volatile.Read(ref lastRead) < 4000;
        public IPlaybackStream? Current
        {
            get => Volatile.Read(ref current);
            set => Volatile.Write(ref current, value);
        }
        public WaveFormat WaveFormat => Format;

        public int Read(float[] buffer, int offset, int count)
        {
            Volatile.Write(ref lastRead, Environment.TickCount64);
            var span = buffer.AsSpan(offset, count);
            var sequence = Current;
            int n = sequence?.Render(span, WaveFormat.SampleRate, frame: submitted) ?? 0;
            span[n..].Clear();
            submitted += count;
            if (sequence is { Finished: true })
                Interlocked.CompareExchange(ref current, null, sequence);
            metronome.ProcessBlock(span);
            return count;
        }
    }

    public static string[] GetInputDevices()
    {
        int count = WaveIn.DeviceCount;
        var devices = new string[count];
        for (int i = 0; i < count; i++)
            devices[i] = WaveIn.GetCapabilities(i).ProductName;
        return devices;
    }

    public bool EnsureInput(int index)
    {
        if (index >= 0 && _waveIn?.DeviceNumber == index &&
            Environment.TickCount64 - Volatile.Read(ref _lastInput) < 4000) return true;
        StopInput();
        if (index < 0) return false;
        try
        {
            _waveIn = new WaveInEvent
            {
                DeviceNumber = index,
                WaveFormat = new WaveFormat(SampleRate, 1),
                BufferMilliseconds = 25
            };
            _lastInput = Environment.TickCount64;
            _waveIn.DataAvailable += OnDataAvailable;
            _waveIn.StartRecording();
            _inputFailure = false;
            return true;
        }
        catch (Exception ex)
        {
            if (!_inputFailure) AppLogger.Warning("Audio input unavailable, will retry.", ex);
            _inputFailure = true;
            StopInput();
            return false;
        }
    }

    private void StopInput()
    {
        if (_waveIn == null) return;
        var input = _waveIn;
        _waveIn = null;
        input.DataAvailable -= OnDataAvailable;
        try { input.Dispose(); }
        catch (Exception ex) { AppLogger.Warning("Audio input disconnected.", ex); }
        Tuner.Reset();
    }

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        if (sender != _waveIn || e.BytesRecorded == 0) return;
        Volatile.Write(ref _lastInput, Environment.TickCount64);
        var pcm = MemoryMarshal.Cast<byte, short>(e.Buffer.AsSpan(0, e.BytesRecorded));
        Tuner.ProcessSamples<short>(pcm, 1f / 32768);
    }

    public void Dispose()
    {
        StopInput();
        CloseOutput();
    }
}
