using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using GuitarToolkit.Core.Jam;
using GuitarToolkit.Core.Models;
using GuitarToolkit.Core.Services;

namespace GuitarToolkit.UI;

public sealed class ProgressionEditor : TheoryView
{
    const string Prev = "M15 5l-7 7 7 7", Next = "M9 5l7 7-7 7", Plus = "M4 12h16M12 4v16";
    const string StackIcon = "M9 8h11v13H9zM5 16H3V3h11v2";
    internal const string Pencil = "M4 20l5-1L21 7l-4-4L4 15zM14 6l4 4M4 20h15";
    internal const string Wheel = "M21 12a9 9 0 1 1-18 0 9 9 0 1 1 18 0M12 3v3m0 12v3M3 12h3m12 0h3M14 12a2 2 0 1 1-4 0 2 2 0 1 1 4 0";
    sealed record SectionDraft(string Name, string Text);
    JamChart chart = null!;
    Func<int, int> beatsAt = null!;
    Action<string[], Dictionary<int, string>> apply = null!;
    int bar;
    ComposerScore? sketch;
    KeyChord[]? palette;
    string? selectedChord;
    string title = "";
    bool IsJam => sketch == null;
    SketchPage? owner;
    internal bool Editing => MenuVisible;
    protected override void OnMenuClosed() => Stop();

    static string PageName(SketchPage page) => page switch
    {
        SketchPage.Chords => "Аккорды", SketchPage.Melody => "Мелодии",
        SketchPage.Ideas => "Идеи", _ => "Прогрессии"
    };

    internal void OpenSession(ComposerSession session, string? selected = null, Action? refresh = null)
    {
        OpenScore(session.Score, session.Index, result =>
        {
            session.Remember();
            session.Score = result;
            session.ConstrainSelection(4);
            refresh?.Invoke();
        }, selected, caption: PageName(session.Page), page: session.Page);
    }

    public ProgressionEditor()
    {
        Content = new Grid();
        Focusable = false;
    }

    public override void ApplyTheme() { }

    void Panel(string title, double width = 365)
    {
        MenuAt(this, width, true);
        Items.Children.Add(Split(Txt(title, 19), Symbol("Закрыть", Close, _ => Dismiss())));
    }
    void Hint(string text)
    {
        var t = Txt(text, 14, Dim); t.TextWrapping = TextWrapping.Wrap; t.Margin = new(6, 7, 5, 7);
        Items.Children.Add(t);
    }
    TextBox Field(string text, int width = 0)
    {
        var t = new TextBox { Text = text, Padding = new(9, 7, 9, 7), Margin = new(3), FontSize = 14, VerticalContentAlignment = VerticalAlignment.Center };
        t.SetResourceReference(BackgroundProperty, "ControlBrush"); t.SetResourceReference(ForegroundProperty, Ink);
        t.SetResourceReference(BorderBrushProperty, "PanelBorderBrush"); t.SetResourceReference(TextBox.CaretBrushProperty, Ink);
        if (width > 0) t.Width = width;
        return t;
    }
    internal void OpenJam(JamChart source, int index, Func<int, int> beats,
        Action<string[], Dictionary<int, string>> save)
    {
        chart = source;
        bar = index;
        beatsAt = beats;
        apply = save;
        sketch = null;
        owner = null;
        palette = null;
        selectedChord = null;
        title = "Структура джема";
        var rows = chart.Sections.OrderBy(x => x.Key).ToArray();
        ShowText(rows.Select((s, i) =>
        {
            int end = i + 1 < rows.Length ? rows[i + 1].Key : chart.Bars.Length;
            return new SectionDraft(s.Value, Format(chart.Bars[s.Key..end]));
        }).ToList(), Array.FindLastIndex(rows, r => r.Key <= index));
    }

    static string Format(string[] bars) => bars.Any(b => b.Contains(' ')) ?
        JamNotation.Format(bars) : string.Join(' ', bars);

    internal void OpenScore(ComposerScore score, int index, Action<ComposerScore> save,
        string? selected = null, string caption = "Прогрессия эскиза", SketchPage? page = null)
    {
        owner = page;
        sketch = score.Copy();
        bar = Math.Clamp(index, 0, score.Bars.Count - 1);
        selectedChord = selected;
        chart = JamChart.FromSketch(sketch);
        beatsAt = _ => sketch.Beats;
        palette = sketch.Palette.Select(c => new KeyChord(ComposerScore.Pitch(c), c.ChordType,
            ComposerScore.Name(c), c.Degree, ComposerScore.Tones(c))).ToArray();
        title = caption + "   ·   " + chart.Key + "   ·   " + chart.Meter;
        apply = (bars, _) =>
        {
            var result = sketch.Copy();
            result.ReplaceHarmony(bars);
            save(result);
        };
        var drafts = new List<SectionDraft> { new("Эскиз", Format(chart.Bars)) };
        ShowText(drafts);
    }

    void ShowText(List<SectionDraft> drafts, int focus = 0)
    {
        Panel(title, Math.Min(790, ActualWidth - 38));
        var status = Txt("", 14, Mint);
        status.Margin = new(7, 7, 4, 6);
        status.TextWrapping = TextWrapping.Wrap;
        AutomationProperties.SetLiveSetting(status, System.Windows.Automation.AutomationLiveSetting.Polite);
        var fields = new List<TextBox>();
        var confirm = new CheckBox { Content = "Заменить с удалением последних тактов", Margin = new(8), Visibility = Visibility.Collapsed };
        confirm.SetResourceReference(ForegroundProperty, Ink);
        Button commit = null!;
        int target = focus;
        var copyPanel = new StackPanel { Visibility = Visibility.Collapsed };
        void Read(bool save = false, int? edit = null, SketchPage? destination = null)
        {
            var bars = new List<string>();
            var sections = new Dictionary<int, string>();
            int i = 0;
            void Error(string message)
            {
                status.SetResourceReference(ForegroundProperty, "WarnBrush");
                status.Text = message;
                confirm.Visibility = Visibility.Collapsed;
                commit.IsEnabled = false;
                if (save || edit != null) fields[Math.Min(i, fields.Count - 1)].Focus();
            }
            for (; i < drafts.Count; i++)
            {
                var row = drafts[i];
                var name = string.IsNullOrWhiteSpace(row.Name) ? $"Часть {i + 1}" : row.Name.Trim();
                try
                {
                    string input = edit == i && string.IsNullOrWhiteSpace(row.Text) ? chart.Key : row.Text;
                    var parsed = JamNotation.Parse(input, beatsAt, bars.Count, bars.LastOrDefault());
                    if (edit == i)
                    {
                        Builder(drafts, i, bars.Count, parsed.ToList(), Math.Clamp(bar - bars.Count, 0, parsed.Length - 1));
                        return;
                    }
                    sections[bars.Count] = name;
                    bars.AddRange(parsed);
                }
                catch (FormatException e) { Error($"{name}. {e.Message}"); return; }
            }
            if (chart.Source != JamSource.Band && bars.Count != chart.Bars.Length)
            {
                Error($"В файле {chart.Bars.Length} тактов, в редакторе {bars.Count}. Длина должна совпасть.");
                return;
            }
            if (IsJam && destination != null && bars.Count > 16)
            {
                status.SetResourceReference(ForegroundProperty, "WarnBrush");
                status.Text = "В эскиз можно скопировать до 16 тактов. Для длинного джема используй «Применить».";
                return;
            }
            if (!IsJam && bars.Count > 16) { Error($"В эскизе максимум 16 тактов. Сейчас {bars.Count}."); return; }
            bool shorten = sketch != null && bars.Count < sketch.Bars.Count;
            confirm.Visibility = Show(shorten);
            if (shorten)
            {
                var removed = sketch!.Bars.Skip(bars.Count);
                confirm.Content = $"Удалить тактов с конца — {sketch.Bars.Count - bars.Count}   ·   нот — {removed.Sum(b => b.Notes.Count)}   ·   замков — {removed.Count(b => b.Locked)}";
            }
            commit.IsEnabled = !shorten || confirm.IsChecked == true;
            status.SetResourceReference(ForegroundProperty, Mint);
            status.Text = $"Тактов — {bars.Count}    ·    " + string.Join("   |   ", bars.Take(8)) + (bars.Count > 8 ? "   …" : "");
            if (!save || destination == null && !commit.IsEnabled) return;
            Stop();
            Dismiss();
            if (destination is { } page)
            {
                var copy = sketch?.Copy() ?? ScoreForJam();
                copy.ReplaceHarmony(bars);
                Host.Transfer(copy, page);
                return;
            }
            apply(bars.ToArray(), sections);
        }

        commit = Btn("Применить", _ => Read(save: true), true);

        ComposerScore ScoreForJam()
        {
            var key = JamChord.Parse(chart.Key)!;
            int mode = chart.SourceMode == null ? -1 : Array.FindIndex(ProgressionBuilder.AllModes,
                m => m.Scale.SequenceEqual(JamTheory.At(chart.SourceMode, 0).Pitches));
            return new ComposerScore
            {
                Meter = Array.IndexOf(ComposerScore.Meters, chart.Meter),
                Tempo = Math.Clamp(chart.Tempo, 35, 260),
                Root = key.Root, Mode = mode >= 0 ? mode : key.Minor ? 1 : 0
            };
        }

        void Insert(string value, bool replace = false)
        {
            var t = fields[target];
            t.Focus();
            if (replace) t.SelectAll();
            int pos = t.SelectionStart;
            int end = pos + t.SelectionLength;
            if (pos > 0 && !char.IsWhiteSpace(t.Text[pos - 1]) && t.Text[pos - 1] != '|') value = " " + value;
            if (end < t.Text.Length && !char.IsWhiteSpace(t.Text[end]) && t.Text[end] != '|') value += " ";
            t.SelectedText = value;
            t.Select(pos + value.Length, 0);
        }

        var help = new StackPanel { Visibility = Visibility.Collapsed };
        var show = Btn("Справочник", b =>
        {
            help.Visibility = Show(!help.IsVisible);
            copyPanel.Visibility = Visibility.Collapsed;
            b.Content = help.IsVisible ? "Скрыть справочник" : "Справочник";
        });
        int beats = beatsAt(Math.Max(0, bar));
        string split = beats < 2 ? "" : beats % 2 == 0 ? "| C G |" : $"| C:{beats - 1} G:1 |";
        string example = split == "" ? "" : $"       {split}   ·   два аккорда в такте";
        Items.Children.Add(Split(Txt("  Am F C G   ·   по такту на аккорд" + example, 14, Dim), show));
        if (chart.Source != JamSource.Band)
            Hint($"Звучание берётся из файла. Меняются подсказки на грифе. Сохрани число тактов ({chart.Bars.Length}).");
        if (!IsJam)
            Hint("До 16 тактов. Ноты и замки остаются на своих тактах. Ctrl+Enter применяет ввод только здесь.");
        foreach (int i in Enumerable.Range(0, drafts.Count))
        {
            var name = Field(drafts[i].Name, 112);
            var text = Field(drafts[i].Text);
            AutomationProperties.SetName(name, $"Название части {i + 1}");
            AutomationProperties.SetName(text, $"Аккорды части {i + 1}");
            fields.Add(text);
            name.TextChanged += (_, _) => drafts[i] = drafts[i] with { Name = name.Text };
            text.GotKeyboardFocus += (_, _) => target = i;
            text.TextChanged += (_, _) =>
            {
                copyPanel.Visibility = Visibility.Collapsed;
                drafts[i] = drafts[i] with { Text = text.Text };
                confirm.IsChecked = false;
                Read();
            };
            text.AcceptsReturn = true;
            text.TextWrapping = TextWrapping.Wrap;
            text.MaxHeight = 108;
            text.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            text.PreviewKeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control) { e.Handled = true; Read(save: true); }
            };
            var tools = Row(Btn("Конструктор", _ => Read(edit: i), icon: Wheel));
            if (IsJam) tools.Children.Add(Symbol("Повторить часть", StackIcon, _ =>
                { drafts.Insert(i + 1, drafts[i]); ShowText(drafts, i + 1); }));
            if (drafts.Count > 1) tools.Children.Add(Symbol("Удалить часть", Close, _ =>
            {
                drafts.RemoveAt(i); ShowText(drafts, Math.Min(i, drafts.Count - 1));
            }));
            DockPanel.SetDock(tools, Dock.Right);
            var line = new DockPanel { Children = { tools } };
            if (IsJam) line.Children.Add(name);
            line.Children.Add(text);
            Items.Children.Add(line);
        }
        Items.Children.Add(status);
        Items.Children.Add(confirm);
        confirm.Checked += (_, _) => Read();
        confirm.Unchecked += (_, _) => Read();
        var quick = Row();
        if (IsJam) quick.Children.Add(Btn("Добавить часть", _ =>
        {
            drafts.Add(new($"Часть {drafts.Count + 1}", chart.Key));
            ShowText(drafts, drafts.Count - 1);
        }, icon: Plus));
        else if (selectedChord != null)
            quick.Children.Add(Btn("Вставить " + selectedChord, _ => Insert(selectedChord), icon: Plus));
        var preview = Btn("Послушать", _ =>
        {
            var bars = new List<string>();
            try
            {
                foreach (var row in drafts)
                    bars.AddRange(JamNotation.Parse(row.Text, beatsAt, bars.Count, bars.LastOrDefault()));
                if (bars.Count > 16) { Hint("Для прослушивания длинной формы примени её в джеме."); return; }
                var score = ScoreForJam();
                score.ReplaceHarmony(bars);
                Sound(rate => Core.DSP.ComposerAudio.Render(score, Core.DSP.ScorePart.Chords, rate));
            }
            catch (FormatException e) { status.Text = e.Message; }
        }, icon: Triangle);
        if (chart.Source == JamSource.Band && ComposerScore.Meters.Contains(chart.Meter))
        {
            quick.Children.Add(preview);
            quick.Children.Add(Btn("Копию в…", _ => copyPanel.Visibility = Show(!copyPanel.IsVisible)));
            var description = Txt((IsJam ? "Только гармония, до 16 тактов без деления на части." : "Копия включает ноты и замки.") +
                " Черновик выбранной вкладки заменится. Правку можно отменить там.", 14, Dim);
            description.TextWrapping = TextWrapping.Wrap;
            copyPanel.Children.Add(description);
            var choices = new WrapPanel();
            foreach (var page in Enum.GetValues<SketchPage>().Where(p => p != owner))
                choices.Children.Add(Btn("Копировать в «" + PageName(page) + "»", _ => Read(save: true, destination: page)));
            copyPanel.Children.Add(choices);
        }
        Items.Children.Add(Split(quick, Row(Btn("Отмена", _ => Dismiss()), commit)));
        Items.Children.Add(copyPanel);
        Items.Children.Add(help);
        BuildHelp(help, Insert, beats);
        Read();
        Dispatcher.InvokeAsync(() =>
        {
            var t = fields[focus];
            if (t.IsVisible) { t.Focus(); t.CaretIndex = t.Text.Length; t.BringIntoView(); }
        }, System.Windows.Threading.DispatcherPriority.Input);
    }

    void BuildHelp(StackPanel help, Action<string, bool> insert, int beats)
    {
        void Line(string message)
        {
            var t = Txt(message, 14, Dim); t.TextWrapping = TextWrapping.Wrap;
            t.Margin = new(7, 5, 7, 5); help.Children.Add(t);
        }
        string unequal = beats > 1 ? $"Dm:{beats - 1} E7:1" : "E7";
        Line("Латинские A–G обозначают ноты. # повышает на полтона, b понижает. Без суффикса звучит мажор. Нажми пример, чтобы вставить его на месте курсора или выделения.");
        var samples = new UniformGrid { Columns = 3 };
        void Example(string value, string about)
        {
            var b = Btn(value, _ => insert(value, false));
            b.Content = Row(Txt(value + "   ", 14, Accent), Txt(about, 12));
            samples.Children.Add(b);
        }
        Example("Am F C G", "четыре такта");
        Example("Am/C", "бас до");
        Example("F#m", "фа-диез минор");
        Example("%", "повтор такта");
        Example("—", "пауза гармонии");
        Example("Bbmaj7", "си-бемоль");
        help.Children.Add(samples);
        Line("Вертикальные черты разделяют такты. Внутри такта аккорды делят доли поровну. Если поровну не делится, укажи число целых долей после двоеточия. % занимает отдельный такт.");
        if (beats > 1)
        {
            string demo = $"| Am | {unequal} | % | Am/C |";
            help.Children.Add(Btn("Вставить пример    " + demo, _ => insert(demo, true)));
            Line("Этот пример заменит строку черновика. Ctrl+Z в поле ввода вернёт текст.");
        }
        Line("Виды аккордов на примере до. Сохрани суффикс и замени C любой нотой.");
        var grid = new UniformGrid { Columns = 3 };
        foreach (var (code, name) in Families.SelectMany(x => x))
        {
            var b = Btn("Вставить C" + code, _ => insert("C" + code, false));
            b.Content = new Viewbox { StretchDirection = StretchDirection.DownOnly,
                Child = Row(Txt("C" + code + "  ", 14, Accent), Txt(name, 13)) };
            grid.Children.Add(b);
        }
        help.Children.Add(grid);
    }

    static readonly (string Code, string Name)[][] Families =
    [
        [("", "Мажор"), ("m", "Минор"), ("dim", "Уменьшённый"), ("aug", "Увеличенный"),
         ("sus2", "Задержание 2"), ("sus4", "Задержание 4"), ("5", "Квинта")],
        [("7", "Доминантовый"), ("maj7", "Большой мажорный"), ("m7", "Минорный"),
         ("m7b5", "Полууменьшённый"), ("dim7", "Уменьшённый"), ("6", "Мажор с 6"), ("m6", "Минор с 6")],
        [("add9", "Добавленная 9"), ("9", "Доминантовый 9"), ("m9", "Минорный 9"),
         ("maj9", "Мажорный 9"), ("7b9", "Малая нона"), ("7#11", "Повышенная 11")]
    ];

    void Builder(List<SectionDraft> drafts, int row, int offset, List<string> bars, int index)
    {
        Panel("Конструктор тактов   ·   " + drafts[row].Name, Math.Min(798, ActualWidth - 40));
        var body = new StackPanel();
        body.Unloaded += (_, _) => Stop();
        Items.Children.Add(body);
        int selected = 0, family = 0;
        var tonic = JamChord.Parse(chart.Key)!;
        var key = Core.Models.CircleKey.All.Single(x => x.Minor == tonic.Minor && x.Root == tonic.Root);
        bool bass = false;
        void Draw(bool follow = false, string? focus = null)
        {
            Stop();
            body.Children.Clear();
            int number = index + offset;
            int beats = beatsAt(number);
            var cells = JamNotation.Decode(bars[index], beats).ToList();
            var cell = cells[selected];
            var chord = JamChord.Parse(cell.Symbol);
            if (follow)
            {
                family = chord == null || (palette ?? key.Chords).Any(x => x.Root == chord.Root && x.Pitches.Length == chord.Intervals.Length && x.Pitches.All(chord.Has))
                    ? -1 : Math.Max(0, Array.FindIndex(Families, a => a.Any(x => x.Code == chord.Quality)));
                bass = false;
            }
            void Store(string? symbol = null, string? restore = null)
            {
                if (symbol != null) cells[selected] = cells[selected] with { Symbol = symbol };
                bars[index] = JamNotation.Encode([.. cells]);
                Draw(false, restore);
            }
            void Select(int i) { index = i; selected = 0; Draw(true); }
            var strip = new UniformGrid { Rows = 1 };
            int start = index / 6 * 6;
            for (int n = start; n < Math.Min(bars.Count, start + 6); n++)
            {
                int i = n;
                var b = Btn($"Выбрать такт {offset + i + 1}", _ => Select(i), i == index);
                b.Content = new Viewbox { StretchDirection = StretchDirection.DownOnly, Child =
                    Row(Txt($"{offset + i + 1}  ", 12, Dim), Txt(bars[i], 16, i == index ? Mint : Ink)) };
                b.ToolTip = bars[i];
                strip.Children.Add(b);
            }
            var nav = new DockPanel();
            var actions = Row(Symbol("Следующий такт", Next, _ => Select((index + 1) % bars.Count)));
            if (chart.Source == JamSource.Band && bars.Count < (IsJam ? 10000 : 16))
            {
                actions.Children.Add(Symbol("Добавить такт", Plus, _ => { bars.Insert(index + 1, chart.Key); Select(index + 1); }));
                actions.Children.Add(Symbol("Дублировать такт", StackIcon, _ => { bars.Insert(index + 1, bars[index]); Select(index + 1); }));
            }
            if (chart.Source == JamSource.Band && bars.Count > 1)
                actions.Children.Add(Symbol("Удалить такт", Close, _ => { bars.RemoveAt(index); Select(Math.Min(index, bars.Count - 1)); }));
            DockPanel.SetDock(actions, Dock.Right);
            nav.Children.Add(Symbol("Предыдущий такт", Prev, _ => Select((index + bars.Count - 1) % bars.Count)));
            nav.Children.Add(actions); nav.Children.Add(strip);
            body.Children.Add(nav);

            var grid = new Grid { Margin = new(3, 5, 3, 4) };
            for (int k = 0; k < cells.Count; k++)
            {
                int i = k;
                var c = cells[i];
                grid.ColumnDefinitions.Add(new() { Width = new GridLength(c.Length, GridUnitType.Star) });
                string count = c.Length == 1 ? $"{c.End}" : $"{c.Beat + 1}–{c.End}";
                var b = Btn($"Доли {count}", _ => { selected = i; Draw(true); }, i == selected);
                b.Content = new Viewbox { StretchDirection = StretchDirection.DownOnly,
                    Child = Row(Txt(count + "    ", 12, Dim), Txt(c.Symbol, 17, i == selected ? Mint : Ink)) };
                b.Padding = new(3); b.Height = 36; b.Margin = new(2, 0, 2, 0);
                b.HorizontalContentAlignment = HorizontalAlignment.Center;
                Grid.SetColumn(b, i); grid.Children.Add(b);
            }
            body.Children.Add(grid);
            var rhythm = Row();
            if (cell.Length > 1) rhythm.Children.Add(Btn("Разделить", _ =>
            {
                int left = (cell.Length + 1) / 2;
                cells[selected] = cell with { Length = left };
                cells.Insert(++selected, cell with { Length = cell.Length - left });
                Store();
            }));
            if (cells.Count > 1)
            {
                int other = selected + 1 < cells.Count ? selected + 1 : selected - 1;
                void Resize(int delta)
                {
                    cells[selected] = cell with { Length = cell.Length + delta };
                    cells[other] = cells[other] with { Length = cells[other].Length - delta };
                    Store();
                }
                if (cell.Length > 1) rhythm.Children.Add(Btn("−1 доля", _ => Resize(-1)));
                if (cells[other].Length > 1) rhythm.Children.Add(Btn("+1 доля", _ => Resize(1)));
                rhythm.Children.Add(Btn("Объединить", _ =>
                {
                    cells[selected] = cell with { Length = cell.Length + cells[other].Length };
                    cells.RemoveAt(other); selected = Math.Min(other, selected); Store();
                }));
            }
            rhythm.Children.Add(Btn("Пауза", _ => { bass = false; Store("—"); }, chord == null));
            body.Children.Add(Split(Txt($"  Такт {number + 1}   ·   долей {beats}", 14, Dim), rhythm));

            string root = chord?.Tonic ?? JamChord.Parse(chart.Key)!.Tonic;
            string quality = chord?.Quality ?? "";
            string slash = chord?.Bass == null ? "" : "/" + chord.Bass;
            var circle = ChordCircle(chord, bass, note =>
            {
                string symbol = bass ? root + quality + (note == root ? "" : "/" + note) : note + quality + slash;
                if (!bass && family < 0) family = 0;
                Store(symbol, "Нота " + note);
            });
            var right = new StackPanel { Margin = new(14, 8, 3, 0) };
            right.Children.Add(Segments([palette == null ? "В " + key.Name : "В ладу", "Основные", "7 и 6", "Надстройки"], family + 1,
                i => { family = i - 1; Draw(); }));
            var qualities = new UniformGrid { Columns = 2, Margin = new(0, 5, 0, 0) };
            if (family < 0)
            {
                foreach (var item in palette ?? key.Chords)
                {
                    var label = $"{item.Degree}   ·   {item.Name}";
                    var b = Btn(label, _ => { bass = false; Store(JamChord.Parse(item.Name)!.Label, label); },
                        item.Root == chord?.Root && item.Pitches.Length == chord.Intervals.Length && item.Pitches.All(chord.Has));
                    b.Height = 35; qualities.Children.Add(b);
                }
            }
            else foreach (var (code, name) in Families[family])
            {
                var b = Btn(name, _ => { bass = false; Store(root + code + slash, name); }, chord?.Quality == code);
                b.Content = new Viewbox { StretchDirection = StretchDirection.DownOnly,
                    Child = Row(Txt(root + code + "  ", 15, Accent), Txt(name, 13)) };
                b.Padding = new(6, 2, 6, 2); b.Height = 35;
                qualities.Children.Add(b);
            }
            right.Children.Add(qualities);
            var low = Btn(bass ? "На круге выбран бас" : "Бас  ·  " + (chord?.Bass ?? root), _ => { bass = !bass; Draw(); }, bass);
            var preview = Btn("Послушать", _ =>
            {
                var test = new JamChart { Bars = [cell.Symbol], Tempo = 160, Loop = false };
                test.Parts[0] = test.Parts[0] with { Mute = true };
                Sound(rate =>
                {
                    var samples = new float[(int)(rate * 1.5)];
                    new JamStream(test, null, 0, 0, 0).Render(samples, rate, 0);
                    return samples;
                });
            });
            low.IsEnabled = preview.IsEnabled = chord != null;
            right.Children.Add(Split(low, preview));
            var workspace = new DockPanel { Children = { circle, right } };
            body.Children.Add(workspace);
            body.Children.Add(Split(Btn("Отменить правки части", _ => ShowText(drafts, row)), Btn("Готово", _ =>
            {
                drafts[row] = drafts[row] with { Text = JamNotation.Format(bars) };
                ShowText(drafts, row);
            }, true)));
            var target = circle.Children.OfType<Button>().Concat(qualities.Children.OfType<Button>())
                .FirstOrDefault(b => AutomationProperties.GetName(b) == focus);
            (target ?? grid.Children[selected]).Focus();
        }
        Draw(true);
    }

    Canvas ChordCircle(JamChord? chord, bool bass, Action<string> pick)
    {
        const double radius = 108, mid = 132;
        var panel = new Canvas { Width = mid * 2, Height = mid * 2 };
        foreach (double r in new[] { radius, 78, 70 })
        {
            var ring = new Ellipse { Width = r * 2, Height = r * 2, Stroke = ThemeManager.GetBrush(Accent), Opacity = r == radius ? .7 : .28 };
            Canvas.SetLeft(ring, mid - r); Canvas.SetTop(ring, mid - r); panel.Children.Add(ring);
        }
        var labels = chord == null ? [] : JamTheory.ChordNotes(chord);
        var polygon = new Polygon { Stroke = ThemeManager.GetBrush(Accent), Opacity = .56, StrokeThickness = 1.15 };
        panel.Children.Add(polygon);
        for (int j = 0; j < 60; j++)
        {
            double a = j * Math.Tau / 60;
            double size = j % 5 == 0 ? 6 : 2;
            panel.Children.Add(new Line
            {
                X1 = mid + 78 * Math.Sin(a), Y1 = mid - 78 * Math.Cos(a),
                X2 = mid + (78 + size) * Math.Sin(a), Y2 = mid - (78 + size) * Math.Cos(a),
                Stroke = ThemeManager.GetBrush(Accent), Opacity = j % 5 == 0 ? .8 : .36
            });
        }
        for (int i = 0; i < 12; i++)
        {
            int pitch = i * 7 % 12;
            int ix = chord == null ? -1 : Array.FindIndex(chord.Intervals, d => (chord.Root + d) % 12 == pitch);
            string note = ix >= 0 && labels[ix].Length < 3 ? labels[ix] : JamChord.Names[pitch];
            bool chosen = chord != null && pitch == (bass ? chord.BassRoot : chord.Root);
            bool tone = chord?.Has(pitch) == true;
            var b = Btn("Нота " + note, _ => pick(note));
            b.Width = b.Height = 42; b.Padding = new(0);
            b.Content = new Border
            {
                CornerRadius = new(21), Width = 41, Height = 41,
                Background = ThemeManager.GetBrush(chosen ? Mint : "ControlBrush"),
                BorderThickness = new(tone ? 1.5 : .6),
                BorderBrush = ThemeManager.GetBrush(chosen ? Mint : tone ? Accent : "PanelBorderBrush"),
                Child = new Viewbox { StretchDirection = StretchDirection.DownOnly, Margin = new(4), Child = Txt(note, 17, chosen ? "DarkBrush" : tone ? Accent : Ink) }
            };
            double a = i * Math.Tau / 12;
            if (tone) polygon.Points.Add(new(mid + radius * Math.Sin(a), mid - radius * Math.Cos(a)));
            Canvas.SetLeft(b, mid - 21 + radius * Math.Sin(a)); Canvas.SetTop(b, mid - 21 - radius * Math.Cos(a));
            panel.Children.Add(b);
        }
        var disk = new Ellipse { Width = 138, Height = 138, Fill = ThemeManager.GetBrush("PanelBrush") };
        Canvas.SetTop(disk, mid - 69); Canvas.SetLeft(disk, mid - 69); panel.Children.Add(disk);
        var center = new StackPanel { Width = 124, IsHitTestVisible = false };
        void Center(string s, int size, string brush)
        {
            var text = Txt(s, size, brush); text.HorizontalAlignment = HorizontalAlignment.Center;
            center.Children.Add(new Viewbox { StretchDirection = StretchDirection.DownOnly, Child = text });
        }
        Center(bass ? "Бас" : "Аккорд", 12, Dim);
        Center(chord?.Label ?? "—", 29, Mint);
        if (chord != null) Center(string.Join("  ", labels), 14, Accent);
        Canvas.SetTop(center, mid - 39); Canvas.SetLeft(center, mid - 62); panel.Children.Add(center);
        return panel;
    }
}
