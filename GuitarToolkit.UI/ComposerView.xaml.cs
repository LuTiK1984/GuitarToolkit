using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using GuitarToolkit.Core.Models;
using GuitarToolkit.Core.Services;
using GuitarToolkit.Core.DSP;

namespace GuitarToolkit.UI;

public partial class ComposerView : TheoryView
{
    public int Page { get; set; }
    internal ComposerSession Session = null!;
    private ComposerScore Score => Session.Score;
    private List<ScoreBar> Bars => Score.Bars;
    private int Index { get => Session.Index; set => Session.Index = value; }
    private int First { get => Session.First; set => Session.First = value; }
    private int Selected { get => Session.Note; set => Session.Note = value; }
    private int VisibleCount => Math.Min(Bars.Count, Surface.ActualWidth >= 1200 ? 6 : 4);
    private ScoreBar Bar => Bars[Index];
    private List<ScoreNote> Notes => Bar.Notes;
    private ScoreNote? Current => Notes.ElementAtOrDefault(Selected);
    private bool Alternative, Record;
    private int octave = 3, duration = 2;
    private ScorePart mix;
    private readonly string[] views = ["Голоса", "Созвездие", "Контур"];
    private readonly string[] alternate = ["Аппликатуры", "", "Табы"];
    private static readonly string[] roots = ProgressionBuilder.AllRoots.Select(n => n.Replace("#", "♯")).ToArray();
    private static readonly string[] modes = ["Мажор", "Минор", "Гарм. минор", "Мел. минор", "Дорийский", "Миксолидийский", "Фригийский", "Лидийский", "Локрийский", "Блюзовый мажор", "Пентатоника"];
    private static readonly string[] styles = ["Рок", "Метал", "Поп", "Эмбиент", "Блюз"];
    private static readonly string[] moods = ["Тёмное", "Эпичное", "Светлое", "Спокойное", "Напряжённое"];
    private const string Spark = "M10 3Q10 12 2 13Q10 13 10 22Q11 13 19 13Q11 12 10 3ZM19 2v6m-3-3h6";
    private const string Plus = "M4 12h16M12 4v16", Minus = "M4 12h16", Prev = "M15 5l-7 7 7 7", Next = "M9 5l7 7-7 7";
    private const string Bin = "M4 6h16M6 6l1 15h10l1-15M10 6V3h4v3M10 10v7m4-7v7";
    private const string Duplicate = "M9 8h11v13H9zM5 16H3V3h11v2";
    private const string Lock = "M5 10h14v11H5zM8 10V7a4 4 0 0 1 8 0v3M12 14v3";
    private const string Unlock = "M5 10h14v11H5zM8 10V7a4 4 0 0 1 8 0M12 14v3";
    private const string Sliders = "M3 5h4m4 0h10M3 12h10m4 0h4M3 19h4m4 0h10M7 5a2 2 0 1 0 4 0 2 2 0 1 0-4 0M13 12a2 2 0 1 0 4 0 2 2 0 1 0-4 0M7 19a2 2 0 1 0 4 0 2 2 0 1 0-4 0";
    private const string Wave = "M2 7c7-8 13 9 20 1M2 12c7-8 13 9 20 1M2 17c7-8 13 9 20 1";
    private const string Sheet = "M3 5h18M3 12h18M3 19h18M8 4v16m8-16v16";
    private const string Music = "M9 17V6l10-2v11M9 17a3 2.5 0 1 1-6 0 3 2.5 0 1 1 6 0Zm10-2a3 2.5 0 1 1-6 0 3 2.5 0 1 1 6 0Z";
    private const string UndoPath = "M3 10h11a6 6 0 0 1 0 12h-2M9 4l-6 6 6 6";
    private const string RedoPath = "M21 10H10a6 6 0 0 0 0 12h2M15 4l6 6-6 6";
    private const string Base = "AppBackgroundBrush";
    private string BarName(int i) => Score.Symbols(i);
    private string Degree(int i) => Bars[i].Symbols == null ? Bars[i].Roman :
        string.Join(" ", Score.Changes(i).Select(c => Core.Jam.JamChord.Parse(c.Symbol) is { } chord
            ? Core.Jam.JamTheory.Roman(Core.Jam.JamChord.Parse(Score.Tonic + (ProgressionBuilder.AllModes[Score.Mode].Scale.Contains(4) ? "" : "m"))!, chord) : "—"));
    private int[] Pitches(int i) => Score.Changes(i).SelectMany(c => Core.Jam.JamChord.Parse(c.Symbol) is { } chord
        ? chord.Intervals.Select(d => (chord.Root + d) % 12) : Enumerable.Empty<int>()).Distinct().ToArray();
    private static string PitchName(int midi) => roots[midi % 12] + (midi / 12 - 1);
    private Brush Paint(string key, double opacity = 1) => new SolidColorBrush(ThemeManager.GetColor(key)) { Opacity = opacity };

    public ComposerView()
    {
        InitializeComponent();
        Surface.SizeChanged += (_, _) => { if (IsVisible && Session != null) Refresh(); };
        IsVisibleChanged += (_, _) =>
        {
            if (!IsVisible) { cancelDrag?.Invoke(); _controller?.Cancel(); Halt(); }
            else if (Session != null) EnsureModel();
        };
        Loaded += (_, _) => { if (IsVisible) EnsureModel(); };
        Unloaded += (_, _) => { Halt(); _controller?.Release(); };
    }

    protected override void Setup()
    {
        Surface.AllowDrop = true;
        Surface.DragOver += TrackDrop;
        Surface.Drop += DropBar;
        Surface.DragLeave += (_, _) => ClearTarget();
        InitAudio();
    }

    internal void Header(StackPanel panel)
    {
        panel.Children.Clear();
        string[] labels = ["Прогрессии", "Идеи", "Мелодии"];
        string[] icons = ["M3 7h17l-4-4M21 17H4l4 4", Spark, Music];
        foreach (int i in Enumerable.Range(0, 3).Where(i => i != Page))
        {
            var b = Btn(labels[i], _ => Host.ShowComposer(i), icon: icons[i]);
            b.Padding = new Thickness(9, 4, 9, 4);
            panel.Children.Add(b);
        }
        var input = Btn("Ввод аккордов", _ =>
        {
            _controller?.Cancel(); Halt(); BuildTransport();
            Host.HarmonyInput.OpenSession(Session, refresh: Refresh);
        }, icon: global::GuitarToolkit.UI.ProgressionEditor.Pencil);
        input.ToolTip = "Ввести с клавиатуры или собрать на круге квинт";
        panel.Children.Insert(0, input);
        panel.Children.Add(Symbol("Отменить · Ctrl+Z", UndoPath, _ => Restore(false)));
        panel.Children.Add(Symbol("Повторить · Ctrl+Y", RedoPath, _ => Restore(true)));
    }

    private void Restore(bool redo)
    {
        Halt(); Session.Restore(redo); Refresh();
    }

    private void Edit(Action change)
    {
        Halt(); Session.Remember(); change(); Refresh();
    }

    private void Select(int i, int note = 0)
    {
        Halt(); Index = i; Selected = note; Refresh(); Focus();
    }

    private void Move(int i, int j)
    {
        if (i == j || j < 0 || j >= Bars.Count) return;
        Edit(() => { var item = Bars[i]; Bars.RemoveAt(i); Bars.Insert(j, item); Index = j; Selected = 0; });
    }

    private static void Layout(Grid grid, UIElement left, UIElement center, UIElement right)
    {
        grid.Children.Clear();
        foreach (var (e, a) in new[] { (left, HorizontalAlignment.Left), (center, HorizontalAlignment.Center), (right, HorizontalAlignment.Right) })
        {
            if (e is FrameworkElement f) { f.HorizontalAlignment = a; f.VerticalAlignment = VerticalAlignment.Center; }
            grid.Children.Add(e);
        }
    }

    private Button Pick(string label, Action<Button> action, string? icon = null)
    {
        var b = Btn(label, action);
        var r = Row();
        if (icon != null) r.Children.Add(Glyph(icon, size: 16));
        r.Children.Add(Txt("  " + label + "  ", 14));
        r.Children.Add(Glyph(Down, size: 10, color: Dim));
        b.Content = r;
        b.Padding = new Thickness(8, 4, 8, 4);
        return b;
    }

    private Button Primary(string text, Action<Button> action)
    {
        var b = Btn(text, action);
        b.Content = Row(Glyph(Spark, size: 18, color: Base), Txt("  " + text, 15, Base));
        b.SetResourceReference(BackgroundProperty, Accent);
        b.Height = 45;
        return b;
    }

    public override void ApplyTheme()
    {
        base.ApplyTheme();
        if (Session != null && IsVisible) Refresh();
    }

    protected override void Refresh()
    {
        if (Session == null || !IsVisible || Bars.Count == 0) return;
        Session.ConstrainSelection(VisibleCount);
        Tools.Visibility = Editor.Visibility = ContextBar.Visibility = Show(!Zoom);
        Layout(Tools,
            Row(Pick(roots[Score.Root] + " · " + modes[Score.Mode], KeyMenu, Music),
                Pick(Bars.Count + (Bars.Count == 1 ? " такт" : Bars.Count <= 4 ? " такта" : " тактов"), LengthMenu)),
            Page == 1 ? Row(Glyph(Spark, size: 17), Txt("  Созвездие", 15)) : Segments([views[Page], alternate[Page]], Alternative ? 1 : 0, i => { Alternative = i == 1; Refresh(); }, [Wave, Sheet]),
            Row(Pick(ComposerScore.Meters[Score.Meter], b => Choices(b, ComposerScore.Meters, Score.Meter, i => { if (Score.FitsMeter(i)) Score.SetMeter(i); else Notice("Сначала измени длительности аккордов под новый размер."); })),
                Btn(Score.Tempo + " BPM", TempoMenu, icon: "M4 20L9 4h5l5 16zM11 16l8-12M6 16h11")));
        DrawSurface();
        Editor.Children.Clear();
        if (Page == 0) ProgressionEditor();
        if (Page == 1) IdeaEditor();
        if (Page == 2) MelodyEditor();
        BuildTransport();
    }

    private StackPanel Pager()
    {
        var pager = Row();
        if (VisibleCount == Bars.Count) return pager;
        pager.Children.Add(Symbol("Назад", Prev, _ => Select(Math.Max(0, First - VisibleCount))));
        pager.Children.Add(Txt($"{First + 1}–{First + VisibleCount} из {Bars.Count}", 13, Dim));
        pager.Children.Add(Symbol("Вперёд", Next, _ => Select(Math.Min(Bars.Count - 1, First + VisibleCount))));
        return pager;
    }

    private void ProgressionEditor()
    {
        var title = Row(Symbol("Сдвинуть влево", Prev, _ => Move(Index, Index - 1)), Txt($"Такт {Index + 1}"),
            Symbol("Сдвинуть вправо", Next, _ => Move(Index, Index + 1)),
            Txt("    " + BarName(Index) + "   ", 16, Accent), Txt(string.Join(" · ", Pitches(Index).Select(p => roots[p])), 14, Dim));
        Layout(ContextBar, Pager(), title, Row(Symbol("Дублировать", Duplicate, _ => Append(true)), Symbol("Удалить", Bin, _ =>
        {
            if (Bars.Count > 1) Edit(() => Bars.RemoveAt(Index)); else Notice("Оставьте хотя бы один такт");
        })));
        Editor.Height = 80;
        var grid = new UniformGrid { Rows = 1 };
        foreach (var step in Score.Palette)
        {
            var b = Btn(ComposerScore.Name(step), _ => Edit(() => Bars[Index] = Bar.WithDegree(step.Degree)));
            var s = new StackPanel();
            var name = Txt(ComposerScore.Name(step), 22, Bar.Symbols == null && Bar.Roman == step.Degree ? Accent : Ink);
            name.HorizontalAlignment = HorizontalAlignment.Center;
            s.Children.Add(name);
            var rn = Txt(step.Degree, 13, Dim); rn.HorizontalAlignment = HorizontalAlignment.Center; s.Children.Add(rn);
            b.Content = s; b.Height = 76; b.Margin = new Thickness(4);
            b.SetResourceReference(BackgroundProperty, Bar.Symbols == null && Bar.Roman == step.Degree ? "KeyBrush" : "PanelBrush");
            DragSource(b, step.Degree);
            grid.Children.Add(b);
        }
        grid.Children.Add(Btn("Такт", _ => Append(false), icon: Plus));
        Editor.Children.Add(grid);
    }

    private void Append(bool copy)
    {
        if (Bars.Count >= 16) { Notice("До 16 тактов"); return; }
        Edit(() =>
        {
            var item = copy ? Bar with { Notes = [.. Notes] } : Score.CreateBar(0);
            Index = copy ? Index + 1 : Bars.Count;
            Bars.Insert(Index, item); Selected = 0;
        });
    }
}
