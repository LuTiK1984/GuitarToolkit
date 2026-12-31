using GuitarToolkit.Core.Services;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Threading;
using GuitarToolkit.Core.DSP;
using GuitarToolkit.Core.Models;

namespace GuitarToolkit.UI;

public partial class HarmonyView
{
    private readonly DispatcherTimer _progress = new() { Interval = TimeSpan.FromMilliseconds(30) };
    private readonly PlaybackTransport _transport = new();
    private const double StepSeconds = .39;

    private void PlayClick(object sender, RoutedEventArgs e)
    {
        if (_progress.IsEnabled) { Stop(); return; }
        int rate = _audio.SampleRate;
        if (rate <= 0 || !_audio.OutputAvailable) return;
        var shape = _board.Triad is { } t ? GuitarFingering.For(t.Root, t.Type)[0] : Current;
        float[] samples;
        if (shape != null) samples = ChordPlayer.Synthesize(shape.Chord, rate);
        else if (_scales)
        {
            if (Walk) { _step = 0; Render(); }
            int stride = (int)Math.Round(rate * StepSeconds);
            samples = new float[stride * (_intervals.Length + 1)];
            int i = 0;
            foreach (int interval in _intervals.Append(12))
            {
                int midi = Walk ? _route[i].Midi : 60 + _root + interval;
                float frequency = 440f * MathF.Pow(2f, (midi - 69) / 12f);
                NoteSynth.GenerateNote(frequency, rate, .35f, .25f).CopyTo(samples, i++ * stride);
            }
        }
        else return;

        _audio.PlaySequence(_transport.Start(samples, rate, _audio.OutputGeneration));
        _progress.Start();
        UpdatePlay();
    }

    private void PlaybackTick(object? sender, EventArgs e)
    {
        var clip = _transport.Clip;
        if (clip == null || _transport.Position(_audio.OutputGeneration, _audio.DeviceFrame) is not int frame ||
            frame >= clip.Length) { Stop(false); return; }
        double seconds = (double)frame / clip.SampleRate;
        if (!Walk) return;
        int step = Math.Min((int)(seconds / StepSeconds), _route.Length - 1);
        if (_step == step) return;
        _step = step;
        BuildState();
        DrawSelection();
        BuildSummary(false);
    }

    private void Stop(bool interrupt = true)
    {
        if (!_progress.IsEnabled) return;
        _progress.Stop();
        _transport.Pause();
        if (interrupt) _audio.StopPlayback();
        UpdatePlay();
    }

    private void UpdatePlay()
    {
        bool active = _progress.IsEnabled;
        AutomationProperties.SetName(Play, active ? "Остановить" : "Воспроизвести");
        PlayIcon.Data = Geometry.Parse(active ? "M5 5h14v14H5Z" : "M6 3L21 12L6 21Z");
    }
}
