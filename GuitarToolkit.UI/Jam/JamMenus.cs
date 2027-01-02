using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using GuitarToolkit.Core.Jam;

namespace GuitarToolkit.UI;

public partial class JamView
{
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
    void Choose(Button b, string[] names, int current, Action<int> action)
    {
        MenuAt(b, 235);
        for (int i = 0; i < names.Length; i++) { int k = i; Item(names[k], () => action(k), current == k); }
    }
    void Remember()
    {
        if (undo.Count >= 32) undo.Clear();
        undo.Push(chart.Copy());
    }
    void KeyMenu(Button b)
    {
        MenuAt(b, 385);
        foreach (string suffix in new[] { "", "m" })
        {
            Hint(suffix == "" ? "Мажор" : "Минор");
            var grid = new UniformGrid { Columns = 6 };
            foreach (string note in JamChord.Names)
            {
                string key = note + suffix;
                grid.Children.Add(Btn(key, _ => { Dismiss(); Remember(); Change(() => chart.Transpose(key)); }, key == chart.Key));
            }
            Items.Children.Add(grid);
        }
        if (chart.Source == JamSource.Audio) Hint("Тональность для подсказок. На звук записи этот выбор не влияет.");
    }
    void GenreMenu(Button b) => Choose(b, JamChart.Genres, chart.Genre, i =>
    {
        Remember(); Change(() => { chart.Genre = i; chart.Feel = [.. JamChart.Dynamics[i]]; });
    });
    void MeterMenu(Button b) => Choose(b, JamChart.Meters, Array.IndexOf(JamChart.Meters, chart.Meter), i =>
        {
            string meter = JamChart.Meters[i];
            try
            {
                foreach (var measure in chart.Bars) JamNotation.Decode(measure, int.Parse(meter.Split('/')[0]));
            }
            catch (FormatException) { Notice("Сначала измени длительности аккордов под новый размер."); return; }
            Remember(); Change(() => { chart.Meter = meter; ResizeRecording(); }, true);
        });
    void Locks()
    {
        Panel("Что оставить при смене варианта");
        string[] labels = ["Тональность", "Жанр", "Темп", "Аккорды и тональность"];
        for (int i = 0; i < labels.Length; i++)
        {
            int mask = 1 << i;
            Items.Children.Add(Btn(labels[i], _ => { Opt.Locks ^= mask; Toolbar(); Locks(); }, (Opt.Locks & mask) != 0));
        }
    }
    void Surprise()
    {
        bool Locked(int mask) => (Opt.Locks & mask) != 0;
        var random = Random.Shared;
        int genre = Locked(2) ? chart.Genre : (chart.Genre + random.Next(1, 10)) % 10;
        var fresh = JamChart.Presets[genre].Copy();
        fresh.Transpose(Locked(1) ? chart.Key : JamChord.Names[random.Next(12)] + (fresh.Key.EndsWith('m') ? "m" : ""));
        fresh.Tempo = Locked(4) ? chart.Tempo : fresh.Tempo + random.Next(-8, 9);
        if (Locked(8))
        {
            fresh.Bars = [.. chart.Bars]; fresh.Key = chart.Key; fresh.Scale = chart.Scale; fresh.SourceMode = chart.SourceMode;
            fresh.Sections = new(chart.Sections); fresh.Last = chart.Bars.Length - 1; fresh.Meter = chart.Meter;
        }
        fresh.DropD = Settings.PracticeDropD; fresh.Role = chart.Role; fresh.Parts = [.. chart.Parts];
        Remember(); Change(() => chart = fresh, true);
    }
    void Favorite(JamChart item)
    {
        if (!Opt.Favorites.Remove(item.Name)) Opt.Favorites.Add(item.Name);
        Toolbar();
    }
    internal override void OpenLibrary(Button anchor) => LibraryMenu(0);
    void LibraryMenu(int filter)
    {
        Panel("Библиотека", 485);
        if (!Settings.Library.RefreshJams()) Hint("Не удалось прочитать свои пресеты. Проверьте jams.json и резервную копию.");
        var search = Field(""); search.ToolTip = "Название, жанр или тональность";
        Items.Children.Add(search);
        Items.Children.Add(Segments(["Все", "Мои", "Избранное", "Лады"], filter, LibraryMenu));
        var list = new StackPanel();
        Items.Children.Add(list);
        void Results()
        {
            list.Children.Clear();
            foreach (var item in Settings.Library.Jams.Concat(JamChart.Presets))
            {
                bool user = Settings.Library.Jams.Contains(item), favorite = Opt.Favorites.Contains(item.Name);
                if (filter == 1 && !user || filter == 2 && !favorite || filter == 3 && !item.Study) continue;
                string detail = $"{item.Key}  ·  {(item.Source == JamSource.Band ? JamChart.Genres[item.Genre] : Sources[(int)item.Source])}  ·  {item.Tempo} BPM  ·  {item.Meter}";
                if (!(item.Name + " " + detail).Contains(search.Text.Trim(), StringComparison.OrdinalIgnoreCase)) continue;
                var open = Btn(item.Name, _ =>
                {
                    Dismiss();
                    if (item.Source == JamSource.Band) SelectChart(item.Copy());
                    else LoadFile(item.File, item.Source, 0, item);
                });
                var title = Txt(item.Name, 15); title.TextTrimming = TextTrimming.CharacterEllipsis;
                open.Content = new StackPanel { Children = { title, Txt(detail, 12, Dim) } };
                open.HorizontalContentAlignment = HorizontalAlignment.Left;
                var actions = Row(Symbol("Избранное", Star, _ => { Favorite(item); Results(); }, favorite));
                if (user) actions.Children.Add(Symbol("Удалить", "M4 6h16M9 5V3h6v2M6 6l1 15h10l1-15M10 10v7m4-7v7", _ =>
                {
                    Panel("Удалить пресет?"); Hint(item.Name);
                    Item("Удалить", () => { if (!Settings.Library.DeleteJam(item.Id, item.Revision)) Notice("Пресет изменился или недоступен. Проверь список."); LibraryMenu(filter); });
                    Item("Отмена", () => LibraryMenu(filter));
                }));
                list.Children.Add(Split(open, actions));
            }
            if (list.Children.Count == 0) list.Children.Add(Txt("Здесь пока пусто", 14, Dim));
        }
        search.TextChanged += (_, _) => Results(); Results();
    }
    void SaveMenu()
    {
        Panel("Сохранить пресет", 390);
        var name = Field(chart.Name); name.MaxLength = 70; Items.Children.Add(name);
        Hint("Сохраняются аккорды, микшер, повтор и выбранный режим ладов. Для внешних файлов сохраняется путь на компьютере.");
        void Save(Guid id, Guid revision)
        {
            var copy = chart.Copy() with { Id = id, Name = name.Text.Trim(), Revision = revision, Learn = Opt.Learn, DropD = Settings.PracticeDropD };
            Dismiss();
            if (Settings.Library.StoreJam(copy))
            {
                chart.Id = copy.Id;
                chart.Revision = copy.Revision;
                chart.Name = copy.Name;
                chart.Learn = copy.Learn;
                Toolbar();
                Notice(copy.Id == id ? "Пресет сохранён" : "Сохранён второй вариант «" + copy.Name + "»");
            }
            else Notice("Не удалось сохранить пресет. Проверь библиотеку или выбери другое имя.");
        }
        Items.Children.Add(Btn("Сохранить", _ =>
        {
            if (string.IsNullOrWhiteSpace(name.Text)) { name.Focus(); return; }
            if (!Settings.Library.RefreshJams()) { Notice("Библиотека недоступна"); return; }
            if (chart.Revision != Guid.Empty && name.Text.Trim() == chart.Name &&
                !Settings.Library.Jams.Any(x => x.Id == chart.Id && x.Revision == chart.Revision))
            {
                Panel("Пресет изменён или удалён");
                Hint("Чтобы сохранить обе версии, создай отдельную копию.");
                Item("Сохранить копию", () => Save(Guid.NewGuid(), Guid.Empty));
                Item("Отмена", SaveMenu);
                return;
            }
            if (Settings.Library.Jams.FirstOrDefault(x => x.Name == name.Text.Trim()) is { } old)
            {
                Panel("Заменить пресет?"); Hint(old.Name);
                Item("Заменить", () => Save(old.Id, old.Revision)); Item("Отмена", SaveMenu);
            }
            else Save(Guid.NewGuid(), Guid.Empty);
        }, true));
        name.SelectAll();
    }
    void RepeatTransition()
    {
        Dismiss();
        var target = Following;
        int from = bar;
        var move = selectedMove;
        int fromSlot = slot;
        bool keep = Tracing;
        SetLoop(from, target.Bar, true);
        if (keep)
        {
            traceBar = from; traceSlot = fromSlot;
            destination = target; selectedMove = move;
            DrawGuide();
        }
        Notice(target.Bar == from ? "Повтор такта с переходом" : $"Повтор тактов {from + 1} → {target.Bar + 1}");
    }

    void SetLoop(int a, int b, bool enabled) => Change(() => { chart.First = a; chart.Last = b; chart.Loop = enabled; }, true);
    void LoopMenu()
    {
        Panel("Повтор");
        if (Following != (bar, slot))
            Item($"Повторять переход   ·   {Current.Symbol} → {FollowingName}", RepeatTransition);
        var a = Field((chart.First + 1).ToString(), 85); var b = Field((chart.Last + 1).ToString(), 85);
        Items.Children.Add(Row(Txt("С такта  "), a, Txt("    по такт  "), b));
        var error = Txt("", 13, "WarnBrush"); Items.Children.Add(error);
        Items.Children.Add(Btn("Зациклить фрагмент", _ =>
        {
            if (!int.TryParse(a.Text, out int start) || !int.TryParse(b.Text, out int end) || start < 1 || start > chart.Bars.Length || end < 1 || end > chart.Bars.Length)
            { error.Text = "Укажи номера от 1 до " + chart.Bars.Length; return; }
            Dismiss(); SetLoop(start - 1, end - 1, true);
        }, true));
        Item("Весь джем", () => SetLoop(0, chart.Bars.Length - 1, true)); Item("Без повтора", () => SetLoop(0, chart.Bars.Length - 1, false));
    }
    void SliderRow(string text, int value, Action<int> update, int low = 0, int high = 100, UIElement? extra = null)
    {
        var output = Txt(value.ToString(), 13, Dim); output.Width = 34;
        var slider = new Slider { Minimum = low, Maximum = high, Value = value, Width = 145, IsSnapToTickEnabled = true, TickFrequency = 1, VerticalAlignment = VerticalAlignment.Center };
        slider.ValueChanged += (_, _) => { output.Text = ((int)slider.Value).ToString(); update((int)slider.Value); };
        var row = Row(slider, output); if (extra != null) row.Children.Add(extra);
        var label = Txt(text); label.TextTrimming = TextTrimming.CharacterEllipsis;
        Items.Children.Add(new Border { Child = Split(label, row), MinHeight = 36 });
    }
    void Tempo(int n)
    {
        chart.Tempo = Math.Clamp(n, 30, 260);
        if ((stream ?? paused) is { } player) player.Tempo = chart.Tempo;
        Footer();
    }
    void TempoMenu()
    {
        Panel("Темп");
        if (chart.Source == JamSource.Audio) Hint("У записи скорость и высота звука меняются вместе. Укажи исходный BPM для разметки тактов.");
        var value = Field(chart.Tempo.ToString(), 80); Items.Children.Add(Row(value, Txt(" BPM")));
        SliderRow("", chart.Tempo, n => value.Text = n.ToString(), 30, 260);
        Item("Применить", () => { if (int.TryParse(value.Text, out int bpm)) Tempo(bpm); }, true);
        if (chart.Source == JamSource.Audio) Item("Этим темпом размечена запись", () => { if (int.TryParse(value.Text, out int n)) Change(() => { chart.Tempo = chart.OriginalTempo = Math.Clamp(n, 30, 260); ResizeRecording(); }, true); });
    }
    void CoachMenu()
    {
        Panel("Тренер", 385);
        string[] names = ["Обычный джем", "Четыре такта с группой, четыре соло", "Ускорять каждый круг", "Наращивать энергию", "Двигаться по кругу квинт"];
        for (int i = 0; i < names.Length; i++)
        {
            if (i == 4 && chart.Source == JamSource.Audio) continue;
            int k = i;
            Items.Children.Add(Btn(names[i], _ => { Change(() => { chart.Coach = k; if (k != 0) chart.Loop = true; }); CoachMenu(); }, chart.Coach == i));
        }
        if (chart.Coach == 2)
        {
            SliderRow("Шаг, BPM", chart.Step, n => chart.Step = n, 1, 25);
            SliderRow("Цель, BPM", chart.Target, n => chart.Target = n, 30, 260);
        }
        Item("Готово", () => Change(() => { }), true);
    }
    void Mixer()
    {
        Panel("Микшер", 475);
        bool band = chart.Source == JamSource.Band;
        if (band) Items.Children.Add(Picker("Моя партия   ·   " + JamChart.Roles[chart.Role], _ =>
        {
            Panel("Моя партия");
            for (int j = 0; j < 5; j++) { int k = j; Item(JamChart.Roles[k], () => { chart.SetRole(k); (stream ?? paused)?.SetMix(chart.Parts); Mixer(); }, chart.Role == k); }
        }));
        for (int j = 0; j < chart.Parts.Length; j++)
        {
            int i = j; var part = chart.Parts[i];
            void Set(JamPart v, bool rebuild = true)
            {
                chart.Parts[i] = v; (stream ?? paused)?.SetMix(chart.Parts);
                if (rebuild) { chart.Role = 4; Mixer(); }
            }
            SliderRow(part.Name, part.Volume, n => Set(chart.Parts[i] with { Volume = n }, false), extra: Row(
                Btn("M", _ => Set(chart.Parts[i] with { Mute = !part.Mute }), part.Mute),
                Btn("S", _ => Set(chart.Parts[i] with { Solo = !part.Solo }), part.Solo)));
        }
        if (!band) return;
        Hint("M — заглушить    ·    S — соло");
        string[] feel = ["Энергия", "Насыщенность", "Вариативность", "Живость"];
        for (int j = 0; j < 4; j++) { int k = j; SliderRow(feel[k], chart.Feel[k], n => { chart.Feel[k] = n; Backdrop.Set(Opt.Landscape ? chart.Genre : -1, chart.Feel[0], chart.Feel[1], Opt.View); }); }
        Item("Применить характер", () => Change(() => { }), true);
    }
    internal override void OpenOptions(Button anchor)
    {
        Panel("Оформление");
        Items.Children.Add(Btn("Пейзаж по жанру", _ => { Opt.Landscape = !Opt.Landscape; Refresh(); OpenOptions(anchor); }, Opt.Landscape));
        Item("Цветовая тема", () => base.OpenOptions(anchor));
        Hint("Пробел — играть или поставить на паузу. Стрелки переключают такты. 1–4 меняют вид, H открывает разбор, F скрывает гриф.");
    }
}
