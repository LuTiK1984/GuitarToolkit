using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using GuitarToolkit.Core.Jam;

namespace GuitarToolkit.UI;

public partial class JamView : TheoryView
{
    const string Prev = "M15 5l-7 7 7 7", Next = "M9 5l7 7-7 7", Plus = "M4 12h16M12 4v16", Minus = "M4 12h16";
    const string EditIcon = "M4 20l5-1L21 7l-4-4L5 15zM14 6l4 4M4 20h15", StackIcon = "M3 7l9-4 9 4-9 4zM3 12l9 4 9-4M3 17l9 4 9-4";
    const string Sliders = "M3 5h4m4 0h10M3 12h10m4 0h4M3 19h4m4 0h10M7 5a2 2 0 1 0 4 0 2 2 0 1 0-4 0M13 12a2 2 0 1 0 4 0 2 2 0 1 0-4 0M7 19a2 2 0 1 0 4 0 2 2 0 1 0-4 0";
    const string RepeatIcon = "M3 11V9a3 3 0 0 1 3-3h14m-4-4 4 4-4 4M21 13v2a3 3 0 0 1-3 3H4m4 4-4-4 4-4";
    static readonly string[] Sources = ["Виртуальная группа", "Табулатура", "Аудиозапись"];
    static readonly string[] ViewNames = ["Пульс", "Лента", "Круг", "Секции"];
    static readonly string[] ViewIcons = ["M4 16a9 9 0 1 1 16 0M12 12l5-4M7 19h10M4 12h2m12 0h2M12 4v2", "M3 5v14m6-16v18m6-18v18m6-16v14", "M21 12a9 9 0 1 1-18 0 9 9 0 1 1 18 0M12 3v3m0 12v3M3 12h3m12 0h3M14 12a2 2 0 1 1-4 0 2 2 0 1 1 4 0", "M3 5h8v6H3zM14 5h7v6h-7zM3 14h5v5H3zM11 14h10v5H11z"];
    JamChart chart = JamChart.Presets[0].Copy();
    JamMedia? media;
    JamPreferences Opt => Settings.JamOptions;
    JamStream? stream;
    JamStream? paused;
    int traceBar = -1;
    JamMove? selectedMove;
    readonly DispatcherTimer timer = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(25) };
    readonly JamDial dial = new();
    readonly ScaleTransform progress = new(0, 1);
    readonly Stack<JamChart> undo = new();
    StackPanel? header;
    int bar, cycle, generation;
    double phase;
    JamLesson lesson = new(null, null, [], "");
    JamScale scale = JamTheory.At("aeo", 9);
    JamMove[] moves = [];
    int BeatsAt(int i) => media?.Measures is { } score && i < score.Length ? score[i].Beats : chart.Beats;
    int Beats => BeatsAt(bar);
    JamChange[] changes = [new("Am", 0, 4)];
    int slot, traceSlot;
    (int Bar, int Slot) destination;
    JamChange Current => changes[slot];
    int ChoiceId => slot == 0 ? bar : -1 - (bar * 64 + slot);
    bool Tracing => traceBar == bar && traceSlot == slot;
    (int Bar, int Slot) Following => slot + 1 < changes.Length ? (bar, slot + 1) : !chart.Loop && bar == chart.End ? (bar, slot) : (chart.Next(bar), 0);
    string FollowingName => Following.Bar == bar ? changes[Following.Slot].Symbol :
        JamNotation.Read(chart.Bars[Following.Bar], BeatsAt(Following.Bar))[0].Symbol;
    string Part(int i) => i == bar ? Current.Symbol : chart.Bars[i];
    void SyncChord()
    {
        changes = JamNotation.Read(chart.Bars[bar], Beats);
        slot = Array.FindLastIndex(changes, c => c.Beat <= phase * Beats + 1e-8);
    }
    int pageStart => bar / 8 * 8;
    IEnumerable<int> PageBars => Enumerable.Range(pageStart, Math.Min(8, chart.Bars.Length - pageStart));

    public JamView()
    {
        InitializeComponent();
        timer.Tick += (_, _) => Advance();
        Neck.Pick += Note;
        SizeChanged += (_, _) => { if (IsVisible && Settings != null) Refresh(); };
        Stage.SizeChanged += (_, _) => { if (IsVisible && Settings != null) DrawStage(); };
        IsVisibleChanged += (_, _) => { if (!IsVisible) Leave(); };
        Unloaded += (_, _) => Leave();
    }

    protected override void Setup()
    {
        Settings.JamOptions ??= new();
        Opt.Favorites ??= [];
        Opt.View = Math.Clamp(Opt.View, 0, 3);
        Opt.Count = Math.Clamp(Opt.Count, 0, 2);
        Neck.Options = Opt;
    }

    public override void ApplyTheme()
    {
        base.ApplyTheme();
        Backdrop.InvalidateVisual();
        if (IsVisible && Settings != null) Refresh();
    }

    void Leave() { Pause(); loading?.Cancel(); header = null; }
    void Pause()
    {
        if (stream == null) return;
        timer.Stop();
        Audio.StopPlayback();
        paused = stream;
        stream = null;
        CountPanel.Visibility = Visibility.Collapsed;
        if (IsVisible) Footer();
    }
    void Play()
    {
        if (stream != null) { Pause(); return; }
        if (!Audio.OutputAvailable) { Notice("Аудиовыход недоступен"); return; }
        Stop();
        generation = Audio.OutputGeneration;
        // Keep the original stream across a pause, including voices, count-in,
        // tempo automation, transposition and the solo/band cycle.
        stream = paused ?? new JamStream(chart, media, bar, phase, bar == chart.Start && phase == 0 ? Opt.Count : 0);
        paused = null;
        Audio.PlayStream(stream);
        timer.Start();
        Footer();
    }
    void Advance()
    {
        if (stream == null) return;
        if (!Audio.OutputAvailable || generation != Audio.OutputGeneration) { Pause(); Notice("Проверь аудиовыход"); return; }
        if (stream.Finished) { Go(chart.Start, false); return; }
        var pos = stream.Position;
        CountPanel.Visibility = Show(pos.Count > 0);
        if (pos.Count > 0)
        {
            CountText.Text = (pos.Count * Beats - (int)(pos.Fraction * Beats)).ToString();
            return;
        }
        bool redraw = bar != pos.Bar || cycle != pos.Cycles || pos.Fraction * Beats >= Current.End;
        phase = pos.Fraction; bar = pos.Bar;
        if (cycle != pos.Cycles)
        {
            if (chart.Coach == 4)
            {
                ClearNote();
                int shift = (pos.Cycles - cycle) % 12 * 7;
                chart.Transpose(JamChord.Names[(JamChord.Parse(chart.Key)!.Root + shift) % 12] + (chart.Key.EndsWith('m') ? "m" : ""));
            }
            cycle = pos.Cycles;
            chart.Tempo = stream.Tempo;
        }
        if (redraw)
        {
            SyncChord();
            Neck.FocusNote = -1;
            DrawStage(); DrawStrip(); DrawGuide();
            if (chart.Coach == 4 || media?.Measures != null) Toolbar();
            if (chart.Coach == 2 || media?.Measures != null) Footer();
        }
        Pulse();
    }
    void Pulse()
    {
        if (Neck.Arrival && phase * Beats >= Current.Beat + 1)
        {
            Neck.Highlight(null);
        }
        progress.ScaleX = phase;
        dial.Update(phase);
        BeatName.Text = chart.Coach switch
        {
            1 => ((long)cycle * chart.Length + chart.Offset(bar)) / 4 % 2 == 1 ? "Играешь один" : "Играет группа",
            3 => "Энергия " + Math.Min(100, 45 + cycle * 7) + "%",
            _ => (cycle == 0 ? "" : $"Круг {cycle + 1}  ·  ") + $"Доля {1 + (int)(phase * Beats)} / {Beats}"
        };
    }
    void Go(int index, bool? resume = null)
    {
        bool play = resume ?? stream != null;
        Pause();
        paused = null;
        bar = Math.Clamp(index, 0, chart.Bars.Length - 1);
        bool outside = !chart.Contains(bar);
        if (outside) chart.Loop = false;
        if (outside || resume == false) ClearNote();
        Neck.FocusNote = -1;
        phase = 0; cycle = 0; SyncChord(); Refresh();
        if (play) Play();
    }
    void Change(Action change, bool rewind = false)
    {
        bool play = stream != null;
        Pause(); paused = null; change();
        if (rewind || !chart.Contains(bar)) { bar = chart.Start; phase = 0; }
        cycle = 0; ClearNote(); SyncChord(); Refresh();
        if (play) Play();
    }
    void Jump(int delta) => Go(chart.AtOffset(chart.Offset(bar) + delta));
    void Note(int n)
    {
        bool reset = Neck.FocusNote == n;
        ClearNote();
        if (!reset) Neck.FocusNote = n;
        DrawGuide();
    }
    void ClearNote()
    {
        traceBar = -1;
        selectedMove = null;
        Neck.FocusNote = -1;
        Neck.Highlight(null);
    }
    protected override bool Shortcut(Key key)
    {
        if (key >= Key.D1 && key <= Key.D4) { SetView(key - Key.D1); return true; }
        switch (key)
        {
            case Key.Space: case Key.P: Play(); break;
            case Key.Left: Jump(-1); break;
            case Key.Right: Jump(1); break;
            case Key.H: Opt.Learn = true; DrawGuide(); Explain(); break;
            case Key.Escape: ClearNote(); DrawGuide(); break;
            default: return false;
        }
        return true;
    }
    protected override void Refresh()
    {
        if (Settings == null || !IsVisible) return;
        SyncChord();
        Neck.Visibility = Guide.Visibility = Show(!Zoom);
        Neck.Height = Math.Clamp(ActualHeight * .32, 161, 330);
        if (header != null) Header(header);
        Toolbar(); DrawStage(); DrawStrip(); DrawGuide(); Footer(); Pulse();
    }
    static void Place(Grid grid, UIElement child, HorizontalAlignment align)
    {
        if (child is FrameworkElement element) { element.HorizontalAlignment = align; element.VerticalAlignment = VerticalAlignment.Center; }
        grid.Children.Add(child);
    }
    static void Three(Grid grid, UIElement left, UIElement center, UIElement right)
    {
        grid.Children.Clear();
        Place(grid, left, HorizontalAlignment.Left);
        Place(grid, center, HorizontalAlignment.Center);
        Place(grid, right, HorizontalAlignment.Right);
    }
    Button Picker(string name, Action<Button> choose, string? icon = null, double max = 280)
    {
        var b = Btn(name, choose);
        var label = Txt(name); label.MaxWidth = max; label.TextTrimming = TextTrimming.CharacterEllipsis;
        var row = Row(label, Txt("  "), Glyph(Down, size: 11, color: Dim));
        if (icon != null) { row.Children.Insert(0, Txt("  ")); row.Children.Insert(0, Glyph(icon, size: 17)); }
        b.Content = row;
        return b;
    }
    internal void Header(StackPanel panel)
    {
        header = panel;
        panel.Children.Clear();
        panel.Children.Add(Picker(Sources[(int)chart.Source], SourceMenu, StackIcon));
        panel.Children.Add(Btn("Библиотека", OpenLibrary, icon: "M4 4v16m5-16v16m4-15 3-1 5 15-3 1z"));
        panel.Children.Add(Symbol("Сохранить пресет", "M5 4h14v17l-7-5-7 5zM9 10h6m-3-3v6", _ => SaveMenu()));
    }
    void SetView(int i) { Opt.View = i; Refresh(); }
    void Toolbar()
    {
        var label = Txt(chart.Name, ActualWidth < 1190 ? 19 : 24);
        label.FontWeight = FontWeights.Bold; label.MaxWidth = Math.Clamp(ActualWidth * .155, 140, 320); label.TextTrimming = TextTrimming.CharacterEllipsis;
        var title = Btn(chart.Name, OpenLibrary);
        title.Content = Row(label, Txt("  "), Glyph(Down, size: 12));
        var star = Symbol("Избранное", Star, _ => Favorite(chart), Opt.Favorites.Contains(chart.Name));
        var key = Picker(chart.Key, KeyMenu, "M9 17V6l10-2v11M9 17a3 2.5 0 1 1-6 0 3 2.5 0 1 1 6 0ZM19 15a3 2.5 0 1 1-6 0 3 2.5 0 1 1 6 0Z");
        var genre = chart.Source == JamSource.Band ? Picker(JamChart.Genres[chart.Genre], GenreMenu) : Btn("Открыть файл", _ => Browse(chart.Source));
        var meter = Picker(chart.Meter, MeterMenu);
        if (media?.Measures != null) { meter = Btn($"{Beats}/{Math.Round(4 * Beats / media.Measures[bar].Quarters)}", _ => Notice("Размер из партитуры")); }
        var tools = Row();
        if (undo.Count > 0) tools.Children.Add(Symbol("Отменить", "M3 11l5-5M3 11l5 5M3 11h11a6 6 0 0 1 6 6v1", _ => Change(() => chart = undo.Pop(), true)));
        if (chart.Source == JamSource.Band)
        {
            tools.Children.Add(Btn("Удиви меня", _ => Surprise(), true, Shuffle));
            tools.Children.Add(Symbol("Что оставить", "M5 10h14v11H5zM8 10V7a4 4 0 0 1 8 0v3M12 14v3", _ => Locks(), Opt.Locks != 0));
        }
        tools.Children.Add(Symbol("Структура джема", EditIcon, _ => Editor()));
        Three(Tools, Row(title, star), Row(key, genre, meter), tools);
        Views.Children.Clear();
        for (int i = 0; i < 4; i++)
        {
            int v = i;
            var b = Symbol(ViewNames[v], ViewIcons[v], _ => SetView(v));
            if (v == Opt.View) b.SetResourceReference(BackgroundProperty, "KeyBrush");
            Views.Children.Add(b);
        }
    }
    void Footer()
    {
        var loop = Picker(!chart.Loop ? "Без повтора" : chart.Start == 0 && chart.End == chart.Bars.Length - 1 ? "Весь джем" : $"Такты {chart.Start + 1}{(chart.Start > chart.End ? " → " : "–")}{chart.End + 1}", _ => LoopMenu(), RepeatIcon);
        var coach = Btn("Тренер", _ => CoachMenu(), chart.Coach != 0, "M3 18l7-8 4 4 7-10m-6 0h6v6M3 21h18");
        var play = Symbol(stream == null ? "Играть" : "Пауза", Triangle, _ => Play());
        var disk = new Border { Width = 54, Height = 54, CornerRadius = new(27), Child = Glyph(stream == null ? Triangle : "M6 4h3v16H6zM15 4h3v16h-3z", true, 20, "DarkBrush") };
        disk.SetResourceReference(BackgroundProperty, Accent); play.Width = 62; play.Content = disk;
        var transport = Row(Symbol("Отсчёт", "M4 20 9 4h5l5 16zM11 16l8-12M6 16h11", b => Choose(b, ["Без отсчёта", "Один такт", "Два такта"], Opt.Count, i => Opt.Count = i), Opt.Count != 0),
            Symbol("Предыдущий такт", Prev, _ => Jump(-1)), play, Symbol("Следующий такт", Next, _ => Jump(1)), Symbol("В начало", "M5 5h14v14H5Z", _ => Go(chart.Start, false)));
        var tempo = Btn("Темп", _ => TempoMenu());
        var bpm = Txt(Math.Round(chart.Tempo * (media?.Measures?[bar].TempoRatio ?? 1)).ToString(), 19);
        bpm.FontWeight = FontWeights.Bold; bpm.HorizontalAlignment = HorizontalAlignment.Center;
        tempo.Content = new StackPanel { Children = { bpm, Txt("BPM", 11, Dim) } };
        Three(Transport, Row(loop, coach), transport, Row(Symbol("Медленнее", Minus, _ => Tempo(chart.Tempo - 1)), tempo,
            Symbol("Быстрее", Plus, _ => Tempo(chart.Tempo + 1)), Btn("Микшер", _ => Mixer(), icon: "M5 3v10m0 4v4M3 13h4v4H3zM12 3v4m0 4v10m-2-14h4v4h-4zM19 3v8m0 4v6m-2-10h4v4h-4z")));
    }
}
