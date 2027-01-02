using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GuitarToolkit.Core.Models;
using GuitarToolkit.Core.Services;

namespace GuitarToolkit.UI;

public partial class HarmonyView : UserControl, IThemeAware
{
    private ToolkitHostView _host = null!;
    private UserSettings _settings = null!;
    private IAudioPlayback _audio = null!;
    private bool _scales, _updating, _zoom;
    private int _root, _type, _layout, _position, _filter, _step;
    private int _spot = -1, _selectedTriad = -1;
    private NoteMode _mode;
    private GuitarFingering[] _variants = [];
    private Triad[] _triads = [];
    private FretPoint[] _route = [];
    private BoardState _board = null!;
    private int[] _intervals = [];
    private string ChordType => ChordLibrary.Types[_type];
    private ScaleDefinition Scale => ScaleLibrary.All[_type];
    private bool Walk => _scales && _layout == 2;
    private bool Box => _scales && _layout == 1;
    private bool Harmonize => _scales && _layout == 3;
    private bool OnNeck => _scales || _layout == 2;
    private bool Reel => !_scales && _layout == 1;
    private GuitarFingering? Current => _variants.ElementAtOrDefault(_position);
    private string NameOf(int pitch) => Harmony.Name(pitch, _settings.PreferFlats);
    private static Visibility Show(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;
    private static string PositionName(GuitarFingering v) => v.Chord.Frets.Contains(0) ? "Открытая" : $"{v.Chord.BaseFret} лад";

    public HarmonyView()
    {
        InitializeComponent();
        Chart.Picked += Pick;
        Neck.Picked += Pick;
        Charts.PreviewMouseLeftButtonDown += StartSwipe;
        Charts.PreviewMouseMove += DragSwipe;
        Charts.PreviewMouseLeftButtonUp += EndSwipe;
        Charts.LostMouseCapture += (_, _) => CancelSwipe();
        _noticeTimer.Tick += (_, _) => HideNotice();
        IsVisibleChanged += (_, _) =>
        {
            if (_settings == null) return;
            if (IsVisible) { _zoom = false; Render(); }
            else { Menu.IsOpen = false; HideNotice(); CancelSwipe(); Stop(); }
        };
        _progress.Tick += PlaybackTick;
    }

    internal void Initialize(ToolkitHostView host, IAudioPlayback audio, UserSettings settings, bool scales)
    {
        _host = host;
        _settings = settings;
        _audio = audio;
        _scales = scales;
        settings.FretCount = settings.FretCount is 12 or 17 or 24 ? settings.FretCount : 17;
        settings.FavoriteScales ??= [];
        _root = Math.Max(0, Array.IndexOf(ScaleLibrary.NoteNames, scales ? settings.LastScaleRoot : settings.LastChordRoot));
        _type = scales ? Math.Clamp(settings.LastScaleIndex, 0, ScaleLibrary.All.Count - 1)
                       : Math.Max(0, Array.IndexOf(ChordLibrary.Types, settings.LastChordType));
        _mode = scales ? (settings.ScaleDegrees ? NoteMode.Degrees : NoteMode.Notes)
                       : (NoteMode)Math.Clamp(settings.ChordLabels, 0, 2);
        _layout = scales ? Math.Clamp(settings.ScaleLayout, 0, 3) : Math.Clamp(settings.ChordLayout, 0, 2);
        if (!scales) ChordLibrary.LoadFavorites();
        _updating = true;
        var titles = scales ? ScaleLibrary.All.Select(s => s.Name.Split(" (")[0]) : ChordLibrary.Types.Select(ChordTheory.GetTypeName);
        Quality.ItemsSource = titles.Select(title => new
        {
            Title = title,
            Icon = scales ? "M4 6h16M4 12h16M4 18h16M7 4v4m9 2v4M10 16v4" : "M4 5h16v15H4zM9 5v15m6-15v15M4 12h16M7 8h4m2 8h4"
        }).ToArray();
        _updating = false;
        RefreshMusic();
        ApplyTheme();
    }

    private void RefreshMusic()
    {
        Stop();
        _position = _step = 0;
        _spot = _selectedTriad = -1;
        if (_scales)
        {
            _intervals = Scale.Intervals;
            _triads = Harmony.Triads(_root, Scale);
            if (Harmonize && _triads.Length == 0) _layout = 0;
            _settings.LastScaleRoot = ScaleLibrary.NoteNames[_root];
            _settings.LastScaleIndex = _type;
        }
        else
        {
            _intervals = ChordTheory.Formulas[ChordType];
            _variants = GuitarFingering.For(_root, ChordType).Where(v => _filter switch
            {
                1 => v.Easy, 2 => v.Bars.Length > 0, _ => true
            }).ToArray();
            if (_variants.Length == 0) _layout = 0;
            _settings.LastChordRoot = ScaleLibrary.NoteNames[_root];
            _settings.LastChordType = ChordType;
        }
        Render();
    }

    internal void SelectMusic(int root, int type, bool triad)
    {
        _root = root;
        _type = type;
        _filter = _layout = 0;
        _host.HarmonyFocus.IsChecked = _zoom = false;
        RefreshMusic();
        if (triad && _scales && _triads.Length > 0)
        {
            _layout = 3;
            _selectedTriad = 0;
            Render();
        }
    }

    private void QualityChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updating || Quality.SelectedIndex < 0) return;
        _type = Quality.SelectedIndex;
        RefreshMusic();
    }

    private void ToggleAccidental(object sender, RoutedEventArgs e)
    {
        _settings.PreferFlats = !_settings.PreferFlats;
        Render();
    }

    public void ApplyTheme()
    {
        var glow = new RadialGradientBrush(ThemeManager.GetColor("CentreBrush"), ThemeManager.GetColor("AppBackgroundBrush"))
        {
            Center = new Point(.5, .4), GradientOrigin = new Point(.5, .4), RadiusX = .66, RadiusY = .82
        };
        glow.Freeze();
        Surface.Background = glow;
        foreach (var board in new[] { Chart, Neck, Previous, Next }) board.InvalidateVisual();
        if (_scales && _settings != null && IsVisible) Render();
        foreach (Button button in Variants.Children)
            if (button.Content is Panel panel && panel.Children[0] is HarmonyBoard mini) mini.InvalidateVisual();
    }

    private void Render()
    {
        HideNotice();
        // Keep keyboard navigation in the same group when its buttons are refreshed.
        var focused = IsKeyboardFocusWithin ? Keyboard.FocusedElement as Button : null;
        var group = focused?.Parent as Panel;
        int index = focused != null && group != null ? group.Children.IndexOf(focused) : -1;
        _updating = true;
        try
        {
            if (_scales)
            {
                _settings.ScaleLayout = _layout;
                _settings.ScaleDegrees = _mode == NoteMode.Degrees;
                _settings.ScaleStart = Math.Clamp(_settings.ScaleStart, 0, _settings.FretCount - 4);
                _route = Harmony.Octave(_root, Scale, _settings.FretCount, _settings.PracticeDropD);
            }
            else
            {
                _settings.ChordLayout = _layout;
                _settings.ChordLabels = (int)_mode;
            }
            Quality.SelectedIndex = _type;
            Accidental.Content = _settings.PreferFlats ? "♭" : "♯";
            Tools.Visibility = Bottom.Visibility = Show(!_zoom);
            bool chart = !_scales && _layout == 0;
            Strip.Visibility = Show(!chart && (!Reel || !_zoom));
            Charts.Visibility = Show(!OnNeck);
            Neck.Visibility = Show(OnNeck);
            Summary.Visibility = Positions.Visibility = Show(chart && !_zoom);
            LeftSide.Width = RightSide.Width = new GridLength(chart && _zoom ? 0 : 30, GridUnitType.Star);
            bool missing = !_scales && Current == null;
            Empty.Visibility = Show(missing);
            Chart.Visibility = Show(!OnNeck && !missing);
            Previous.Visibility = Next.Visibility = Show(Reel && _variants.Length > 1);
            Play.IsEnabled = !missing;
            Pager.Visibility = Show(!_scales && !missing || Walk || Box);
            Legend.Visibility = Show(_scales && _layout == 0);
            HarmonyBar.Visibility = Show(Harmonize);
            Range.Visibility = Show(Box);
            if (Box)
            {
                Range.Maximum = _settings.FretCount - 4;
                Range.Value = _settings.ScaleStart;
            }
            BuildState();
            BuildKeys();
            BuildSummary(chart);
            BuildModes();
            BuildTriads();
            if (chart && !_zoom) BuildVariants();
            DrawSelection();
            UpdatePlay();
            if (group is { IsVisible: true } && index >= 0 && index < group.Children.Count && focused != group.Children[index])
                group.Children[index].Focus();
        }
        finally { _updating = false; }
    }

    private Core.Jam.JamScale? _guide;

    private void BuildState()
    {
        _guide = null;
        if (_scales && _intervals.Length != 12)
        {
            var match = Core.Jam.JamTheory.Modes.FirstOrDefault(m =>
                Core.Jam.JamTheory.At(m.Id, 0).Pitches.SequenceEqual(_intervals));
            if (match != null) _guide = Core.Jam.JamTheory.At(match.Id, _root, NameOf(_root));
        }
        CharacterLegend.Visibility = Show(_guide != null);
        CharacterRing.Stroke = JamNeck.Amber;
        var notes = new string[12];
        var degrees = new string[12];
        foreach (int i in _intervals)
        {
            int pitch = (_root + i) % 12;
            degrees[pitch] = Harmony.Degree(i, _scales ? null : ChordType, _scales ? Scale : null);
            notes[pitch] = _intervals.Length == 12 ? NameOf(pitch) : Harmony.Spell(_root, i, degrees[pitch], _settings.PreferFlats);
        }
        _board = new(_settings, _root, notes, degrees, _mode, _spot, Box ? _settings.ScaleStart : null,
            Walk ? _route : null, _step, Harmonize ? _triads.ElementAtOrDefault(_selectedTriad) : null,
            Character: _guide?.Pitches.Where((_, k) => _guide.Color[k]).ToArray(),
            DropD: _scales && _settings.PracticeDropD);
    }

    private void DrawSelection()
    {
        Counter.Text = "";
        if (OnNeck) Neck.Update(_board, Current, neck: true);
        else if (Current != null)
        {
            Chart.Update(_board, Current);
            if (Reel)
            {
                Previous.Update(_board, _variants[Offset(-1)]);
                Next.Update(_board, _variants[Offset(1)]);
            }
        }
        if (Walk)
        {
            var point = _route[_step];
            Position.Text = $"{6 - point.String}-я струна · " + (point.Fret == 0 ? "открытая" : $"лад {point.Fret}");
            Counter.Text = $"{_step + 1} / {_route.Length}";
        }
        else if (Box) Position.Text = $"Лады {_settings.ScaleStart}–{_settings.ScaleStart + 4}";
        else if (Current != null)
        {
            Position.Text = PositionName(Current);
            Counter.Text = $"{_position + 1} / {_variants.Length}";
        }
    }

    private void Pick(int value)
    {
        if (Walk)
        {
            Stop();
            _step = value;
        }
        else
        {
            if (_selectedTriad >= 0) Stop();
            _spot = _spot == value ? -1 : value;
            _selectedTriad = -1;
        }
        Render();
    }

    private void RangeChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_updating || !Box) return;
        _settings.ScaleStart = (int)Math.Round(e.NewValue);
        BuildState();
        DrawSelection();
    }

    private int Offset(int delta) => (_position + delta + _variants.Length) % _variants.Length;

    private void Move(int delta)
    {
        Stop();
        if (Walk) _step = (_step + delta + _route.Length) % _route.Length;
        else if (_scales)
        {
            _layout = 1;
            _settings.ScaleStart += delta;
            _selectedTriad = -1;
        }
        else if (_variants.Length > 0) _position = Offset(delta);
        Render();
    }

    private void Backward(object sender, RoutedEventArgs e) => Move(-1);
    private void Forward(object sender, RoutedEventArgs e) => Move(1);
    private void ClearFilter(object sender, RoutedEventArgs e) { _filter = 0; RefreshMusic(); }

    internal void SetFocus(bool active)
    {
        _host.HarmonyFocus.IsChecked = _zoom = active;
        Render();
    }

    private Point? _drag;
    private void StartSwipe(object sender, MouseButtonEventArgs e)
    {
        if (Reel && _variants.Length > 1) _drag = e.GetPosition(Charts);
    }

    private void DragSwipe(object sender, MouseEventArgs e)
    {
        if (_drag == null) return;
        if (e.LeftButton != MouseButtonState.Pressed) { CancelSwipe(); return; }
        double dx = e.GetPosition(Charts).X - _drag.Value.X;
        if (Math.Abs(dx) <= SystemParameters.MinimumHorizontalDragDistance) return;
        Charts.CaptureMouse();
        if (SystemParameters.ClientAreaAnimation) Charts.RenderTransform = new TranslateTransform(Math.Clamp(dx * .45, -90, 90), 0);
    }

    private void EndSwipe(object sender, MouseButtonEventArgs e)
    {
        if (_drag == null) return;
        double distance = e.GetPosition(Charts).X - _drag.Value.X + Charts.RenderTransform.Value.OffsetX;
        CancelSwipe();
        if (Math.Abs(distance) > 42) { e.Handled = true; Move(distance > 0 ? -1 : 1); }
        else if (Previous.IsMouseOver) Move(-1);
        else if (Next.IsMouseOver) Move(1);
    }

    private void CancelSwipe()
    {
        _drag = null;
        Charts.RenderTransform = Transform.Identity;
        if (Charts.IsMouseCaptured) Charts.ReleaseMouseCapture();
    }

    internal bool HandleShortcut(KeyEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.None || Menu.IsOpen || Quality.IsDropDownOpen) return false;
        switch (e.Key)
        {
            case Key.P: if (!e.IsRepeat && Play.IsEnabled) PlayClick(this, e); break;
            case Key.F: if (!e.IsRepeat) SetFocus(!_zoom); break;
            case Key.Left: case Key.Right:
                if (Range.IsKeyboardFocusWithin || Quality.IsKeyboardFocusWithin) return false;
                Move(e.Key == Key.Left ? -1 : 1);
                break;
            case Key.Escape:
                if (_drag != null) CancelSwipe();
                else if (_spot >= 0 || _selectedTriad >= 0) { Stop(); _spot = _selectedTriad = -1; Render(); }
                else if (_zoom) SetFocus(false);
                else if (_progress.IsEnabled) Stop();
                else return false;
                break;
            default: return false;
        }
        return e.Handled = true;
    }
}
