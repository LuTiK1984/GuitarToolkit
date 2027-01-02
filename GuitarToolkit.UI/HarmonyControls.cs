using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using GuitarToolkit.Core.Models;

namespace GuitarToolkit.UI;

public partial class HarmonyView
{
    private static readonly string[] LayoutNames = ["Схема", "Лента", "Гриф"];
    private static readonly string[] ScaleLayouts = ["Весь гриф", "Позиция", "Октава", "Аккорды"];
    private static readonly string[] LabelNames = ["Пальцы", "Ноты", "Ступени"];
    private static readonly string[] FilterNames = ["Все", "Простые", "Баррэ"];
    private static readonly string[] Syllables = ["До", "Ре", "Ми", "Фа", "Соль", "Ля", "Си"];
    private const string Star = "M12 2l3.1 6.5 7 1-5.1 5 1.2 7-6.2-3.4-6.2 3.4 1.2-7-5.1-5 7-1z";
    private const string Link = "M8 16l8-8M6 11l-2 2a5 5 0 0 0 7 7l2-2m-2-12 2-2a5 5 0 0 1 7 7l-2 2";
    private const string NeckIcon = "M2 5h20v14H2zM7 5v14m6-14v14m5-14v14M2 12h20";
    private const string ShapeIcon = "M6 4h12v16H6zM10 4v16m4-16v16M6 9h12M6 15h12";

    private static TextBlock Text(string content, double size = 14, string color = "ToneTextBrush")
    {
        var t = new TextBlock { Text = content, FontSize = size, VerticalAlignment = VerticalAlignment.Center };
        t.SetResourceReference(TextBlock.ForegroundProperty, color);
        return t;
    }

    private static StackPanel Row(params UIElement[] elements)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        foreach (var child in elements) panel.Children.Add(child);
        return panel;
    }

    private Path Glyph(string data, bool filled = false)
    {
        var icon = new Path { Style = (Style)FindResource("Icon"), Data = Geometry.Parse(data) };
        icon.SetResourceReference(Shape.StrokeProperty, "AccentBrush");
        if (filled) icon.SetResourceReference(Shape.FillProperty, "AccentBrush");
        return icon;
    }

    private Button ActionButton(string name, Action? action, string style = "FlatButton", bool selected = false)
    {
        var b = new Button { Style = (Style)FindResource(style), Content = name, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(b, name);
        if (selected) b.SetResourceReference(BackgroundProperty, "KeyBrush");
        if (action != null) b.Click += (_, _) => action();
        return b;
    }

    private static Border Disc(string label, double size, bool tonic, bool selected, double font)
    {
        var text = Text(label, font, selected ? "DarkBrush" : tonic ? "TargetBrush" : "ToneTextBrush");
        text.HorizontalAlignment = HorizontalAlignment.Center;
        var disc = new Border
        {
            Width = size, Height = size, CornerRadius = new CornerRadius(size / 2),
            Child = text, BorderThickness = new Thickness(1)
        };
        string color = tonic ? "TargetBrush" : "AccentBrush";
        disc.SetResourceReference(Border.BackgroundProperty, selected ? color : tonic ? "SubtleBrush" : "KeyBrush");
        disc.SetResourceReference(Border.BorderBrushProperty, tonic || selected ? color : "KnobEdgeBrush");
        return disc;
    }

    private void BuildKeys()
    {
        Keys.Children.Clear();
        for (int i = 0; i < 12; i++)
        {
            int pitch = i;
            string name = NameOf(i);
            double font = name.Length == 1 ? 17 : 15;
            var b = ActionButton(name, () => { _root = pitch; RefreshMusic(); }, "Bare");
            b.Height = 50;
            if (i == _root)
            {
                var ring = new Border
                {
                    Child = Disc(name, 42, false, true, font), Padding = new Thickness(2),
                    BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(24)
                };
                ring.SetResourceReference(Border.BorderBrushProperty, "KnobEdgeBrush");
                b.Content = ring;
            }
            else b.Content = Text(name, font, name.Length == 1 ? "TextBrush" : "MutedTextBrush");
            Keys.Children.Add(b);
        }
    }

    private void BuildModes()
    {
        Layouts.Children.Clear();
        Modes.Children.Clear();
        var views = _scales ? ScaleLayouts : LayoutNames;
        string[] icons = _scales ? [NeckIcon, ShapeIcon, "M3 19h5v-5h5V9h5V4h3", "M3 7l9-4 9 4-9 4zM3 12l9 4 9-4M3 17l9 4 9-4"]
            : [ShapeIcon, "M7 4h10v16H7zM3 7v10M21 7v10", NeckIcon];
        for (int i = 0; i < views.Length; i++)
        {
            if (i == 3 && _triads.Length == 0) continue;
            int index = i;
            var b = ActionButton(views[i], () =>
            {
                Stop();
                _layout = index;
                _step = 0;
                _spot = _selectedTriad = -1;
                Render();
            }, selected: i == _layout);
            b.Content = Row(Glyph(icons[i]), Text("  " + views[i]));
            b.IsEnabled = _scales || i == 0 || _variants.Length > 0;
            Layouts.Children.Add(b);
        }
        foreach (var mode in Enum.GetValues<NoteMode>())
        {
            if (_scales && mode == NoteMode.Fingers) continue;
            var b = ActionButton(LabelNames[(int)mode], () => { _mode = mode; Render(); }, selected: mode == _mode);
            b.Padding = new Thickness(16, 6, 16, 6);
            Modes.Children.Add(b);
        }
    }

    private TextBlock Symbol(bool large)
    {
        string suffix = ChordType == "Major" ? "" : ChordType;
        string root = NameOf(_root);
        double size = large ? (root.Length + suffix.Length > 4 ? 68 : 94) : 49;
        var t = Text(root, size, "TextBrush");
        var sub = new System.Windows.Documents.Run(suffix) { FontSize = size * .55 };
        sub.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "ToneTextBrush");
        t.Inlines.Add(sub);
        return t;
    }

    private void BuildSummary(bool chart)
    {
        Strip.Children.Clear();
        Summary.Children.Clear();
        var fav = ActionButton("Избранное", Favorite);
        fav.Content = Glyph(Star, IsFavorite);
        fav.ToolTip = IsFavorite ? "Убрать из избранного" : "В избранное";
        var formula = Formula();
        if (_scales)
        {
            Strip.Children.Add(fav);
            Strip.Children.Add(formula);
            var unmark = ActionButton("Снять выделение", () => { _spot = -1; Render(); });
            unmark.Content = Glyph("M6 6l12 12M6 18 18 6");
            unmark.Visibility = _spot < 0 ? Visibility.Hidden : Visibility.Visible;
            Strip.Children.Add(unmark);
            var guide = ActionButton(_settings.PracticeDropD ? "Разбор · Drop D" : "Разбор", null);
            guide.Click += (_, _) => ScaleGuide(guide);
            Strip.Children.Add(guide);
            return;
        }
        var input = ActionButton("Прогрессия", () =>
        {
            Stop();
            _host.HarmonyInput.OpenSession(_host.ChordSession, selected: NameOf(_root) + (ChordType == "Major" ? "" : ChordType), refresh: Render);
        });
        input.Content = Row(Glyph(ProgressionEditor.Pencil), Text("  Прогрессия"));
        var undo = ActionButton("Отменить правку прогрессии", () => { _host.ChordSession.Restore(false); Render(); });
        undo.Content = Glyph("M3 10h11a6 6 0 0 1 0 12h-2M9 4l-6 6 6 6");
        undo.ToolTip = "Отменить правку прогрессии";
        undo.Visibility = Show(_host.ChordSession.CanUndo);
        var link = ActionButton("Подходящие гаммы", null);
        link.Click += (_, _) => OpenScales(link);
        link.Content = Row(Glyph(Link), Text(chart ? "  Подходящие гаммы" : "  Гаммы"));
        if (!chart)
        {
            Strip.Children.Add(Symbol(false));
            Strip.Children.Add(fav);
            Strip.Children.Add(formula);
            Strip.Children.Add(link);
            Strip.Children.Add(input);
            Strip.Children.Add(undo);
            return;
        }
        var title = new Grid();
        title.Children.Add(Symbol(true));
        title.HorizontalAlignment = HorizontalAlignment.Center;
        fav.HorizontalAlignment = HorizontalAlignment.Right;
        fav.VerticalAlignment = VerticalAlignment.Top;
        fav.Margin = new Thickness(0, 0, -36, 0);
        title.Children.Add(fav);
        Summary.Children.Add(title);
        var name = NameOf(_root);
        string[] kinds = ["мажор", "минор", "доминантсептаккорд", "мажорный септаккорд", "минорный септаккорд",
            "с секундой", "с квартой", "уменьшённый", "увеличенный"];
        var caption = Text($"{Syllables["CDEFGAB".IndexOf(name[0])]}{name[1..]} {kinds[_type]}", 19);
        caption.TextAlignment = TextAlignment.Center;
        caption.TextWrapping = TextWrapping.Wrap;
        Summary.Children.Add(caption);
        formula.Margin = new Thickness(0, 31, 0, 23);
        Summary.Children.Add(formula);
        Summary.Children.Add(Row(link, input, undo));
    }

    private StackPanel Formula()
    {
        var row = Row();
        row.HorizontalAlignment = HorizontalAlignment.Center;
        row.Margin = new Thickness(18, 0, 18, 0);
        bool dense = _intervals.Length > 8;
        double size = dense ? 36 : 45;
        int count = _intervals.Length + (_scales ? 1 : 0);
        for (int i = 0; i < count; i++)
        {
            int index = i;
            int interval = i == _intervals.Length ? 12 : _intervals[i];
            int pitch = (_root + interval) % 12;
            string label = _board.Notes[pitch];
            if (i > 0)
            {
                var joint = new Grid { Width = !_scales ? 13 : dense ? 20 : 37, Margin = new Thickness(0, 0, 0, 24) };
                var line = new Rectangle { Height = 1 };
                line.SetResourceReference(Shape.FillProperty, "KnobEdgeBrush");
                joint.Children.Add(line);
                if (_scales)
                {
                    var tick = Text((interval - _intervals[i - 1]) switch { 1 => "½", 2 => "1", _ => "1½" }, 12);
                    tick.HorizontalAlignment = HorizontalAlignment.Center;
                    tick.SetResourceReference(TextBlock.BackgroundProperty, "SectionBrush");
                    joint.Children.Add(tick);
                }
                row.Children.Add(joint);
            }
            var b = ActionButton(label, () => Pick(Walk ? index : pitch), "Tone");
            var stack = new StackPanel();
            stack.Children.Add(Disc(label, size, pitch == _root, Walk ? _step == i : _spot == pitch, dense || label.Length > 2 ? 14 : 17));
            var degree = Text(interval == 12 ? "8" : _board.Degrees[pitch], 14, "MutedTextBrush");
            if (_board.Character?.Contains(pitch) == true) degree.Foreground = JamNeck.Amber;
            degree.Margin = new Thickness(0, 5, 0, 0);
            degree.HorizontalAlignment = HorizontalAlignment.Center;
            stack.Children.Add(degree);
            b.Content = stack;
            b.ToolTip = Walk ? $"Шаг {i + 1} · {label}" : $"Выделить {label} на грифе";
            if (_board.Triad != null && !_board.Triad.Pitches.Contains(pitch)) b.Opacity = .42;
            row.Children.Add(b);
        }
        return row;
    }

    private void BuildVariants()
    {
        Variants.Children.Clear();
        ListTitle.Text = _filter == 0 ? "Аппликатуры" : FilterNames[_filter];
        foreach (int i in Enumerable.Range(0, _variants.Length))
        {
            var v = _variants[i];
            string name = PositionName(v);
            var b = ActionButton($"{name}, вариант {i + 1}", () => { Stop(); _position = i; Render(); }, "Bare");
            b.Height = 76;
            b.Margin = new Thickness(1, 2, 1, 2);
            if (i == _position)
            {
                b.SetResourceReference(BackgroundProperty, "SubtleBrush");
                b.SetResourceReference(BorderBrushProperty, "KnobEdgeBrush");
            }
            var mini = new HarmonyBoard { Width = 60, Height = 66 };
            mini.Update(_board with { Highlight = -1 }, v, mini: true);
            var detail = new StackPanel { Width = 108, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            detail.Children.Add(Text(name, 15, i == _position ? "AccentBrush" : "TextBrush"));
            var kind = Text(v.Bars.Length > 0 ? "Баррэ" : v.Easy ? "Простая" : "Без баррэ", 13, "MutedTextBrush");
            kind.Margin = new Thickness(0, 4, 0, 0);
            detail.Children.Add(kind);
            b.Content = Row(mini, detail);
            Variants.Children.Add(b);
        }
        if (_variants.Length > 0)
            Dispatcher.InvokeAsync(() =>
            {
                if (Positions.IsVisible && _position < Variants.Children.Count)
                    ((Button)Variants.Children[_position]).BringIntoView();
            }, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void BuildTriads()
    {
        HarmonyBar.Children.Clear();
        if (!Harmonize) return;
        string[] roman = ["I", "II", "III", "IV", "V", "VI", "VII"];
        foreach (int i in Enumerable.Range(0, _triads.Length))
        {
            var triad = _triads[i];
            string name = _board.Notes[triad.Root] + (triad.Type == "Major" ? "" : triad.Type);
            var b = ActionButton($"{roman[i]}   {name}", () =>
            {
                Stop();
                _spot = -1;
                _selectedTriad = _selectedTriad == i ? -1 : i;
                Render();
            }, selected: _selectedTriad == i);
            b.MinWidth = 79;
            HarmonyBar.Children.Add(b);
        }
        if (_board.Triad is { } t)
            HarmonyBar.Children.Add(ActionButton("Аппликатуры →", () => _host.OpenHarmony(false, t.Root, Array.IndexOf(ChordLibrary.Types, t.Type))));
        else HarmonyBar.Children.Add(Text("   Выберите трезвучие", 14, "MutedTextBrush"));
    }
}
