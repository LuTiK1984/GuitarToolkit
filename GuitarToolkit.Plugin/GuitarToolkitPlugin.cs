using System.Windows.Controls;
using AudioPlugSharp;
using AudioPlugSharpWPF;
using GuitarToolkit.Core.Services;
using GuitarToolkit.Core.DSP;
using GuitarToolkit.UI;

namespace GuitarToolkit.Plugin;

public class GuitarToolkitPlugin : AudioPluginWPF, IAudioPlayback
{
    private DoubleAudioIOPort _monoInput = null!;
    private DoubleAudioIOPort _stereoOutput = null!;

    public TunerEngine Tuner { get; private set; } = null!;
    public MetronomeEngine Metronome { get; private set; } = null!;

    private IPlaybackStream? _sequence;

    private volatile int _rate = 44100;
    public int SampleRate => _rate;

    private void ReadHostRate()
    {
        double rate = Host?.SampleRate ?? 0;
        if (rate is >= 8000 and <= 768000) _rate = (int)Math.Round(rate);
    }

    public void PlaySamples(float[] samples) => PlaySequence(new SampleSequence(samples));
    public void PlaySequence(SampleSequence sequence)
    {
        sequence.BindRate(SampleRate);
        Volatile.Write(ref _sequence, sequence);
    }
    public void PlayStream(IPlaybackStream stream) => Volatile.Write(ref _sequence, stream);
    public void StopPlayback() => Volatile.Write(ref _sequence, null);

    public GuitarToolkitPlugin()
    {
        Company = "SaLiePi";
        Website = "https://github.com/SaLiePi/Guitar-Toolkit";
        Contact = "";
        PluginName = "Guitar-Toolkit";
        PluginCategory = "Fx";
        PluginVersion = typeof(GuitarToolkitPlugin).Assembly.GetName().Version!.ToString(3);
        PluginID = 0x47546B7401000001;
        HasUserInterface = true;
        EditorWidth = 1050;
        EditorHeight = 720;
    }

    public override void Initialize()
    {
        base.Initialize();

        InputPorts = new AudioIOPort[]
        {
            _monoInput = new DoubleAudioIOPort("Mono Input", EAudioChannelConfiguration.Mono)
        };
        OutputPorts = new AudioIOPort[]
        {
            _stereoOutput = new DoubleAudioIOPort("Stereo Output", EAudioChannelConfiguration.Stereo)
        };

        try { ReadHostRate(); }
        catch (Exception ex) { AppLogger.Warning("Host sample rate unavailable at startup.", ex); }

        Tuner = new TunerEngine();
        Metronome = new MetronomeEngine();
        Metronome.Initialize(SampleRate);
        AppLogger.Info($"Plugin initialized. SampleRate={SampleRate}");
    }

    private int _processErrors;
    public bool IsPlugin => true;
    public int ProcessingErrors => Volatile.Read(ref _processErrors);
    public override void Process()
    {
        try
        {
            Span<double> input = _monoInput.GetAudioBuffer(0);
            Span<double> outL = _stereoOutput.GetAudioBuffer(0);
            Span<double> outR = _stereoOutput.GetAudioBuffer(1);
            int len = Math.Min(outL.Length, outR.Length);
            try { ReadHostRate(); }
            catch (Exception) { Interlocked.Increment(ref _processErrors); }
            int rate = SampleRate;
            Tuner.ProcessSamples<double>(input, sampleRate: rate);
            var sequence = Volatile.Read(ref _sequence);
            Span<float> scratch = stackalloc float[1024];
            for (int p = 0; p < len; p += 512)
            {
                int count = Math.Min(512, len - p);
                var metro = scratch[..count];
                metro.Clear();
                Metronome.ProcessBlock(metro, rate);
                int n = sequence?.Render(scratch.Slice(512, count), rate, 0) ?? 0;
                for (int j = 0; j < count; j++)
                {
                    double value = (p + j < input.Length ? input[p + j] : 0) + metro[j] + (j < n ? scratch[512 + j] : 0);
                    outL[p + j] = outR[p + j] = value;
                }
            }
            if (sequence is { Finished: true })
                Interlocked.CompareExchange(ref _sequence, null, sequence);
        }
        catch (Exception)
        {
            // Never raise exceptions or perform file I/O on the host's audio thread.
            Interlocked.Increment(ref _processErrors);
        }
    }


    public override UserControl GetEditorView()
    {
        try
        {
            AppLogger.Info("Creating plugin editor view.");
            return new ToolkitHostView(Tuner, Metronome, this, enableTabs: true);
        }
        catch (Exception ex)
        {
            AppLogger.Error("Failed to create plugin editor view.", ex);
            throw;
        }
    }
}
