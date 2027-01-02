using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using GuitarToolkit.Core.Services;

namespace GuitarToolkit.UI;

// Shared presentation and transport for the circle and the interval trainer.
public class TheoryView : UserControl, IThemeAware
{
    protected ToolkitHostView Host = null!;
    protected UserSettings Settings = null!;
    protected IAudioPlayback Audio => _audio;
    private IAudioPlayback _audio = null!;
    private readonly PlaybackTransport _preview = new();
    private readonly DispatcherTimer _end = new() { Interval = TimeSpan.FromMilliseconds(30) };
    private readonly DispatcherTimer _hide = new() { Interval = TimeSpan.FromSeconds(1.6) };
    private readonly Border _notice = new();
    private Button? _playing;
    private object? _original;
    protected bool MenuVisible => _menu.IsOpen;
    protected virtual void OnMenuClosed() { }
    private readonly Popup _menu = new() { StaysOpen = false, AllowsTransparency = true };
    protected readonly StackPanel Items = new();
    protected bool Zoom { get; private set; }
    protected bool IsPlaying(Button button) => button == _playing;
    protected bool Playing => _end.IsEnabled;
    protected const string Accent = "AccentBrush", Mint = "TargetBrush", Dim = "MutedTextBrush", Ink = "TextBrush";
    protected const string Arrow = "M4 12h15m-6-6 6 6-6 6", Check = "M4 13l5 5L20 6", Close = "M6 6l12 12M6 18 18 6";
    protected const string Shuffle = "M3 6h3c6 0 6 12 12 12h3m-3-3 3 3-3 3M3 18h3q2 0 4-3M14 9q2-3 4-3h3m-3-3 3 3-3 3";
    protected const string Triangle = "M6 4L20 12 6 20Z";
    protected const string Star = "M12 2l3.1 6.5 7 1-5.1 5 1.2 7-6.2-3.4-6.2 3.4 1.2-7-5.1-5 7-1z";
    protected const string Down = "M6 9l6 6 6-6";

    internal void Initialize(ToolkitHostView host, IAudioPlayback audio, UserSettings settings)
    {
        Host = host;
        Settings = settings;
        _audio = audio;
        settings.FavoriteKeys ??= [];
        var root = (Grid)Content;
        _menu.Child = new Border
        {
            Style = (Style)FindResource("MenuSurface"), Margin = new Thickness(3),
            Child = new ScrollViewer
            {
                MaxHeight = 535, Content = Items, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            }
        };
        root.Children.Add(_menu);
        _menu.Closed += (_, _) => OnMenuClosed();
        _notice.Style = (Style)FindResource("MenuSurface");
        _notice.Visibility = Visibility.Collapsed;
        _notice.HorizontalAlignment = HorizontalAlignment.Center;
        _notice.VerticalAlignment = VerticalAlignment.Bottom;
        _notice.IsHitTestVisible = false;
        _notice.Margin = new Thickness(0, 0, 0, 85);
        Grid.SetRowSpan(_notice, 10);
        Grid.SetColumnSpan(_notice, 10);
        root.Children.Add(_notice);
        _hide.Tick += (_, _) => { _hide.Stop(); _notice.Visibility = Visibility.Collapsed; };
        _end.Tick += (_, _) =>
        {
            if (_preview.Position(Audio.OutputGeneration, Audio.DeviceFrame) is not int frame ||
                frame >= _preview.Clip!.Length) Stop(false);
        };
        _menu.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { Dismiss(); e.Handled = true; }
            if (e.Key is Key.Up or Key.Down && Keyboard.FocusedElement is UIElement item && item is not TextBox { AcceptsReturn: true })
            {
                item.MoveFocus(new TraversalRequest(e.Key == Key.Up ? FocusNavigationDirection.Previous : FocusNavigationDirection.Next));
                e.Handled = true;
            }
        };
        KeyboardNavigation.SetTabNavigation(Items, KeyboardNavigationMode.Cycle);
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible) { Zoom = false; Refresh(); }
            else { _menu.IsOpen = false; Stop(); _hide.Stop(); _notice.Visibility = Visibility.Collapsed; }
        };
        Unloaded += (_, _) => Stop();
        Setup();
    }

    protected virtual void Setup() { }
    protected virtual void Refresh() { }
    protected virtual bool Shortcut(Key key) => false;
    public virtual void ApplyTheme()
    {
        Background = new RadialGradientBrush(ThemeManager.GetColor("CentreBrush"), ThemeManager.GetColor("AppBackgroundBrush"))
        {
            Center = new Point(.42, .42), GradientOrigin = new Point(.42, .42), RadiusX = .72, RadiusY = .8
        };
    }

    internal void SetFocus(bool active)
    {
        Host.HarmonyFocus.IsChecked = Zoom = active;
        Refresh();
    }

    internal bool HandleShortcut(KeyEventArgs e)
    {
        if (_menu.IsOpen || Keyboard.Modifiers != ModifierKeys.None) return false;
        if (e.IsRepeat && e.Key is not (Key.Left or Key.Right)) return false;
        if (e.Key == Key.F && this is not ComposerView { Page: 2 }) SetFocus(!Zoom);
        else if (e.Key == Key.Escape && Playing) Stop();
        else if (e.Key == Key.Escape && Zoom) SetFocus(false);
        else if (!Shortcut(e.Key)) return false;
        return e.Handled = true;
    }

    protected void Stop(bool interrupt = true)
    {
        if (!Playing) return;
        _end.Stop();
        _preview.Pause();
        if (interrupt) _audio.StopPlayback();
        if (_playing != null) _playing.Content = _original;
        _playing = null;
        _original = null;
    }

    protected void Sound(Func<int, float[]> synthesize, Button? button = null)
    {
        bool toggle = button != null && button == _playing;
        Stop();
        int rate = _audio.SampleRate;
        if (toggle || rate <= 0 || !_audio.OutputAvailable) return;
        var samples = synthesize(rate);
        _audio.PlaySequence(_preview.Start(samples, rate, Audio.OutputGeneration));
        _end.Start();
        _playing = button;
        if (button != null)
        {
            _original = button.Content;
            button.Content = Glyph("M5 5h14v14H5Z", true);
        }
    }

    protected static Visibility Show(bool yes) => yes ? Visibility.Visible : Visibility.Collapsed;
    protected static TextBlock Txt(string s, double size = 14, string color = Ink)
    {
        var t = new TextBlock { Text = s, FontSize = size, VerticalAlignment = VerticalAlignment.Center };
        t.SetResourceReference(TextBlock.ForegroundProperty, color);
        return t;
    }

    protected static StackPanel Row(params UIElement[] children)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        foreach (var child in children) row.Children.Add(child);
        return row;
    }

    protected static DockPanel Split(UIElement left, UIElement right)
    {
        var panel = new DockPanel();
        DockPanel.SetDock(right, Dock.Right);
        panel.Children.Add(right);
        panel.Children.Add(left);
        return panel;
    }

    protected static Path Glyph(string data, bool filled = false, double size = 19, string color = Accent)
    {
        var path = new Path
        {
            Width = size, Height = size, Stretch = Stretch.Uniform, Data = Geometry.Parse(data),
            VerticalAlignment = VerticalAlignment.Center, StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeThickness = 1.6
        };
        path.SetResourceReference(Shape.StrokeProperty, color);
        if (filled) path.SetResourceReference(Shape.FillProperty, color);
        return path;
    }

    protected Button Btn(string name, Action<Button> action, bool active = false, string? icon = null)
    {
        var b = new Button
        {
            Style = (Style)FindResource("FlatButton"), VerticalAlignment = VerticalAlignment.Center,
            Content = icon == null ? name : Row(Glyph(icon, size: 16), Txt("  " + name))
        };
        AutomationProperties.SetName(b, name);
        b.Click += (_, _) => action(b);
        if (active) b.SetResourceReference(BackgroundProperty, "KeyBrush");
        return b;
    }

    protected Button Symbol(string name, string icon, Action<Button> action, bool filled = false)
    {
        var b = Btn(name, action);
        b.Content = Glyph(icon, filled, 17);
        b.ToolTip = name;
        b.Width = 38;
        b.Padding = new Thickness(3);
        return b;
    }

    protected Border Segments(string[] names, int active, Action<int> select, string[]? icons = null)
    {
        var row = Row();
        foreach (int i in Enumerable.Range(0, names.Length))
            row.Children.Add(Btn(names[i], _ => select(i), i == active, icons?[i]));
        var border = new Border
        {
            CornerRadius = new CornerRadius(14), Padding = new Thickness(4), Child = row,
            BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        border.SetResourceReference(Border.BackgroundProperty, "AppBackgroundBrush");
        border.SetResourceReference(Border.BorderBrushProperty, "PanelBorderBrush");
        return border;
    }

    protected void Notice(string text)
    {
        _notice.Child = Txt(text);
        _notice.Visibility = Visibility.Visible;
        _hide.Stop();
        _hide.Start();
    }

    protected void Dismiss()
    {
        _menu.IsOpen = false;
        _menu.PlacementTarget?.Focus();
    }

    protected void MenuAt(UIElement anchor, double width, bool centered = false)
    {
        Items.Children.Clear();
        Items.Width = width;
        _menu.PlacementTarget = centered ? this : anchor;
        _menu.Placement = centered ? PlacementMode.Center : PlacementMode.Bottom;
        if (!_menu.IsOpen)
        {
            _menu.IsOpen = true;
            Dispatcher.InvokeAsync(() =>
            {
                if (_menu.IsOpen)
                {
                    ((ScrollViewer)((Border)_menu.Child).Child).ScrollToTop();
                    Items.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
                }
            }, DispatcherPriority.Loaded);
        }
    }

    protected void Item(string name, Action action, bool selected = false) =>
        Items.Children.Add(Btn(name, _ => { Dismiss(); action(); }, selected));

    internal virtual void OpenLibrary(Button anchor)
    {
        MenuAt(anchor, 245);
        if (Settings.FavoriteKeys.Count == 0) Items.Children.Add(Txt("Отметьте тональность звёздочкой"));
        foreach (var key in GuitarToolkit.Core.Models.CircleKey.All.Where(k => Settings.FavoriteKeys.Contains(k.Slot)))
            Item($"{key.Name}   ·   {key.Title}", () => Host.OpenCircle(key.Slot), key.Slot == Settings.CircleKey);
    }

    internal virtual void OpenOptions(Button anchor)
    {
        MenuAt(anchor, 320);
        var theme = ThemeManager.Parse(Settings.ThemeName);
        void Change(ToolkitTheme choice)
        {
            Host.SetHarmonyTheme(choice);
            OpenOptions(anchor);
        }
        Items.Children.Add(Segments(["Тёмная", "Светлая"], theme.IsLight ? 1 : 0, i => Change(new(theme.Id, i == 1))));
        var grid = new UniformGrid { Columns = 2, Margin = new Thickness(0, 10, 0, 8) };
        foreach (var palette in ThemeManager.Palettes)
        {
            var b = Btn(palette.Name, _ => Change(new(palette.Id, theme.IsLight)), theme.Id == palette.Id);
            b.Content = Row(new Ellipse { Width = 12, Height = 12, Fill = new SolidColorBrush(palette.Accent(theme.IsLight)) },
                Txt("  " + palette.Name));
            b.Margin = new Thickness(2);
            grid.Children.Add(b);
        }
        Items.Children.Add(grid);
        if (this is TabPlayerView or JamView) return;
        Items.Children.Add(Txt("F   Крупный режим     P   Воспроизведение", 13, Dim));
        if (this is ComposerView)
            Items.Children.Add(Txt("Ctrl+Z / Ctrl+Y   Отмена и повтор", 13, Dim));
        else if (this is IntervalTrainerView)
            Items.Children.Add(Txt("1–9   Ответ     Enter   Дальше", 13, Dim));
        else Items.Children.Add(Txt("← →   По кругу     ↑ ↓   Мажор и минор", 13, Dim));
    }
}
