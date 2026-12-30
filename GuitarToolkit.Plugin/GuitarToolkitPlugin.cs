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

    private SampleSequence? _sequence;

    public int SampleRate
    {
        get
        {
            try { return (int)Host.SampleRate; }
            catch (Exception ex)
            {
                AppLogger.Warning("Plugin host sample rate is unavailable; falling back to 44100 Hz.", ex);
                return 44100;
            }
        }
    }

    public void PlaySamples(float[] samples) => PlaySequence(new SampleSequence(samples));
    public void PlaySequence(SampleSequence sequence) => Volatile.Write(ref _sequence, sequence);
    public void StopPlayback() => Volatile.Write(ref _sequence, null);

    public GuitarToolkitPlugin()
    {
        Company = "Samizdat";
        Website = "";
        Contact = "";
        PluginName = "GuitarToolkit";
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

        int sr = 44100;
        try { sr = (int)Host.SampleRate; }
        catch (Exception ex)
        {
            AppLogger.Warning("Plugin initialize could not read host sample rate; using fallback.", ex);
        }
        if (sr <= 0) sr = 44100;

        Tuner = new TunerEngine();
        Metronome = new MetronomeEngine();
        Metronome.Initialize(sr);
        AppLogger.Info($"Plugin initialized. SampleRate={sr}");
    }

    private int _processErrors;
    public override void Process()
    {
        try
        {
            Span<double> input = _monoInput.GetAudioBuffer(0);
            Span<double> outL = _stereoOutput.GetAudioBuffer(0);
            Span<double> outR = _stereoOutput.GetAudioBuffer(1);
            int len = Math.Min(input.Length, Math.Min(outL.Length, outR.Length));
            input[..len].CopyTo(outL);
            input[..len].CopyTo(outR);
            Tuner.ProcessSamples<double>(input);
            var sequence = Volatile.Read(ref _sequence);
            Span<float> scratch = stackalloc float[1024];
            for (int p = 0; p < len; p += 512)
            {
                int count = Math.Min(512, len - p);
                var metro = scratch[..count];
                metro.Clear();
                Metronome.ProcessBlock(metro);
                int n = sequence?.Read(scratch.Slice(512, count)) ?? 0;
                for (int j = 0; j < count; j++)
                {
                    double value = input[p + j] + metro[j] + (j < n ? scratch[512 + j] : 0);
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
            int failures = Interlocked.Exchange(ref _processErrors, 0);
            if (failures > 0) AppLogger.Warning($"Audio blocks with processing errors: {failures}");
            return new ToolkitHostView(Tuner, Metronome, this, enableTabs: true);
        }
        catch (Exception ex)
        {
            AppLogger.Error("Failed to create plugin editor view.", ex);
            throw;
        }
    }
}
