using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using GuitarToolkit.Core.DSP;
using GuitarToolkit.Core.Models;
using GuitarToolkit.Core.Services;

namespace GuitarToolkit.UI;

public partial class TunerView : UserControl, IThemeAware
{
    private readonly Geometry Up = Geometry.Parse("M12 20V4m-7 7 7-7 7 7");
    private readonly Geometry Down = Geometry.Parse("M12 4V20m-7-7 7 7 7-7");
    private readonly Geometry Check = Geometry.Parse("M4 12l5 5L20 6");
    private static readonly string[] ChromaticNotes = ["C","C#","D","D#","E","F","F#","G","G#","A","A#","B"];
    private static readonly double[] Gauges = [7, 5.9, 4.7, 3.3, 2.7, 2.1];
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(40) };
    private TunerEngine? _tuner;
    private IAudioPlayback? _host;
    private TunerToolbar _tools = null!;
    private string[] _strings = [];
    private int _selected = 1;
    private string _referenceNote = "A2";
    private float _frequency;
    private int _idleTicks;
    private double _initialReference;
    private float Reference => (float)ReferenceSlider.Value;
    private bool Chromatic => ChromaticMode.IsChecked == true;
    private bool Locked => SingleMode.IsChecked == true;

    public TunerView()
    {
        InitializeComponent();
        _timer.Tick += ReadInput;
        IsVisibleChanged += (_, _) =>
        {
            if (_tuner == null) return;
            if (IsVisible) _timer.Start();
            else
            {
                _timer.Stop();
                ReferencePopup.IsOpen = false;
            }
            ClearReading();
        };
    }

    internal void Initialize(TunerEngine tuner, IAudioPlayback host, UserSettings settings, TunerToolbar tools)
    {
        _tools = tools;
        _host = host;
        _tuner = tuner;
        tools.Initialize(tuner, settings);
        tools.InputDeviceSelected += (_, _) => ClearReading();
        tools.FocusButton.Click += (_, _) => UpdateFocus();
        tools.Precise.Click += (_, _) => ShowPitch();
        tools.Motion.Click += (_, _) => ShowPitch();
        TuningBox.ItemsSource = Tunings.All.Keys.Select(k => k.Split(" (")[0]).ToArray();
        ReferenceSlider.Value = Math.Clamp(settings.ReferenceA, 420, 460);
        RefLabel.Text = $"{Reference:F0} Гц";
        bool chromatic = settings.TuningIndex == Tunings.All.Count;
        ChromaticMode.IsChecked = chromatic;
        AutoMode.IsChecked = !chromatic;
        TuningBox.SelectedIndex = chromatic ? 0 : Math.Clamp(settings.TuningIndex, 0, Tunings.All.Count - 1);
    }

    public void SaveTo(UserSettings settings)
    {
        _tools.SaveTo(settings);
        settings.ReferenceA = Reference;
        settings.TuningIndex = Chromatic ? Tunings.All.Count : TuningBox.SelectedIndex == Tunings.All.Count ? 0 : TuningBox.SelectedIndex;
    }

    public void ApplyTheme()
    {
        var background = new RadialGradientBrush
        {
            Center = new Point(.5, .37), GradientOrigin = new Point(.5, .37),
            RadiusX = .71, RadiusY = .8
        };
        background.GradientStops.Add(new GradientStop(ThemeManager.GetColor("CentreBrush"), 0));
        background.GradientStops.Add(new GradientStop(ThemeManager.GetColor("SectionBrush"), .58));
        background.GradientStops.Add(new GradientStop(ThemeManager.GetColor("AppBackgroundBrush"), 1));
        background.Freeze();
        Surface.Background = background;
        Dial.RefreshPalette();
        ShowPitch();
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
        _tools.SetLevel(volume * 1.9);
        if (frequency == _frequency) return;
        _frequency = frequency;
        ShowPitch();
    }

    private void ClearReading()
    {
        _frequency = 0;
        _tools.SetLevel(0);
        ShowPitch();
    }

    private void ShowPitch()
    {
        if (_strings.Length == 0) return;
        bool signal = _frequency > 0;
        var (note, cents) = NoteUtils.FrequencyToNote(_frequency, Reference, true);
        int index = -1;
        if (Chromatic)
        {
            if (signal)
            {
                index = Array.IndexOf(ChromaticNotes, NoteUtils.StripOctave(note));
                _referenceNote = note;
            }
        }
        else
        {
            if (Locked)
            {
                index = _selected;
                if (signal) cents = 1200 * MathF.Log2(_frequency / NoteUtils.NoteToFrequency(_strings[index], Reference));
            }
            else if (signal)
            {
                (index, cents) = Tunings.ClosestString(_frequency, _strings, Reference);
                if (index >= 0) _selected = index;
            }
            _referenceNote = _strings[_selected];
            if (signal && index >= 0) note = _referenceNote;
        }

        bool hasTarget = signal && index >= 0;
        int limit = _tools.Precise.IsChecked == true ? 2 : 5;
        bool tuned = hasTarget && Math.Abs(cents) <= limit;
        string tone = !hasTarget ? "MutedTextBrush" : tuned ? "TargetBrush" : cents < 0 ? "AccentBrush" : "SharpBrush";
        Dial.Update(hasTarget ? cents : null, limit, _tools.Motion.IsChecked == true && SystemParameters.ClientAreaAnimation);
        NoteLabel.Text = signal ? NoteUtils.StripOctave(note) : "—";
        OctaveLabel.Text = signal ? note[^1..] : "";
        FreqLabel.Text = signal ? $"{_frequency:F2} Гц" : "— Гц";
        CentsLabel.Text = hasTarget ? $"{cents:+0.0;−0.0;0.0} ¢" : "";
        Divider.Visibility = Direction.Visibility = hasTarget ? Visibility.Visible : Visibility.Collapsed;
        Direction.Data = tuned ? Check : cents < 0 ? Up : Down;
        InTuneLabel.Text = !signal ? "Ожидание сигнала" : !hasTarget ? "Вне диапазона струн" :
            tuned ? "В строе" : cents < 0 ? "Подтяните" : "Ослабьте";
        if (!Equals(Guide.Tag, tone))
        {
            Guide.Tag = tone;
            Guide.SetResourceReference(TextElement.ForegroundProperty, tone);
        }
        string accent = hasTarget ? tone : "AccentBrush";
        for (int i = 0; i < StringsPanel.Children.Count; i++)
        {
            var key = (Button)StringsPanel.Children[i];
            string state = i == index ? accent : "";
            if (Equals(key.Tag, state)) continue;
            key.Tag = state;
            if (i == index)
            {
                key.SetResourceReference(BackgroundProperty, accent);
                key.SetResourceReference(BorderBrushProperty, accent);
                key.SetResourceReference(ForegroundProperty, "DarkBrush");
            }
            else
            {
                key.ClearValue(BackgroundProperty);
                key.ClearValue(BorderBrushProperty);
                key.ClearValue(ForegroundProperty);
            }
        }
        UpdateReferenceHint();
    }

    private void UpdateReferenceHint()
    {
        if (!Equals(Listen.Tag, _referenceNote))
        {
            Listen.Tag = _referenceNote;
            Listen.ToolTip = $"Эталон {_referenceNote} · {NoteUtils.NoteToFrequency(_referenceNote, Reference):F2} Гц";
        }
    }

    private string[]? _tabStrings;
    internal void TuneFor(int[] notes)
    {
        int i = Tunings.All.Values.ToList().FindIndex(strings => strings.Select(note =>
            (int)Math.Round(69 + 12 * Math.Log2(NoteUtils.NoteToFrequency(note) / 440d))).SequenceEqual(notes));
        if (notes.Length is < 1 or > 12 || notes.Any(n => n < 12 || n > 127))
        {
            ChromaticMode.IsChecked = true;
        }
        else
        {
            AutoMode.IsChecked = true;
            if (i < 0)
            {
                _tabStrings = notes.Select(n => ChromaticNotes[n % 12] + (n / 12 - 1)).ToArray();
                TuningBox.ItemsSource = Tunings.All.Keys.Select(k => k.Split(" (")[0]).Append("Из табов").ToArray();
                i = Tunings.All.Count;
            }
            TuningBox.SelectedIndex = i;
        }
        BuildStrings();
        ClearReading();
    }

    private void BuildStrings()
    {
        if (TuningBox.SelectedIndex < 0) return;
        _strings = TuningBox.SelectedIndex == Tunings.All.Count && _tabStrings != null
            ? _tabStrings : Tunings.All.Values.ElementAt(TuningBox.SelectedIndex);
        _selected = Math.Clamp(_selected, 0, _strings.Length - 1);
        StringsPanel.Children.Clear();
        var notes = Chromatic ? ChromaticNotes : _strings;
        StringsPanel.MaxWidth = Chromatic ? 1100 : 780;
        for (int i = 0; i < notes.Length; i++)
        {
            int index = i;
            string note = notes[i];
            var text = new TextBlock { FontSize = 21, FontWeight = FontWeights.SemiBold };
            text.Inlines.Add(new Run(Chromatic ? note : NoteUtils.StripOctave(note)));
            if (!Chromatic) text.Inlines.Add(new Run(note[^1..]) { FontSize = 13 });
            var key = new Button
            {
                DataContext = new
                {
                    Number = Chromatic ? "" : (notes.Length - i).ToString(),
                    Gauge = Chromatic ? 0 : Gauges[(int)Math.Round(i * 5d / Math.Max(1, notes.Length - 1))],
                    Wound = !Chromatic && i < 3 ? Visibility.Visible : Visibility.Collapsed
                },
                Style = (Style)FindResource("StringKey"),
                ToolTip = Chromatic ? $"Прослушать {note}" : $"{note} · {NoteUtils.NoteToFrequency(note, Reference):F2} Гц",
                Content = text
            };
            AutomationProperties.SetName(key, Chromatic ? $"Прослушать {note}" : $"Струна {notes.Length-i}, {note}");
            key.Click += (_, _) =>
            {
                if (Chromatic)
                {
                    _referenceNote = note + _referenceNote[^1];
                    UpdateReferenceHint();
                    PlayReference();
                }
                else SelectString(index);
            };
            StringsPanel.Children.Add(key);
        }
        ShowPitch();
    }

    private void SelectString(int index)
    {
        bool rebuild = Chromatic;
        _selected = index;
        SingleMode.IsChecked = true;
        if (rebuild) BuildStrings();
        else ShowPitch();
    }

    private void Mode_Click(object sender, RoutedEventArgs e) => BuildStrings();

    private void TuningBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Chromatic) AutoMode.IsChecked = true;
        BuildStrings();
    }

    private void UpdateFocus()
    {
        Modes.Visibility = StringsPanel.Visibility = _tools.FocusButton.IsChecked == true ? Visibility.Collapsed : Visibility.Visible;
    }

    internal bool HandleShortcut(KeyEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.None || TuningBox.IsDropDownOpen || _tools.Options.IsOpen || ReferencePopup.IsOpen)
            return false;
        if (e.Key == Key.F || (e.Key == Key.Escape && _tools.FocusButton.IsChecked == true))
        {
            if (!e.IsRepeat) _tools.FocusButton.IsChecked = _tools.FocusButton.IsChecked != true;
            UpdateFocus();
        }
        else if (e.Key is >= Key.D1 and <= Key.D9 && e.Key - Key.D0 <= _strings.Length) SelectString(_strings.Length - (e.Key - Key.D0));
        else return false;
        e.Handled = true;
        return true;
    }

    private void Reference_Click(object sender, RoutedEventArgs e)
    {
        _initialReference = ReferenceSlider.Value;
        ReferencePopup.IsOpen = true;
        ReferenceSlider.Focus();
    }

    private void Reference_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        ReferenceSlider.Value = _initialReference;
        ReferencePopup.IsOpen = false;
        ReferenceButton.Focus();
        e.Handled = true;
    }

    private void Reference_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_tuner == null) return;
        RefLabel.Text = $"{Reference:F0} Гц";
        Listen.Tag = null;
        BuildStrings();
    }

    private void RefDown_Click(object sender, RoutedEventArgs e) => ReferenceSlider.Value--;
    private void RefUp_Click(object sender, RoutedEventArgs e) => ReferenceSlider.Value++;
    private void RefReset_Click(object sender, RoutedEventArgs e) => ReferenceSlider.Value = 440;
    private void Listen_Click(object sender, RoutedEventArgs e) => PlayReference();

    private void PlayReference()
    {
        if (_host is { OutputAvailable: true, SampleRate: > 0 })
        {
            int rate = _host.SampleRate;
            _host.PlaySequence(new SampleSequence(NoteSynth.GenerateNote(
                NoteUtils.NoteToFrequency(_referenceNote, Reference), rate, 1.6f, .18f), rate));
        }
    }
}
