using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using GuitarToolkit.Core.DSP;
using GuitarToolkit.Core.Services;

namespace GuitarToolkit.UI;

public partial class MetronomeView : UserControl, IThemeAware
{
    private MetronomeEngine _engine = null!;
    private ToolkitHostView _host = null!;
    private readonly DispatcherTimer _display = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly Queue<long> _taps = new();
    private int _unit, _jump, _startTempo;
    private bool _motion, _refreshing;
    private (int Beat, int Bar, int Tempo, bool Running)? _shown;
    private static readonly Geometry StartIcon = Geometry.Parse("M6 4.8Q6 2.4 8.3 3.7L21 11q1.6 1 0 2L8.3 20.3Q6 21.6 6 19.2Z");
    private static readonly Geometry StopIcon = Geometry.Parse("M5 6Q5 5 6 5H18Q19 5 19 6V18Q19 19 18 19H6Q5 19 5 18Z");

    public MetronomeView()
    {
        InitializeComponent();
        _display.Tick += (_, _) => Refresh();
        IsVisibleChanged += (_, _) =>
        {
            if (_engine == null) return;
            if (!IsVisible) Menu.IsOpen = false;
            Refresh(true);
        };
        Menu.Closed += (_, _) => _submit = null;
    }

    internal void Initialize(MetronomeEngine engine, UserSettings settings, ToolkitHostView host)
    {
        _engine = engine;
        _host = host;
        _jump = Math.Clamp(settings.TempoStep, 1, 99);
        _unit = settings.BeatUnit is 2 or 4 or 8 or 16 ? settings.BeatUnit : 4;
        _motion = settings.MetronomeMotion;
        Sound.ItemsSource = new[]
        {
            new { Name = "Дерево", Shape = "M2 10l10-6 10 5-10 6zM2 10v5l10 5 10-6V9M12 15v5M5 14l4 2" },
            new { Name = "Щелчок", Shape = "M2 12h5l3-9 4 18 3-9h5" },
            new { Name = "Синус", Shape = "M2 12Q7-4 12 12T22 12" },
            new { Name = "Бочка", Shape = "M2 12a10 10 0 1 1 20 0 10 10 0 1 1-20 0M12 20v-6m0 0a2.1 2.1 0 1 1 .01 0M5 20l-2 2m16-2 2 2" },
            new { Name = "Хэт", Shape = "M2 9q10-6 20 0H2zm0 4h20q-10 5-20 0zM12 2v4m0 10v6" },
            new { Name = "Колокол", Shape = "M4 17h16l-2-4V9a6 6 0 0 0-12 0v4zM10 20q2 3 4 0M12 3V1" }
        };
        if (!engine.IsRunning)
        {
            engine.BPM = settings.BPM;
            engine.Sound = (ClickSound)settings.ClickSound;
            engine.Volume = settings.MetronomeVolume;
            engine.SetRhythm(settings.BeatsPerMeasure, settings.Subdivision, settings.BeatLevels, settings.Practice);
        }
        _startTempo = engine.BPM;
        Sound.SelectedIndex = (int)engine.Sound;
        host.MetroVolume.Value = engine.Volume;
        host.Mute.IsChecked = engine.Muted;
        host.MetroVolume.ValueChanged += (_, _) =>
        {
            engine.Volume = (float)host.MetroVolume.Value;
            host.Mute.IsChecked = false;
        };
        host.Mute.Checked += (_, _) => engine.Muted = true;
        host.Mute.Unchecked += (_, _) => engine.Muted = false;
        host.MetroFocus.Checked += (_, _) => SetFocus(true);
        host.MetroFocus.Unchecked += (_, _) => SetFocus(false);
        host.MetroOptions.Click += OpenOptions;
        Ruler.ValueChanged += (_, _) => { if (!_refreshing) SetTempo((int)Ruler.Value); };
        Rebuild();
    }

    public void SaveTo(UserSettings settings)
    {
        settings.BPM = _engine.IsRunning && _engine.Practice.Ramp ? _startTempo : _engine.BPM;
        settings.BeatsPerMeasure = _engine.BeatsPerMeasure;
        settings.MetronomeVolume = _engine.Volume;
        settings.BeatLevels = _engine.Levels;
        settings.BeatUnit = _unit;
        settings.Subdivision = _engine.Subdivision;
        settings.TempoStep = _jump;
        settings.MetronomeMotion = _motion;
        settings.ClickSound = (int)_engine.Sound;
        settings.Practice = _engine.Practice;
    }

    public void ApplyTheme()
    {
        var glow = new RadialGradientBrush(ThemeManager.GetColor("CentreBrush"), ThemeManager.GetColor("AppBackgroundBrush"))
        {
            Center = new Point(.5, .42), GradientOrigin = new Point(.5, .42), RadiusX = .66, RadiusY = .68
        };
        glow.Freeze();
        Surface.Background = glow;
        Ruler.InvalidateVisual();
        foreach (Button b in Beats.Children) ((BeatPulse)b.Content).InvalidateVisual();
    }

    private void SetFocus(bool active)
    {
        Tools.Visibility = Ruler.Visibility = active ? Visibility.Collapsed : Visibility.Visible;
        Grid.SetRow(TempoArea, active ? 0 : 1);
        Grid.SetRowSpan(TempoArea, active ? 2 : 1);
        ((StackPanel)TempoArea.Child).Width = active ? 560 : 720;
    }

    private string PartName(int parts) => parts switch
    {
        3 => "Триоли", 5 => "Квинтоли", 6 => "Секстоли", 7 => "Септоли",
        1 or 2 or 4 or 8 => (_unit * parts) switch
        {
            2 => "Половинные", 4 => "Четверти", 8 => "Восьмые", 16 => "Шестнадцатые",
            var n => $"{n}-е"
        },
        _ => $"×{parts}"
    };

    private void Rebuild()
    {
        int count = _engine.BeatsPerMeasure;
        MeterText.Text = $"{count}/{_unit}";
        Meter.ToolTip = $"Один удар BPM соответствует 1/{_unit}";
        DivisionText.Text = PartName(_engine.Subdivision);
        NoteIcon.Data = Geometry.Parse((_unit * _engine.Subdivision) switch
        {
            4 => "M15 16V3M15 16c0 3-6 6-8 3s5-7 8-4Z",
            8 => "M10 17V6l10-3v12M10 9l10-3M10 17c0 3-5 5-6 2s5-5 6-2M20 15c0 3-5 5-6 2s5-5 6-2",
            16 => "M10 17V6l10-3v12M10 9l10-3M10 12l10-3M10 17c0 3-5 5-6 2s5-5 6-2M20 15c0 3-5 5-6 2s5-5 6-2",
            _ => "M5 18V7h14v11M12 7v11M2 19h3m4 0h3m4 0h3"
        });
        Beats.Children.Clear();
        Beats.Rows = count > 16 ? 2 : 1;
        Beats.Columns = (count + Beats.Rows - 1) / Beats.Rows;
        Baseline.Visibility = Beats.Rows == 1 ? Visibility.Visible : Visibility.Hidden;
        for (int i = 0; i < count; i++)
        {
            var pulse = new BeatPulse { Number = i + 1, Compact = Beats.Rows > 1, Animate = _motion };
            var button = new Button { Style = (Style)FindResource("Bare"), Content = pulse };
            button.Click += (_, _) =>
            {
                _engine.CycleBeat(pulse.Number - 1);
                LabelPulse(button, pulse);
            };
            LabelPulse(button, pulse);
            Beats.Children.Add(button);
        }
        Refresh(true);
    }

    private void LabelPulse(Button button, BeatPulse pulse)
    {
        pulse.Level = _engine.Levels[pulse.Number - 1];
        string label = pulse.Level switch { '2' => "акцент", '1' => "обычная", _ => "пауза" };
        string name = $"Доля {pulse.Number} · {label}. Нажмите для смены акцента";
        AutomationProperties.SetName(button, name);
        button.ToolTip = name;
        pulse.InvalidateVisual();
    }

    private void Refresh(bool force = false)
    {
        bool running = _engine.IsRunning;
        int beat = _engine.CurrentBeat, bar = _engine.CurrentBar, tempo = _engine.CurrentTempo;
        if (!force && _shown == (beat, bar, tempo, running)) return;
        _shown = (beat, bar, tempo, running);
        _display.IsEnabled = IsVisible && running;
        _refreshing = true;
        Ruler.Value = tempo;
        _refreshing = false;
        BpmText.Text = tempo.ToString();
        MinusStep.Content = $"−{_jump}";
        PlusStep.Content = $"+{_jump}";
        MinusStep.ToolTip = PlusStep.ToolTip = "Чтобы изменить шаг, нажмите на число BPM";
        Minus.IsEnabled = MinusStep.IsEnabled = tempo > 30;
        Plus.IsEnabled = PlusStep.IsEnabled = tempo < 300;
        PlayIcon.Data = running ? StopIcon : StartIcon;
        AutomationProperties.SetName(Play, running ? "Стоп" : "Старт");
        foreach (Button b in Beats.Children)
        {
            var pulse = (BeatPulse)b.Content;
            bool active = pulse.Number == beat + 1;
            if (pulse.Active == active) continue;
            pulse.Active = active;
            pulse.InvalidateVisual();
        }
        var plan = _engine.Practice;
        var parts = new List<string>();
        if (running) parts.Add(bar < 0 ? "Отсчёт" : plan.IsSilent(bar) ? "Такт тишины" : $"Такт {bar + 1}");
        else if (plan.CountIn > 0) parts.Add($"Отсчёт · {plan.CountIn}");
        if (plan.Ramp) parts.Add(tempo >= plan.Goal ? "Цель достигнута" : $"+{plan.Increment} → {plan.Goal} BPM");
        if (!running && plan.Silence > 0) parts.Add($"Пауза 1 из {plan.Silence}");
        Status.Text = string.Join("   ·   ", parts);
        if (plan.Ramp || plan.CountIn > 0 || plan.Silence > 0) Training.SetResourceReference(BackgroundProperty, "KeyBrush");
        else Training.ClearValue(BackgroundProperty);
    }

    public void ToggleStartStop()
    {
        if (_engine.IsRunning)
        {
            _engine.Stop();
            if (_engine.Practice.Ramp) _engine.BPM = _startTempo;
        }
        else
        {
            _startTempo = _engine.BPM;
            _engine.Start();
        }
        Refresh(true);
    }

    private void PlayClick(object sender, RoutedEventArgs e) => ToggleStartStop();

    private void SoundChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Sound.SelectedIndex < 0 || (int)_engine.Sound == Sound.SelectedIndex) return;
        _engine.Sound = (ClickSound)Sound.SelectedIndex;
        if (!_engine.IsRunning) _engine.Preview();
    }

    private void SetTempo(int value)
    {
        _engine.BPM = value;
        Refresh(true);
    }

    private void Adjust(object sender, RoutedEventArgs e)
    {
        int amount = sender == MinusStep || sender == PlusStep ? _jump : 1;
        SetTempo(_engine.CurrentTempo + (sender == Minus || sender == MinusStep ? -amount : amount));
    }

    private void TapTempo(object? sender, RoutedEventArgs? e)
    {
        long now = Stopwatch.GetTimestamp();
        if (_taps.Count > 0 && Stopwatch.GetElapsedTime(_taps.Last(), now).TotalSeconds > 2.4) _taps.Clear();
        _taps.Enqueue(now);
        if (_taps.Count > 8) _taps.Dequeue();
        if (_taps.Count > 1)
            SetTempo((int)Math.Round(60 * (_taps.Count - 1) / Stopwatch.GetElapsedTime(_taps.Peek(), now).TotalSeconds));
        if (_motion && SystemParameters.ClientAreaAnimation)
            Tap.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(.45, 1, TimeSpan.FromMilliseconds(140)));
    }

    internal bool HandleShortcut(KeyEventArgs e)
    {
        if (Menu.IsOpen || Sound.IsDropDownOpen || (Keyboard.Modifiers & ~ModifierKeys.Shift) != 0) return false;
        if (!e.IsRepeat || e.Key != Key.Space)
        {
            switch (e.Key)
            {
                case Key.Space: ToggleStartStop(); break;
                case Key.T: if (!e.IsRepeat) TapTempo(null, null); break;
                case Key.M: if (!e.IsRepeat) _host.Mute.IsChecked = !_host.Mute.IsChecked; break;
                case Key.F: if (!e.IsRepeat) _host.MetroFocus.IsChecked = !_host.MetroFocus.IsChecked; break;
                case Key.Escape:
                    if (Ruler.IsMouseCaptured) Ruler.CancelDrag();
                    else if (_host.MetroFocus.IsChecked == true) _host.MetroFocus.IsChecked = false;
                    else if (_engine.IsRunning) ToggleStartStop();
                    break;
                case Key.Add: case Key.OemPlus: case Key.Subtract: case Key.OemMinus:
                    int sign = e.Key is Key.Add or Key.OemPlus ? 1 : -1;
                    SetTempo(_engine.CurrentTempo + sign * (Keyboard.Modifiers == ModifierKeys.Shift ? _jump : 1));
                    break;
                default: return false;
            }
        }
        return e.Handled = true;
    }
}
