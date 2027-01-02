using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using GuitarToolkit.Core.Models;
using GuitarToolkit.Core.Services;

namespace GuitarToolkit.UI;

public partial class TabPlayerView
{
    private static bool Supported(string path) => Formats.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    private int _libraryPage;
    private readonly List<string> _files = [];
    private string? _scanned;
    private string _query = "";
    private readonly LatestRequest<string[]> _scan = new();

    private void CancelScan()
    {
        if (_scan.IsBusy) _scanned = null;
        _scan.Cancel();
    }

    private void Panel(string title, double width = 345)
    {
        Items.Tag = null;
        MenuAt(this, width, true);
        var heading = Txt(title, 20);
        heading.FontWeight = FontWeights.Bold;
        Items.Children.Add(Split(heading, Symbol("Закрыть", Close, _ => Dismiss())));
    }

    private void Hint(string text)
    {
        var line = Txt(text, 13, Dim);
        line.TextWrapping = TextWrapping.Wrap;
        line.Margin = new Thickness(5, 9, 5, 9);
        Items.Children.Add(line);
    }

    private void Option(string name, FrameworkElement control)
    {
        var line = Split(Txt(name), control);
        line.Margin = new Thickness(3, 4, 3, 4);
        Items.Children.Add(line);
    }

    private void Switch(string name, bool on, Action<bool> set)
    {
        var b = Btn(on ? "Вкл" : "Выкл", button =>
        {
            on = !on;
            button.Content = on ? "Вкл" : "Выкл";
            Active(button, on);
            set(on);
        }, on);
        b.Width = 82;
        AutomationProperties.SetName(b, name);
        Option(name, b);
    }

    private TextBox Input(string title, string value)
    {
        var box = new TextBox
        {
            Text = value,
            FontSize = 15,
            Padding = new Thickness(9, 7, 9, 7),
            BorderThickness = new Thickness(1),
            VerticalContentAlignment = VerticalAlignment.Center,
            Margin = new Thickness(3, 5, 3, 5)
        };
        box.SetResourceReference(BackgroundProperty, "ControlBrush");
        box.SetResourceReference(BorderBrushProperty, "PanelBorderBrush");
        box.SetResourceReference(ForegroundProperty, Ink);
        box.SetResourceReference(TextBox.CaretBrushProperty, Accent);
        AutomationProperties.SetName(box, title);
        return box;
    }

    private Func<int> Number(string name, int current, int min, int max)
    {
        var t = Input(name, current.ToString());
        t.Width = 86;
        t.ToolTip = $"{min} – {max}";
        t.GotKeyboardFocus += (_, _) => t.SelectAll();
        Option(name, t);
        return () => int.TryParse(t.Text, out var n) ? Math.Clamp(n, min, max) : current;
    }

    private void SliderRow(string name, int value, Action<int> change)
    {
        var label = Txt(value + "%", 13, Dim);
        label.Width = 49;
        var slider = new Slider { Minimum = 0, Maximum = 100, Value = value, Width = 158, Style = (Style)FindResource("StudioSlider") };
        AutomationProperties.SetName(slider, name);
        slider.ValueChanged += (_, _) => { int v = (int)Math.Round(slider.Value); label.Text = v + "%"; change(v); };
        Option(name, Row(label, slider));
    }

    private async void Scan(Button anchor)
    {
        if (SynchronizationContext.Current == null) { await Dispatcher.InvokeAsync(() => Scan(anchor)); return; }
        string path = Settings.TabLibraryFolderPath;
        _scanned = path;
        _files.Clear();
        OpenLibrary(anchor);
        await _scan.RunAsync(token =>
        {
            var files = new List<string>();
            foreach (var file in Directory.EnumerateFiles(path, "*", new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System
            }))
            {
                token.ThrowIfCancellationRequested();
                if (Supported(file)) files.Add(file);
            }
            return files.OrderBy(Path.GetFileName, StringComparer.CurrentCultureIgnoreCase).ToArray();
        }, files =>
        {
            _files.AddRange(files);
            if (Items.IsVisible && Items.Tag as string == "library") OpenLibrary(anchor);
        }, ex =>
        {
            AppLogger.Warning("Tab library scan failed", ex);
            Notice("Не удалось прочитать папку");
        });
    }

    internal override void OpenLibrary(Button anchor)
    {
        if (_scanned != Settings.TabLibraryFolderPath && !string.IsNullOrEmpty(Settings.TabLibraryFolderPath))
        { Scan(anchor); return; }
        Panel("Библиотека", 390);
        Items.Tag = "library";
        Items.Children.Add(Row(Btn("Файл", _ => { Dismiss(); Open(); }, icon: OpenPath), Btn("Папка", _ =>
        {
            Dismiss();
            var dialog = new OpenFolderDialog();
            if (dialog.ShowDialog() != true) return;
            _libraryPage = 0;
            _query = "";
            Settings.TabLibraryFolderPath = dialog.FolderName;
            Scan(anchor);
        }, icon: Books), Btn("Обновить", _ => { if (!string.IsNullOrEmpty(Settings.TabLibraryFolderPath)) Scan(anchor); })));
        var search = Input("Поиск по названию", _query);
        Items.Children.Add(search);
        Hint("Поиск по названию файла");
        Items.Children.Add(Segments(["Все", "Недавние", "Избранное"], _libraryPage, k => { _libraryPage = k; OpenLibrary(anchor); }));
        var list = new StackPanel();
        Items.Children.Add(list);
        void Results(int limit = 60)
        {
            list.Children.Clear();
            IEnumerable<string> source = _libraryPage switch
            {
                1 => Settings.RecentTabFilePaths,
                2 => Settings.FavoriteTabFilePaths,
                _ => _files.Concat(Settings.RecentTabFilePaths).Concat(Settings.FavoriteTabFilePaths).Distinct(StringComparer.OrdinalIgnoreCase)
            };
            var files = source.Where(f => Path.GetFileName(f).Contains(search.Text, StringComparison.CurrentCultureIgnoreCase)).Take(limit + 1).ToList();
            foreach (var path in files.Take(limit))
            {
                var text = Txt((_failed.Contains(path) ? "!  " : "") + Path.GetFileName(path), 14);
                text.MaxWidth = 295;
                text.TextTrimming = TextTrimming.CharacterEllipsis;
                var pick = Btn(Path.GetFileName(path), _ => { Dismiss(); LoadTab(path); }, Same(_file, path));
                pick.ToolTip = path;
                pick.Content = text;
                var star = Symbol("Избранное", Star, _ => { Favorite(path); Results(limit); }, Settings.FavoriteTabFilePaths.Any(p => Same(p, path)));
                list.Children.Add(Split(pick, star));
            }
            if (files.Count > limit) list.Children.Add(Btn("Ещё", _ => Results(limit + 60)));
            if (files.Count == 0) list.Children.Add(Txt("Нет файлов", 14, Dim));
        }
        search.TextChanged += (_, _) => { _query = search.Text; Results(); };
        Results();
        Item("Открыть пример · После полуночи", () => LoadTab(""));
        Dispatcher.InvokeAsync(() => search.Focus());
    }

    private void Favorite(string? path = null)
    {
        path ??= _file;
        if (path.Length == 0) return;
        var list = Settings.FavoriteTabFilePaths;
        if (list.RemoveAll(x => Same(x, path)) == 0) list.Insert(0, path);
        Refresh();
    }

    private void Tracks(Button sender)
    {
        MenuAt(sender, 265);
        for (int j = 0; j < _mix.Length; j++)
        {
            int i = j;
            Item(TrackName(i), () => SelectTrack(i), i == _index);
        }
    }

    private void SelectTrack(int i)
    {
        if (_other == i) _other = _index;
        _index = i;
        Render();
        Refresh();
    }

    private void MixMenu(Button sender)
    {
        Panel("Микшер", 365);
        Item("В джем без моей партии", () => Host.OpenJam(_file, _index, _loop, _speed));
        SliderRow("Громкость", _volume, v => { _volume = v; SetMasterVolumeSmoothly(v / 100d); _media.Volume = v / 100d; });
        for (int j = 0; j < _mix.Length; j++)
        {
            int i = j;
            var channel = _mix[i];
            var solo = Btn("S", _ => { channel.Solo = !channel.Solo; if (channel.Solo) channel.Mute = false; ApplyMix(); MixMenu(sender); }, channel.Solo);
            var mute = Btn("M", _ => { channel.Mute = !channel.Mute; if (channel.Mute) channel.Solo = false; ApplyMix(); MixMenu(sender); }, channel.Mute);
            solo.ToolTip = "Соло";
            mute.ToolTip = "Заглушить";
            var name = Btn(TrackName(i), _ => { Dismiss(); SelectTrack(i); }, i == _index);
            name.Content = new TextBlock { Text = TrackName(i), MaxWidth = 220, TextTrimming = TextTrimming.CharacterEllipsis };
            Items.Children.Add(Split(name, Row(solo, mute)));
            SliderRow("Уровень", channel.Volume, v => { channel.Volume = v; AlphaTab.Api!.ChangeTrackVolume([_score!.Tracks[i]], v / 100d); });
        }
    }

    internal override void OpenOptions(Button anchor)
    {
        Panel("Партитура", 378);
        Option("Запись", Segments(["Табы", "Ноты", "Обе"], Settings.TabNotation, i => { Settings.TabNotation = i; QueueRender(); OpenOptions(anchor); }));
        Option("В строке", Segments(["Авто", "1", "2", "3", "4"], Settings.TabBarsPerRow, i => { Settings.TabBarsPerRow = i; QueueRender(); OpenOptions(anchor); }));
        Option("Чтение", Segments(["Страницы", "Лента"], Settings.TabRibbon ? 1 : 0, i => { Settings.TabRibbon = i == 1; QueueRender(); OpenOptions(anchor); }));
        Switch("Крупный шрифт", Settings.TabLarge, v => { Settings.TabLarge = v; QueueRender(); });
        Switch("Ритм под табами", Settings.TabRhythm, v => { Settings.TabRhythm = v; QueueRender(); });
        Switch("Следовать за курсором", Settings.TabAutoScroll, v => Settings.TabAutoScroll = v);
        Switch("На грифе номера ладов", Settings.TabFrets, v => { Settings.TabFrets = v; QueueRender(); });
        if (_mix.Length > 1) Item("Вторая партия   ·   " + (_other < 0 ? "Нет" : TrackName(_other)), () =>
        {
            Panel("Вторая партия");
            Item("Нет", () => { _other = -1; Render(); Refresh(); }, _other < 0);
            for (int j = 0; j < _mix.Length; j++)
            {
                int i = j;
                if (i != _index) Item(TrackName(i), () => { _other = i; _practice = false; Refresh(); QueueRender(); }, _other == i);
            }
        });
        Item("Цветовая тема", () => base.OpenOptions(anchor));
    }

    private void MetronomeMenu(Button sender)
    {
        Panel("Метроном");
        Switch("Пульс во время игры", Settings.TabMetronome, v => { Settings.TabMetronome = v; ApplyMix(); UpdateTransport(); });
        Option("Отсчёт", Segments(["Нет", "1 такт", "2 такта"], Settings.TabCountIn, i =>
        {
            Settings.TabCountIn = i;
            CountSettingsChanged();
            MetronomeMenu(sender);
        }));
        if (Settings.TabCountIn > 0) Switch("Перед каждым повтором", Settings.TabCountEach, v => { Settings.TabCountEach = v; CountSettingsChanged(); });
        Hint("N   Метроном     C   Отсчёт");
    }

    private void Speed(int speed)
    {
        CancelCount();
        _training.SetSpeed(speed);
        ApplyMix();
        RememberTempo();
        UpdateTransport();
    }

    private void SpeedMenu()
    {
        Panel("Скорость");
        var value = Number("От оригинала, %", _speed, 25, 200);
        Item("Применить", () => Speed(value()), true);
    }

    private void SeekMenu()
    {
        Panel("К такту");
        var index = Number("Номер такта", _bar + 1, 1, Count);
        Item("Перейти", () => Jump(index() - 1), true);
    }

    private void ToggleLoop()
    {
        if (_loop == null) SetLoop(_bar, _bar);
        else ClearLoop();
    }

    private void RangeMenu(int? start = null)
    {
        Panel("Фрагмент A–B");
        int a = start ?? _loop?.A ?? _bar;
        var from = Number("С такта", a + 1, 1, Count);
        var to = Number("По такт", start.HasValue ? a + 1 : (_loop?.B ?? a) + 1, 1, Count);
        Items.Children.Add(Txt("Название закладки", 13, Dim));
        var title = Input("Название закладки", "");
        Items.Children.Add(title);
        void Set(bool save)
        {
            int first = from() - 1, last = to() - 1;
            if (last < first) { Notice("Конец раньше начала"); return; }
            SetLoop(first, last);
            if (!save) { Dismiss(); return; }
            string name = string.IsNullOrWhiteSpace(title.Text) ? RangeLabel(first, last) : title.Text.Trim();
            if (!Settings.Library.AddBookmark(new(_file, name, _index, first, last, _speed, Math.Max(_speed, _training.Target))))
            {
                Notice("Не удалось записать фрагмент. Повторите сохранение");
                return;
            }
            Dismiss();
            BuildSections();
            Notice("Фрагмент сохранён");
        }
        Items.Children.Add(Btn("Зациклить", _ => Set(false), true));
        Items.Children.Add(Btn("Сохранить фрагмент", _ => Set(true)));
    }

    private IEnumerable<TabBookmark> Marks => Settings.Library.Bookmarks.Where(m => Same(m.Path, _file) && m.Track >= 0 && m.Track < _mix.Length && m.From >= 0 && m.To < Count && m.From <= m.To);

    private readonly PracticeTempoWriter _tempoWrites = new();

    private async void RememberTempo()
    {
        if (!await _tempoWrites.SaveAsync(Settings.Library, _training, Marks, _index))
            Notice("Не удалось сохранить темп фрагмента");
    }

    private void Bookmarks(Button sender)
    {
        Panel("Мои фрагменты", 380);
        var library = Settings.Library;
        if (!library.Refresh()) Hint("Не удалось обновить библиотеку");
        void Change(bool success)
        {
            if (!success) Notice(library.WriteFailed ? "Не удалось изменить фрагмент" : "Фрагмент уже удалён");
            BuildSections();
            Bookmarks(sender);
        }
        foreach (var m in Marks)
        {
            var select = Btn(m.Name, _ =>
            {
                if (!_tempoWrites.Flush()) { Notice("Не удалось сохранить темп фрагмента"); return; }
                if (!library.Refresh()) { Notice("Не удалось открыть фрагмент"); return; }
                var latest = Marks.FirstOrDefault(x => x.Id == m.Id);
                if (latest == null) { Change(false); return; }
                Dismiss();
                Pause();
                _training.SetSpeed(latest.Speed);
                _training.Start(PracticeMode.Off, _training.Every, _training.Step, latest.Target);
                _other = -1;
                _pending = StartOf(latest.From);
                SelectTrack(latest.Track);
                SetLoop(latest.From, latest.To);
                ApplyMix();
            });
            var name = Txt(m.Name); name.TextTrimming = TextTrimming.CharacterEllipsis; name.MaxWidth = 245;
            select.Content = new StackPanel { Children = { name, Txt($"{RangeLabel(m.From, m.To)}   ·   {m.Speed}% → {m.Target}%", 12, Dim) } };
            var done = Btn("✓", _ => Change(library.SetDone(m.Id, !m.Done)), m.Done);
            done.ToolTip = "Освоено";
            Items.Children.Add(Split(select, Row(done, Symbol("Удалить", Close, _ => Change(library.DeleteBookmark(m.Id))))));
        }
        if (!Marks.Any()) Hint("Выделяй сложные места и сохраняй их вместе со скоростью.");
        Item("Добавить фрагмент", () => RangeMenu(), true);
    }

    private void TrainingMenu(Button anchor) => Course(_training.Mode == PracticeMode.Alternate);

    private void Course(bool alternate)
    {
        Pause();
        Panel("Тренер", 360);
        Hint((_loop is { } l ? RangeLabel(l.A, l.B) : RangeLabel(_bar, _bar)) + "   ·   " + TrackName(_index));
        Items.Children.Add(Segments(["Ускорение", "Сыграй сам"], alternate ? 1 : 0, i => Course(i == 1), [Trainer, Triangle]));
        var begin = Number("Старт, %", Math.Min(_speed, 199), 25, 199);
        Func<int> target = () => 100, step = () => 5;
        if (!alternate)
        {
            target = Number("Цель, %", _training.Target > _speed ? _training.Target : Math.Min(200, _speed + 10), 26, 200);
            step = Number("Шаг, %", _training.Step, 1, 100);
        }
        else Hint("Повторы с партией чередуются с повторами без неё. Минусовка при этом отключается.");
        var every = Number("Повторов до смены", _training.Every, 1, 20);
        Item("Начать тренировку", () =>
        {
            if (!alternate && target() <= begin()) { Notice("Цель должна быть выше старта"); return; }
            if (alternate) _recording = false;
            _training.SetSpeed(begin());
            _training.Start(alternate ? PracticeMode.Alternate : PracticeMode.Accelerate, every(), step(), target());
            var loop = _loop ?? (_bar, _bar);
            SetLoop(loop.Item1, loop.Item2);
            RememberTempo();
            ApplyMix();
            Begin();
        }, true);
        if (_training.Mode != PracticeMode.Off) Item("Выключить тренер", () => Speed(_speed));
    }
}
