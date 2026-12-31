using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using GuitarToolkit.Core.Models;

namespace GuitarToolkit.UI;

public partial class TabPlayerView
{
    private const string OpenPath = "M2 18V5h7l3 3h8v3M2 19l3-8h17l-3 8z";
    private const string Books = "M4 4v16m5-16v16m4-15 3-1 5 15-3 1z";
    private const string Mixer = "M5 3v10m0 4v4M3 13h4v4H3zM12 3v4m0 4v10m-2-14h4v4h-4zM19 3v8m0 4v6m-2-10h4v4h-4z";
    private const string RepeatIcon = "M3 11V9a3 3 0 0 1 3-3h14m-4-4 4 4-4 4M21 13v2a3 3 0 0 1-3 3H4m4 4-4-4 4-4";
    private const string Flag = "M5 21V4q4-3 8 0t7 0v10q-3 3-7 0t-8 0";
    private const string Metro = "M4 20 9 4h6l4 16ZM8 15h8M12 15l8-10";
    private const string Trainer = "M3 18l7-8 4 4 7-10m-6 0h6v6M3 21h18";
    private const string Prev = "M15 5l-7 7 7 7";
    private const string Next = "M9 5l7 7-7 7";
    private Button? _play, _loopButton, _coach, _metro, _where;
    private readonly TextBlock _clock = Txt("", 13, Dim), _bpm = Txt("", 12, Dim), _guide = Txt("", 13, Dim);
    private readonly TextBlock _percent = Txt("", 17);
    private readonly List<(int Index, Button Button)> _sections = [];
    private static readonly string[] Pitches = ["C", "C♯", "D", "D♯", "E", "F", "F♯", "G", "G♯", "A", "A♯", "B"];
    internal static string Pitch(double midi) => Pitches[((int)midi % 12 + 12) % 12];
    private string TrackName(int i) => string.IsNullOrWhiteSpace(_score!.Tracks[i].Name) ? $"Дорожка {i + 1}" : _score.Tracks[i].Name;
    private string Tuning => string.Join(" ", Current.Staves[0].Tuning.Reverse().Select(n => Pitch(n + _shift)));
    private string Title => string.IsNullOrWhiteSpace(_score?.Title) ? Path.GetFileNameWithoutExtension(_file) : _score.Title;
    private static string RangeLabel(int a, int b) => a == b ? $"Такт {a + 1}" : $"Такты {a + 1}–{b + 1}";

    internal void Header(StackPanel panel)
    {
        panel.Children.Clear();
        panel.Children.Add(Btn("Открыть", _ => Open(), icon: OpenPath));
        panel.Children.Add(Btn("Библиотека", OpenLibrary, icon: Books));
    }

    private static void Layout(Grid grid, FrameworkElement left, FrameworkElement center, FrameworkElement right)
    {
        grid.Children.Clear();
        grid.ColumnDefinitions.Clear();
        grid.ColumnDefinitions.Add(new());
        grid.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new());
        left.HorizontalAlignment = HorizontalAlignment.Left;
        right.HorizontalAlignment = HorizontalAlignment.Right;
        Grid.SetColumn(center, 1); Grid.SetColumn(right, 2);
        grid.Children.Add(left); grid.Children.Add(center); grid.Children.Add(right);
    }

    protected override void Refresh()
    {
        if (Host == null) return;
        bool ready = Count > 0;
        Tools.Visibility = Timeline.Visibility = Show(ready && !Zoom);
        Nav.Visibility = Transport.Visibility = TabScrollViewer.Visibility = Show(ready);
        Empty.Visibility = Show(!ready);
        Neck.Visibility = Show(ready && _practice);
        if (ready) Neck.SetTrack(Current);
        if (!ready)
        {
            Empty.Children.Clear();
            var emblem = Glyph("M3 6h18M3 12h18M3 18h18M7 4v4m10 2v4M10 16v4", size: 52);
            emblem.HorizontalAlignment = HorizontalAlignment.Center;
            Empty.Children.Add(emblem);
            var heading = Txt("Открой партию", 34);
            heading.FontWeight = FontWeights.Bold;
            heading.HorizontalAlignment = HorizontalAlignment.Center;
            heading.Margin = new Thickness(0, 20, 0, 9);
            Empty.Children.Add(heading);
            Empty.Children.Add(Txt("Перетащи сюда Guitar Pro или MusicXML", 16, Dim));
            var buttons = Row(Btn("Открыть файл", _ => Open(), true, OpenPath), Btn("Библиотека", OpenLibrary, icon: Books));
            buttons.Margin = new Thickness(0, 28, 0, 15);
            buttons.HorizontalAlignment = HorizontalAlignment.Center;
            Empty.Children.Add(buttons);
            Empty.Children.Add(Btn("Попробовать на примере", _ => LoadTab(""), icon: Triangle));
            return;
        }
        var title = Txt(Title, 24);
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        title.MaxWidth = Math.Clamp((ActualWidth - 420) / 2, 155, 520);
        title.ToolTip = Title;
        title.FontWeight = FontWeights.Bold;
        var meta = _score!.MasterBars[0];
        var info = Btn("Строй и минусовка", TuningMenu);
        info.Content = Row(Txt($"{meta.TimeSignatureNumerator}/{meta.TimeSignatureDenominator}   ·   {_score.Tempo:0} BPM   ·   {Tuning}  ", 13, Dim), Glyph(Down, size: 11));
        info.MinHeight = 26;
        info.HorizontalAlignment = HorizontalAlignment.Left;
        info.Padding = new Thickness(0, 2, 4, 0);
        var name = Row(new StackPanel { Children = { title, info } });
        if (_file.Length > 0) name.Children.Add(Symbol("Избранное", Star, _ => Favorite(), Settings.FavoriteTabFilePaths.Any(p => Same(p, _file))));
        var picker = Btn("Дорожка", Tracks);
        var track = Txt(TrackName(_index) + (_other >= 0 && !_practice ? " + " + TrackName(_other) : ""));
        track.MaxWidth = Math.Clamp((ActualWidth - 600) / 2, 105, 390);
        track.TextTrimming = TextTrimming.CharacterEllipsis;
        picker.Content = Row(Glyph("M3 7l9-4 9 4-9 4zM3 12l9 4 9-4M3 17l9 4 9-4", size: 17), Txt("   "), track, Txt("  "), Glyph(Down, size: 12));
        Layout(Tools, name, Segments(["Партия", "Практика"], _practice ? 1 : 0, i => { _practice = i == 1; Refresh(); QueueRender(); },
            ["M4 6h16M4 12h16M4 18h16M7 4v4m9 2v4M10 16v4", "M2 5h20v14H2zM7 5v14m6-14v14m5-14v14M2 12h20"]),
            Row(picker, Symbol("Микшер", Mixer, MixMenu)));
        BuildSections();
        if (_play == null) BuildTransport();
        UpdateTransport();
    }

    private void BuildTransport()
    {
        _where = Btn("", _ => SeekMenu());
        _guide.TextTrimming = TextTrimming.CharacterEllipsis;
        _guide.MaxWidth = 350;
        Layout(Nav, Row(Symbol("Назад на строку", Prev, _ => Jump(_bar - PageSize)), _where, Symbol("Вперёд на строку", Next, _ => Jump(_bar + PageSize))),
            _guide, Row(_clock, Symbol("Действия с фрагментом · R", "M3 12h1m7 0h1m7 0h1", _ => ContextMenuFor(_bar))));
        _play = Btn("Пуск / пауза", _ => Toggle());
        _play.Template = new ControlTemplate(typeof(Button))
        {
            VisualTree = PlayTemplate()
        };
        _play.Width = _play.Height = 56;
        _play.ToolTip = "Пуск / пауза · Пробел";
        _loopButton = Btn("", _ => ToggleLoop());
        _metro = Symbol("Метроном и отсчёт", Metro, MetronomeMenu);
        _coach = Btn("Тренер", TrainingMenu, icon: Trainer);
        var tempo = Btn("Скорость", _ => SpeedMenu());
        _percent.HorizontalAlignment = _bpm.HorizontalAlignment = HorizontalAlignment.Center;
        tempo.Content = new StackPanel { Children = { _percent, _bpm } };
        Layout(Transport, Row(_loopButton, Symbol("Границы и закладка", Down, _ => RangeMenu()), Symbol("Фрагменты", Flag, Bookmarks), _metro),
            Row(Symbol("Такт назад", Prev, _ => Jump(_bar - 1)), _play, Symbol("Такт вперёд", Next, _ => Jump(_bar + 1))),
            Row(Symbol("Стоп", "M5 5h14v14H5Z", _ => ResetPlayback(), true), Symbol("Медленнее", "M4 12h16", _ => Speed(_speed - 5)), tempo,
            Symbol("Быстрее", "M5 12h14M12 5v14", _ => Speed(_speed + 5)), _coach));
    }

    private static FrameworkElementFactory PlayTemplate()
    {
        var b = new FrameworkElementFactory(typeof(Border));
        b.SetResourceReference(Border.BackgroundProperty, Accent);
        b.SetValue(Border.CornerRadiusProperty, new CornerRadius(30));
        var c = new FrameworkElementFactory(typeof(ContentPresenter));
        c.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        c.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        b.AppendChild(c);
        return b;
    }

    private int PageSize => Settings.TabBarsPerRow > 0 ? Settings.TabBarsPerRow : 4;
    private static void Active(Button button, bool yes)
    {
        if (yes) button.SetResourceReference(BackgroundProperty, "KeyBrush");
        else button.ClearValue(BackgroundProperty);
    }

    private void UpdateTransport()
    {
        if (_play == null || Count == 0) return;
        _where!.Content = $"Такт   {_bar + 1} / {Count}";
        _where.ToolTip = "Перейти к такту";
        _play.Content = Glyph(Running || Counting ? "M6 4h3v16H6zM15 4h3v16h-3z" : Triangle, true, 21, "DarkBrush");
        _loopButton!.Content = Row(Glyph(RepeatIcon, size: 17), Txt("  " + (_loop is { } l ? RangeLabel(l.A, l.B) : "Петля A–B")));
        Active(_loopButton, _loop != null);
        Active(_metro!, Settings.TabMetronome || Settings.TabCountIn > 0);
        Active(_coach!, _training.Mode != PracticeMode.Off);
        _guide.Text = Counting ? $"Вступление  ·  {_beats}" : _training.Mode switch
        {
            PracticeMode.Alternate => _training.MyTurn ? "Твоя очередь" : "Вместе с партией",
            PracticeMode.Accelerate => $"+{_training.Step}%   ·   повтор {_training.Repeats % _training.Every + 1} / {_training.Every}",
            _ => Recording ? Path.GetFileName(_backing) : _practice ? "Сейчас   ·   пунктиром следующая нота" : "Потяни по тактам для повтора"
        };
        _percent.Text = $"{_speed}%";
        _bpm.Text = $"{(_tempo > 0 ? _tempo : _score!.Tempo) * _speed / 100:0} BPM";
    }

    private void BuildSections()
    {
        _sections.Clear();
        Sections.Children.Clear();
        Sections.ColumnDefinitions.Clear();
        var starts = Enumerable.Range(0, Count).Where(i => i == 0 || _score!.MasterBars[i].Section != null).ToArray();
        if (starts.Length == 1 && Count > 8) starts = Enumerable.Range(0, 4).Select(i => i * Count / 4).ToArray();
        for (int k = 0; k < starts.Length; k++)
        {
            int i = starts[k], end = k + 1 < starts.Length ? starts[k + 1] : Count;
            string label = _score!.MasterBars[i].Section?.Text ?? RangeLabel(i, end - 1);
            var marks = Marks.Where(m => m.From >= i && m.From < end).ToArray();
            if (marks.Length > 0) label = (marks.All(m => m.Done) ? "✓  " : "⚑  ") + label;
            var text = Txt(label, 13, Dim);
            text.TextTrimming = TextTrimming.CharacterEllipsis;
            var b = Btn(label, _ => Jump(i));
            b.Content = text; b.ToolTip = marks.Length == 0 ? label : label + "\n" + string.Join("\n", marks.Select(m => m.Name)); b.Padding = new Thickness(3, 0, 3, 2); b.MinHeight = 26;
            Sections.ColumnDefinitions.Add(new() { Width = new GridLength(end - i, GridUnitType.Star) });
            Grid.SetColumn(b, k);
            Sections.Children.Add(b);
            _sections.Add((i, b));
        }
        UpdateSection();
    }

    private void UpdateSection()
    {
        var current = _sections.LastOrDefault(s => s.Index <= _bar).Button;
        foreach (var (_, b) in _sections)
            ((TextBlock)b.Content).SetResourceReference(ForegroundProperty, b == current ? Accent : Dim);
    }
}
