using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using GuitarToolkit.Core.Models;

namespace GuitarToolkit.UI;

public partial class HarmonyView
{
    private readonly System.Windows.Threading.DispatcherTimer _noticeTimer = new() { Interval = TimeSpan.FromSeconds(1.4) };
    private string ScaleKey => $"{_root}|{_type}";
    private bool IsFavorite => _scales ? _settings.FavoriteScales.Contains(ScaleKey)
        : ChordLibrary.IsFavorite(ScaleLibrary.NoteNames[_root], ChordType);

    private void Favorite()
    {
        if (!_scales) ChordLibrary.ToggleFavorite(ScaleLibrary.NoteNames[_root], ChordType);
        else if (!_settings.FavoriteScales.Remove(ScaleKey)) _settings.FavoriteScales.Add(ScaleKey);
        Render();
        _noticeTimer.Stop();
        NoticeText.Text = IsFavorite ? "Добавлено в избранное" : "Удалено из избранного";
        Notice.Visibility = Visibility.Visible;
        _noticeTimer.Start();
    }

    private void HideNotice()
    {
        _noticeTimer.Stop();
        Notice.Visibility = Visibility.Collapsed;
    }

    private void BeginMenu(Button target, double width, bool above = false)
    {
        Menu.PlacementTarget = target;
        Menu.Placement = above ? PlacementMode.Top : PlacementMode.Bottom;
        MenuBody.Children.Clear();
        MenuBody.Width = width;
    }

    private void Item(string name, Action action, bool active = false, string? icon = null)
    {
        var b = ActionButton(name, () => { Menu.IsOpen = false; action(); }, selected: active);
        b.HorizontalContentAlignment = HorizontalAlignment.Left;
        if (icon != null) b.Content = Row(Glyph(icon), Text("  " + name));
        MenuBody.Children.Add(b);
    }

    private void ShowMenu()
    {
        Menu.IsOpen = true;
        Dispatcher.InvokeAsync(() =>
        {
            if (Menu.IsOpen) MenuBody.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        }, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void MenuKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Menu.IsOpen = false;
            Menu.PlacementTarget.Focus();
        }
        else if (e.Key is Key.Up or Key.Down && Keyboard.FocusedElement is UIElement item)
            item.MoveFocus(new TraversalRequest(e.Key == Key.Up ? FocusNavigationDirection.Previous : FocusNavigationDirection.Next));
        else return;
        e.Handled = true;
    }

    private void OpenFilter(object sender, RoutedEventArgs e)
    {
        BeginMenu(Filter, 152);
        foreach (int i in Enumerable.Range(0, FilterNames.Length))
            Item(FilterNames[i], () => { _filter = i; RefreshMusic(); }, _filter == i);
        ShowMenu();
    }

    private void OpenScales(Button target)
    {
        BeginMenu(target, 295, true);
        foreach (int i in Harmony.CompatibleScales(ChordType))
        {
            var scale = ScaleLibrary.All[i];
            bool triad = Harmony.Triads(_root, scale).FirstOrDefault()?.Type == ChordType;
            Item($"{NameOf(_root)} · {scale.Name.Split(" (")[0]}", () => _host.OpenHarmony(true, _root, i, triad),
                _settings.LastScaleRoot == ScaleLibrary.NoteNames[_root] && _settings.LastScaleIndex == i);
        }
        ShowMenu();
    }

    internal void OpenLibrary(Button target)
    {
        BeginMenu(target, 316);
        foreach (string key in ChordLibrary.Favorites.Order())
        {
            if (key?.Split('|') is not [var note, var quality]) continue;
            int root = Array.IndexOf(ScaleLibrary.NoteNames, note);
            int type = Array.IndexOf(ChordLibrary.Types, quality);
            if (root < 0 || type < 0) continue;
            Item(NameOf(root) + (type == 0 ? "" : quality), () => _host.OpenHarmony(false, root, type),
                !_scales && _root == root && _type == type, ShapeIcon);
        }
        foreach (string key in _settings.FavoriteScales.Order())
        {
            if (key?.Split('|') is not [var note, var quality] ||
                !int.TryParse(note, out int root) || root is < 0 or > 11 ||
                !int.TryParse(quality, out int type) || type < 0 || type >= ScaleLibrary.All.Count) continue;
            Item($"{NameOf(root)} · {ScaleLibrary.All[type].Name.Split(" (")[0]}", () => _host.OpenHarmony(true, root, type),
                _scales && _root == root && _type == type, NeckIcon);
        }
        if (MenuBody.Children.Count == 0)
            MenuBody.Children.Add(Text("Отметьте звёздочкой аккорд или гамму"));
        ShowMenu();
    }

    private void ScaleGuide(Button target)
    {
        BeginMenu(target, 400);
        void Line(string message, bool amber = false)
        {
            var t = Text(message, 14);
            t.Margin = new Thickness(8, 6, 8, 6);
            t.TextWrapping = TextWrapping.Wrap;
            if (amber) t.Foreground = JamNeck.Amber;
            MenuBody.Children.Add(t);
        }
        if (_guide is { } guide)
        {
            Line(guide.Name + "    ·    " + guide.Mode.Formula);
            Line("Характерные ступени    " + string.Join("    ", Enumerable.Range(0, guide.Pitches.Length)
                .Where(i => guide.Color[i]).Select(i => guide.Degrees[i] + "  " + guide.Labels[i])), true);
            Line(guide.Mode.Tip);
            Line("Сравнить от той же тоники");
            foreach (var alt in ScaleLibrary.All.Where(x => x != Scale && x.Intervals.Length == _intervals.Length)
                .OrderBy(x => x.Intervals.Except(_intervals).Count()).Take(4))
            {
                string Notes(IEnumerable<int> intervals) =>
                    string.Join(" ", intervals.Select(i => Harmony.Spell(_root, i, Harmony.Degree(i, scale: alt), _settings.PreferFlats)));
                var before = string.Join(" ", _intervals.Except(alt.Intervals).Select(i => _board.Notes[(_root + i) % 12]));
                var diff = before + " → " + Notes(alt.Intervals.Except(_intervals));
                Item(alt.Name.Split(" (")[0] + "    ·    " + diff, () =>
                {
                    _type = ScaleLibrary.All.IndexOf(alt);
                    RefreshMusic();
                });
            }
        }
        else Line("Здесь все 12 полутонов. Выдели ноту и найди её на соседних струнах.");
        Item(_settings.PracticeDropD ? "Вернуть стандартный строй" : "Перейти на Drop D", () =>
        {
            Stop(); _settings.PracticeDropD = !_settings.PracticeDropD; Render();
        });
        Item("Настроить гитару", () => _host.TuneFor(Enumerable.Range(0, 6)
            .Select(s => Harmony.OpenNote(s, _settings.PracticeDropD)).ToArray()));
        ShowMenu();
    }

    internal void OpenOptions(Button target)
    {
        BeginMenu(target, 335);
        void Change(Action change)
        {
            change();
            Render();
            OpenOptions(target);
        }

        void Choice(string name, string[] values, int index, Action<int> select)
        {
            var title = Text(name, 14, "MutedTextBrush");
            title.Width = 108;
            var options = new UniformGrid { Rows = 1, Width = 227 };
            foreach (int i in Enumerable.Range(0, values.Length))
            {
                var b = ActionButton(values[i], () => Change(() => select(i)), selected: index == i);
                b.Margin = new Thickness(2);
                options.Children.Add(b);
            }
            MenuBody.Children.Add(Row(title, options));
        }

        if (_scales) Choice("Строй", ["Стандарт", "Drop D"], _settings.PracticeDropD ? 1 : 0,
            i => { Stop(); _settings.PracticeDropD = i == 1; });
        int[] counts = [12, 17, 24];
        Choice("Лады", ["12", "17", "24"], Array.IndexOf(counts, _settings.FretCount), i => _settings.FretCount = counts[i]);
        Choice("Ориентация", ["Правша", "Левша"], _settings.LeftHanded ? 1 : 0, i => _settings.LeftHanded = i == 1);
        Choice("Струны", ["Оплётка", "Линии"], _settings.FlatFretboard ? 1 : 0, i => _settings.FlatFretboard = i == 1);
        Choice("Метки", ["Заливка", "Контур"], _settings.OutlineNotes ? 1 : 0, i => _settings.OutlineNotes = i == 1);
        var theme = ThemeManager.Parse(_settings.ThemeName);
        Choice("Тема", ["Тёмная", "Светлая"], theme.IsLight ? 1 : 0, i => _host.SetHarmonyTheme(new(theme.Id, i == 1)));
        var colors = new UniformGrid { Columns = 2, Margin = new Thickness(0, 10, 0, 0) };
        foreach (var palette in ThemeManager.Palettes)
        {
            var b = ActionButton(palette.Name, () => Change(() => _host.SetHarmonyTheme(new(palette.Id, theme.IsLight))),
                selected: theme.Id == palette.Id);
            var dot = new Ellipse { Width = 13, Height = 13, Fill = new SolidColorBrush(palette.Accent(theme.IsLight)) };
            b.Content = Row(dot, Text("  " + palette.Name));
            b.Margin = new Thickness(2);
            colors.Children.Add(b);
        }
        MenuBody.Children.Add(colors);
        ShowMenu();
    }
}
