using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using GuitarToolkit.Core.Models;
using GuitarToolkit.Core.Services;

namespace GuitarToolkit.UI;

public partial class TunerView : UserControl, IThemeAware
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(40) };
    private TunerEngine? _tuner;
    private IAudioPlayback? _host;
    private string[] _strings = [];
    private float _reference = 440;
    private float _frequency;
    private int _idleTicks;
    private bool _updatingDevices;
    private bool _inputActive;

    public TunerView()
    {
        InitializeComponent();
        _timer.Tick += ReadInput;
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible) _timer.Start();
            else _timer.Stop();
            ClearReading();
        };
    }

    public event EventHandler<int>? InputDeviceSelected;
    public int SelectedInputDeviceIndex => InputDeviceBox.SelectedIndex;

    public void Initialize(TunerEngine tuner, IAudioPlayback host, UserSettings settings)
    {
        _tuner = tuner;
        _host = host;
        foreach (string key in Tunings.All.Keys) TuningBox.Items.Add(key);
        TuningBox.Items.Add("Хроматический");
        SetReference(settings.ReferenceA);
        TuningBox.SelectedIndex = Math.Clamp(settings.TuningIndex, 0, TuningBox.Items.Count - 1);
        GainSlider.Value = settings.TunerGainDb;
        ApplyGain();
        SetInputDevices(["Вход управляется хостом"], 0);
        InputDeviceBox.IsEnabled = false;
        SetInputStatus("DAW", true);
    }

    public void SaveTo(UserSettings settings)
    {
        settings.TunerGainDb = (float)GainSlider.Value;
        settings.ReferenceA = _reference;
        settings.TuningIndex = TuningBox.SelectedIndex;
    }

    public void ApplyTheme()
    {
        SetInputStatus(InputStatusLabel.Text, _inputActive);
        BuildStrings();
    }

    public void SetInputDevices(IReadOnlyList<string> devices, int selectedIndex)
    {
        _updatingDevices = true;
        InputDeviceBox.ItemsSource = devices;
        InputDeviceBox.IsEnabled = devices.Count > 0;
        InputDeviceBox.SelectedIndex = devices.Count == 0 ? -1 : Math.Clamp(selectedIndex, 0, devices.Count - 1);
        _updatingDevices = false;
    }

    public void SetInputStatus(string text, bool isActive)
    {
        _inputActive = isActive;
        InputStatusLabel.Text = text;
        InputStatusLabel.Foreground = Brush(isActive ? "GoodBrush" : "MutedTextBrush");
    }

    private void InputDeviceBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updatingDevices || SelectedInputDeviceIndex < 0) return;
        ClearReading();
        InputDeviceSelected?.Invoke(this, SelectedInputDeviceIndex);
    }

    private void ReadInput(object? sender, EventArgs e)
    {
        if (_tuner == null || _host == null) return;
        if (!_tuner.TryRead(_host.SampleRate, out float frequency, out float volume))
        {
            if (++_idleTicks == 5) ClearReading();
            return;
        }

        _idleTicks = 0;
        double level = Math.Clamp(volume * 1.9, 0, 1);
        VolumeBar.Width = ((FrameworkElement)VolumeBar.Parent).ActualWidth * level;
        VolumeBar.Fill = Brush(level < 0.6 ? "GoodBrush" : level < 0.85 ? "WarnBrush" : "DangerBrush");
        if (frequency == 0 && _frequency == 0) return;
        _frequency = frequency;
        ShowPitch();
    }

    private void ClearReading()
    {
        _frequency = 0;
        VolumeBar.Width = 0;
        ShowPitch();
    }

    private void ShowPitch()
    {
        bool signal = _frequency > 0;
        var (note, cents) = NoteUtils.FrequencyToNote(_frequency, _reference, includeOctave: true);
        NoteLabel.Text = note;
        FreqLabel.Text = signal ? $"{_frequency:F2} Гц" : "— Гц";

        int index = -1;
        string target = note;
        if (signal && _strings.Length > 0)
        {
            (index, cents) = Tunings.ClosestString(_frequency, _strings, _reference);
            target = index >= 0 ? _strings[index] : "—";
        }
        for (int i = 0; i < StringsPanel.Items.Count; i++)
        {
            var card = (Border)StringsPanel.Items[i];
            card.BorderBrush = i == index ? Brush("AccentBrush") : Brushes.Transparent;
        }

        bool hasTarget = signal && (_strings.Length == 0 || index >= 0);
        TargetLabel.Text = hasTarget ? $"{target} · {NoteUtils.NoteToFrequency(target, _reference):F2} Гц" : "—";
        NeedleArrow.Visibility = hasTarget ? Visibility.Visible : Visibility.Hidden;
        NeedleTranslate.X = 170 + Math.Clamp(cents / 50, -1, 1) * 158;
        CentsLabel.Text = hasTarget ? $"{cents:+0.0;-0.0;0.0} цента" : "—";

        bool tuned = hasTarget && Math.Abs(cents) < 5;
        NeedleArrow.Fill = Brush(tuned ? "GoodBrush" : Math.Abs(cents) < 15 ? "WarnBrush" : "DangerBrush");
        InTuneLabel.Foreground = Brush(!hasTarget ? "MutedTextBrush" : tuned ? "GoodBrush" : "TextBrush");
        InTuneLabel.Text = !signal ? "Ожидание сигнала" :
            !hasTarget ? "Вне диапазона струн" :
            tuned ? "✓ В строе" : cents > 0 ? "▼ Понизьте" : "▲ Повысьте";
    }

    private void BuildStrings()
    {
        if (TuningBox.SelectedItem is not string key) return;
        _strings = Tunings.All.GetValueOrDefault(key) ?? [];
        StringsPanel.Items.Clear();
        for (int i = 0; i < _strings.Length; i++)
        {
            string note = _strings[i];
            StringsPanel.Items.Add(new Border
            {
                BorderThickness = new Thickness(2),
                Background = Brush("ControlBrush"),
                CornerRadius = new CornerRadius(5),
                Margin = new Thickness(3, 0, 3, 0),
                Padding = new Thickness(0, 8, 0, 8),
                ToolTip = $"{note} · {NoteUtils.NoteToFrequency(note, _reference):F2} Гц",
                Child = new TextBlock
                {
                    Text = $"{_strings.Length - i}\n{note}",
                    TextAlignment = TextAlignment.Center,
                    FontWeight = FontWeights.Bold,
                    Foreground = Brush("TextBrush"),
                    FontSize = 16
                }
            });
        }
        HintLabel.Text = _strings.Length == 0
            ? "Сыграйте одну ноту. Стрелка покажет отклонение от ближайшего полутона."
            : "Сыграйте одну открытую струну и заглушите остальные.";
        ShowPitch();
    }

    private Brush Brush(string key) => (Brush)FindResource(key);

    private void TuningBox_SelectionChanged(object sender, SelectionChangedEventArgs e) => BuildStrings();
    private void RefUp_Click(object sender, RoutedEventArgs e) => SetReference(_reference + 1);
    private void RefDown_Click(object sender, RoutedEventArgs e) => SetReference(_reference - 1);

    private void SetReference(float value)
    {
        _reference = Math.Clamp(value, 420, 460);
        RefLabel.Text = _reference.ToString("F0");
        BuildStrings();
    }

    private void GainSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e) => ApplyGain();

    private void ApplyGain()
    {
        if (_tuner == null) return;
        _tuner.Gain = MathF.Pow(10, (float)GainSlider.Value / 20);
        GainLabel.Text = $"+{GainSlider.Value:F0} dB";
    }
}
