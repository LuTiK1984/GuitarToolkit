using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using AlphaTab.Model;
using AlphaTab.Synth;
using GuitarToolkit.Core.Models;
using GuitarToolkit.Core.Services;

namespace GuitarToolkit.UI;

public partial class TabPlayerView
{
    private sealed class Channel { public bool Solo, Mute; public int Volume = 100; }
    private Channel[] _mix = [];
    private readonly MediaPlayer _media = new();
    private string? _backing;
    private bool _recording, _mediaReady, _mediaPlaying;
    private double _previousTick;
    private double _tempo;
    private readonly DispatcherTimer _countTimer = new();
    private int _beats;
    private bool Running => AlphaTab.Api?.PlayerState == PlayerState.Playing;
    private bool Counting => _countTimer.IsEnabled;
    private bool Recording => _recording && _mediaReady;
    private double StartOf(int i) => AlphaTab.Api!.TickCache?.GetMasterBarStart(_score!.MasterBars[i]) ?? _score!.MasterBars[i].Start;
    private double EndOf(int i)
    {
        double start = StartOf(i);
        var end = _sequence.FirstOrDefault(b => b.Start >= start && (int)b.MasterBar.Index == i)?.End;
        return end ?? start + _score!.MasterBars[i].CalculateDuration(true);
    }

    private int MeasureAt(double tick)
    {
        if (_sequence.Length == 0) return 0;
        return (int)_sequence[TabPractice.Locate(_starts, tick)].MasterBar.Index;
    }

    private void Ready()
    {
        var api = AlphaTab.Api;
        if (!IsVisible || _score == null || api?.TickCache == null || !api.IsReadyForPlayback) return;
        var sequence = api.TickCache.MasterBars.ToArray();
        if (sequence.Length == 0 || sequence[0].MasterBar != _score.MasterBars[0]) return;
        _sequence = sequence;
        _starts = sequence.Select(b => b.Start).ToArray();
        _moving = true;
        Seek.Maximum = Math.Max(1, api.EndTick);
        _moving = false;
        ApplyMix();
        ApplyRange();
        if (_pending is double tick)
        {
            _pending = null;
            tick = Math.Clamp(tick, 0, Math.Max(0, api.EndTick - 1));
            Go(tick, MeasureAt(tick));
        }
        HighlightLoop();
        BuildSections();
        UpdateTransport();
    }

    private void ApplyMix()
    {
        var api = AlphaTab.Api;
        if (_score == null || api == null) return;
        api.PlaybackSpeed = _speed / 100d;
        api.MetronomeVolume = Settings.TabMetronome ? .7 : 0;
        SetMasterVolumeSmoothly(_volume / 100d);
        _media.Volume = _volume / 100d;
        _media.SpeedRatio = _speed / 100d;
        for (int i = 0; i < _mix.Length; i++)
        {
            var c = _mix[i];
            var tracks = new[] { _score.Tracks[i] };
            bool turn = _training.MyTurn && i == _index;
            api.ChangeTrackSolo(tracks, c.Solo && !turn && !Recording);
            api.ChangeTrackMute(tracks, c.Mute || turn || Recording);
            api.ChangeTrackVolume(tracks, c.Volume / 100d);
            api.ChangeTrackTranspositionPitch(tracks, tracks[0].Staves[0].IsPercussion ? 0 : _shift);
        }
    }

    private void Position(PositionChangedEventArgs e)
    {
        if (_score == null || _sequence.Length == 0 || !IsVisible || e.CurrentTick < 0) return;
        var tick = e.CurrentTick;
        // alphaTab also reports the internal loop rewind as a seek. User seeks reset
        // _previousTick in Go, so only a real wrap counts towards the exercise.
        if (_loop is { } l && Running && tick < _previousTick && _previousTick - tick > (EndOf(l.B) - StartOf(l.A)) * .45)
            Repeat();
        _previousTick = tick;
        int i = MeasureAt(tick);
        _moving = true;
        Seek.Value = tick;
        _moving = false;
        if (i != _bar)
        {
            _bar = i;
            UpdateTransport();
            UpdateSection();
        }
        _clock.Text = Clock(e.CurrentTime) + "  /  " + Clock(e.EndTime);
        if (e.OriginalTempo > 0) _tempo = e.OriginalTempo;
        if (e.ModifiedTempo > 0) _bpm.Text = Math.Round(e.ModifiedTempo) + " BPM";
        if (Running && Recording) SyncRecording(e.CurrentTime * _speed / 100d);
    }

    private static string Clock(double ms) => $"{(int)(ms / 60000)}:{(int)(ms / 1000) % 60:00}";

    private void Repeat()
    {
        _speed = _training.Complete(_speed);
        RememberTempo();
        ApplyMix();
        if (Settings.TabCountEach && Settings.TabCountIn > 0 && _loop is { } l)
        {
            Pause();
            Go(StartOf(l.A), l.A);
            Begin();
        }
        UpdateTransport();
    }

    private void Jump(int i)
    {
        if (_score == null) return;
        i = Math.Clamp(i, 0, Count - 1);
        if (_loop is { } l && (i < l.A || i > l.B)) ClearLoop();
        Go(StartOf(i), i);
    }

    private void Go(double tick, int index)
    {
        if (_score == null || index < 0 || index >= Count || AlphaTab.Api == null) return;
        _previousTick = tick;
        _tempo = _score.MasterBars.Take(index + 1).LastOrDefault(x => x.TempoAutomations.Count > 0)?.TempoAutomations.Last().Value ?? _score.Tempo;
        _bar = index;
        AlphaTab.Api!.TickPosition = tick;
        if (Settings.TabAutoScroll) AlphaTab.Api!.ScrollToCursor();
        var beat = Current.Staves.FirstOrDefault()?.Bars.ElementAtOrDefault(index)?.Voices.FirstOrDefault()?.Beats
            .LastOrDefault(b => b.PlaybackStart <= tick - StartOf(index));
        Neck.SetBeat(beat, _shift, Settings.TabFrets);
        UpdateSection();
        UpdateTransport();
    }

    private void ApplyRange()
    {
        var api = AlphaTab.Api;
        if (api == null || _score == null) return;
        api.IsLooping = _loop != null;
        api.PlaybackRange = _loop is { } l ? new PlaybackRange { StartTick = StartOf(l.A), EndTick = EndOf(l.B) } : null;
    }

    private void SetLoop(int a, int b)
    {
        if (_score == null || a < 0 || a > b || b >= Count) return;
        _loop = (a, b);
        ApplyRange();
        HighlightLoop();
        Go(StartOf(a), a);
    }

    private void ClearLoop()
    {
        _loop = null;
        _training.Stop();
        ApplyRange();
        HighlightLoop();
        ApplyMix();
        UpdateTransport();
    }

    private void HighlightLoop()
    {
        Selection.Children.Clear();
        if (_loop is { } l) Highlight(l.A, l.B);
    }

    private void Highlight(int a, int b)
    {
        Selection.Children.Clear();
        if (AlphaTab.Api?.Renderer?.BoundsLookup is not { } lookup) return;
        for (int i = a; i <= b; i++)
        {
            var bounds = lookup.FindMasterBarByIndex(i)?.RealBounds;
            if (bounds == null || bounds.W <= 0 || bounds.H <= 0) continue;
            var border = new Border
            {
                Background = new SolidColorBrush(ThemeManager.GetColor(Accent)) { Opacity = .12 },
                BorderBrush = ThemeManager.GetBrush(Accent),
                BorderThickness = new Thickness(i == a ? 2 : 0, 0, i == b ? 2 : 0, 0),
                Width = bounds.W,
                Height = bounds.H
            };
            Canvas.SetLeft(border, bounds.X);
            Canvas.SetTop(border, bounds.Y);
            Selection.Children.Add(border);
            if (i == a) Pin("A", bounds.X, bounds.Y);
            if (i == b) Pin("B", bounds.X + bounds.W - 20, bounds.Y);
        }
    }

    private void Pin(string text, double x, double y)
    {
        var chip = new Border
        {
            Width = 20,
            Height = 19,
            CornerRadius = new CornerRadius(4),
            Background = ThemeManager.GetBrush(Accent),
            Child = Txt(text, 12, "DarkBrush"),
            Padding = new Thickness(5, 0, 0, 0)
        };
        Canvas.SetLeft(chip, x);
        Canvas.SetTop(chip, Math.Max(0, y - 18));
        Selection.Children.Add(chip);
    }

    private void Toggle()
    {
        if (Running || Counting) Pause();
        else Begin();
    }

    private void Begin()
    {
        if (_score == null || AlphaTab.Api?.IsReadyForPlayback != true) { Notice("Партия ещё загружается"); return; }
        var m = _score.MasterBars[_bar];
        _beats = (int)m.TimeSignatureNumerator * Math.Clamp(Settings.TabCountIn, 0, 2);
        if (_beats == 0) { StartNow(); return; }
        var tempo = _score.MasterBars.Take(_bar + 1).LastOrDefault(b => b.TempoAutomations.Count > 0)?.TempoAutomations.Last().Value ?? _score.Tempo;
        _countTimer.Interval = TimeSpan.FromSeconds(Math.Clamp(60 * 4 / m.TimeSignatureDenominator / Math.Max(1, tempo) * 100 / _speed, .04, 10));
        _countTimer.Tick -= CountBeat;
        _countTimer.Tick += CountBeat;
        _countTimer.Start();
        CountBeat(null, EventArgs.Empty);
    }

    private void CountBeat(object? sender, EventArgs e)
    {
        if (_beats == 0) { _countTimer.Stop(); StartNow(); return; }
        if (Audio.SampleRate > 0)
        {
            var click = new float[Math.Max(1, Audio.SampleRate / 30)];
            for (int i = 0; i < click.Length; i++) click[i] = (float)(.004 * _volume * Math.Sin(2 * Math.PI * 960 * i / Audio.SampleRate) * Math.Exp(-6d * i / click.Length));
            Audio.PlaySamples(click);
        }
        UpdateTransport();
        _beats--;
    }

    private void StartNow()
    {
        if (!AlphaTab.Api!.Play()) Notice("Не удалось запустить проигрыватель");
        UpdateTransport();
    }

    private void Pause()
    {
        _countTimer.Stop();
        if (Running) AlphaTab.Api!.Pause();
        _media.Pause();
        _mediaPlaying = false;
        UpdateTransport();
    }

    private void ResetPlayback()
    {
        Pause();
        _training.Stop();
        ApplyMix();
        Jump(_loop?.A ?? 0);
    }

    private void OpenBacking()
    {
        var dialog = new OpenFileDialog { Filter = "Аудиозапись|*.mp3;*.wav" };
        if (dialog.ShowDialog() != true) return;
        Pause();
        CloseBacking();
        _backing = dialog.FileName;
        _media.MediaOpened += MediaReady;
        _media.MediaFailed += MediaFailed;
        _media.Open(new Uri(_backing));
    }

    private void MediaReady(object? sender, EventArgs e)
    {
        _mediaReady = _recording = true;
        ApplyMix();
        Notice("Минусовка подключена");
    }

    private void MediaFailed(object? sender, ExceptionEventArgs e)
    {
        CloseBacking();
        Notice("Не удалось прочитать запись");
    }

    private void CloseBacking()
    {
        _media.MediaOpened -= MediaReady;
        _media.MediaFailed -= MediaFailed;
        _media.Close();
        _backing = null;
        _mediaReady = _recording = _mediaPlaying = false;
        ApplyMix();
    }

    private void SyncRecording(double ms)
    {
        var target = ms + Settings.TabSyncOffsetMilliseconds;
        if (target < 0 || (_media.NaturalDuration.HasTimeSpan && target >= _media.NaturalDuration.TimeSpan.TotalMilliseconds))
        {
            if (_mediaPlaying) _media.Pause();
            _mediaPlaying = false;
            return;
        }
        if (!_mediaPlaying || Math.Abs(_media.Position.TotalMilliseconds - target) > 180)
            _media.Position = TimeSpan.FromMilliseconds(target);
        if (!_mediaPlaying) { _media.Play(); _mediaPlaying = true; }
    }

    protected override bool Shortcut(Key key)
    {
        if (Count == 0) return false;
        switch (key)
        {
            case Key.Space: Toggle(); break;
            case Key.Left: Jump(_bar - 1); break;
            case Key.Right: Jump(_bar + 1); break;
            case Key.L: ToggleLoop(); break;
            case Key.N: Settings.TabMetronome = !Settings.TabMetronome; ApplyMix(); UpdateTransport(); break;
            case Key.C: Settings.TabCountIn = (Settings.TabCountIn + 1) % 3; Notice($"Отсчёт · {Settings.TabCountIn}"); UpdateTransport(); break;
            case Key.R: ContextMenuFor(_bar); break;
            case Key.Escape:
                if (_down != null) { _down = null; AlphaTab.ReleaseMouseCapture(); HighlightLoop(); }
                else ResetPlayback();
                break;
            default: return false;
        }
        return true;
    }
}
