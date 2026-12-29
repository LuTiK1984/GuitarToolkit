using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace GuitarToolkit.UI;

public partial class MetronomeView
{
    private Action? _submit;
    private readonly TextBlock _error = new() { Visibility = Visibility.Collapsed, TextWrapping = TextWrapping.Wrap };

    private void BeginMenu(string title, double width = 266)
    {
        Menu.IsOpen = false;
        Fields.Children.Clear();
        Fields.Width = width;
        Fields.Children.Add(new TextBlock { Text = title, FontSize = 17, Margin = new Thickness(0, 0, 0, 9) });
        _error.SetResourceReference(TextBlock.ForegroundProperty, "SharpBrush");
        _error.Visibility = Visibility.Collapsed;
    }

    private Button Choice(string label, Action click, bool selected = false)
    {
        var b = new Button { Style = (Style)FindResource("Tool"), Content = label, Margin = new Thickness(1) };
        if (selected) b.SetResourceReference(BackgroundProperty, "KeyBrush");
        b.Click += (_, _) => click();
        return b;
    }

    private void ShowMenu(Button target, Action apply, Control first, bool above = false, Action? reset = null)
    {
        _submit = apply;
        Fields.Children.Add(_error);
        var actions = new DockPanel { Margin = new Thickness(0, 9, 0, 0) };
        if (reset != null) actions.Children.Add(Choice("Сбросить", reset));
        actions.Children.Add(Choice("Применить", apply, true));
        Fields.Children.Add(actions);
        Menu.PlacementTarget = target;
        Menu.Placement = above ? PlacementMode.Top : PlacementMode.Bottom;
        Menu.IsOpen = true;
        first.Focus();
        if (first is TextBox box) box.SelectAll();
    }

    private void CloseMenu()
    {
        Menu.IsOpen = false;
        Menu.PlacementTarget.Focus();
    }

    private void MenuKey(object sender, KeyEventArgs e)
    {
        if (Keyboard.FocusedElement is ComboBox { IsDropDownOpen: true }) return;
        if (e.Key == Key.Escape) CloseMenu();
        else if (e.Key == Key.Enter && Keyboard.FocusedElement is not ButtonBase) _submit?.Invoke();
        else return;
        e.Handled = true;
    }

    private void Row(string label, Control field)
    {
        AutomationProperties.SetName(field, label);
        field.Width = 100;
        field.MinHeight = 34;
        field.FontSize = 14;
        var row = new DockPanel { Margin = new Thickness(0, 4, 0, 4), LastChildFill = false };
        DockPanel.SetDock(field, Dock.Right);
        row.Children.Add(field);
        row.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, FontSize = 14 });
        Fields.Children.Add(row);
    }

    private TextBox Input(string label, int value)
    {
        var field = new TextBox
        {
            Text = value.ToString(), VerticalContentAlignment = VerticalAlignment.Center,
            HorizontalContentAlignment = HorizontalAlignment.Center, MaxLength = 3
        };
        field.SetResourceReference(BackgroundProperty, "SubtleBrush");
        field.SetResourceReference(ForegroundProperty, "TextBrush");
        field.SetResourceReference(BorderBrushProperty, "KnobEdgeBrush");
        field.SetResourceReference(TextBox.CaretBrushProperty, "AccentBrush");
        Row(label, field);
        return field;
    }

    private ComboBox Select(string label, int[] choices, int value)
    {
        var box = new ComboBox { Style = (Style)FindResource("Picker"), ItemsSource = choices, SelectedItem = value };
        Row(label, box);
        return box;
    }

    private bool Read(TextBox field, int from, int to, out int value)
    {
        if (int.TryParse(field.Text, out value) && value >= from && value <= to) return true;
        _error.Text = $"Введите целое число от {from} до {to}";
        _error.Visibility = Visibility.Visible;
        field.Focus();
        field.SelectAll();
        return false;
    }

    private void OpenMeter(object sender, RoutedEventArgs e)
    {
        BeginMenu("Размер такта");
        var beats = Input("Долей в такте · 1–32", _engine.BeatsPerMeasure);
        var unit = Select("Длина доли · 1 /", [2, 4, 8, 16], _unit);
        var grid = new UniformGrid { Columns = 3 };
        Fields.Children.Add(grid);
        void Apply(int count, int length)
        {
            _unit = length;
            _engine.SetRhythm(count, _engine.Subdivision, _engine.Levels, _engine.Practice);
            Rebuild();
            CloseMenu();
        }
        foreach (var (n, d) in new[] { (2,4), (3,4), (4,4), (5,4), (6,4), (7,4), (8,4), (3,8), (6,8), (7,8), (9,8), (12,8) })
            grid.Children.Add(Choice($"{n}/{d}", () => Apply(n, d), n == _engine.BeatsPerMeasure && d == _unit));
        ShowMenu(Meter, () => { if (Read(beats, 1, 32, out int n)) Apply(n, (int)unit.SelectedItem); }, beats);
    }

    private void OpenDivision(object sender, RoutedEventArgs e)
    {
        BeginMenu("Деление доли");
        var parts = Input("Частей · 1–16", _engine.Subdivision);
        void Apply(int n)
        {
            _engine.SetRhythm(_engine.BeatsPerMeasure, n, _engine.Levels, _engine.Practice);
            Rebuild();
            CloseMenu();
        }
        foreach (int i in Enumerable.Range(1, 8))
            Fields.Children.Add(Choice($"{i}     {PartName(i)}", () => Apply(i), _engine.Subdivision == i));
        ShowMenu(Division, () => { if (Read(parts, 1, 16, out int n)) Apply(n); }, parts);
    }

    private void OpenTempo(object sender, RoutedEventArgs e)
    {
        BeginMenu("Темп", 300);
        var value = Input("BPM · 30–300", _engine.CurrentTempo);
        var presets = new UniformGrid { Columns = 3 };
        Fields.Children.Add(presets);
        var step = Input("Быстрый шаг · 1–99", _jump);
        void Apply()
        {
            if (!Read(value, 30, 300, out int n) || !Read(step, 1, 99, out int jump)) return;
            _jump = jump;
            SetTempo(n);
            CloseMenu();
        }
        foreach (int n in new[] { 60, 80, 100, 120, 140, 160 })
            presets.Children.Add(Choice(n.ToString(), () => { value.Text = n.ToString(); Apply(); }, n == _engine.CurrentTempo));
        ShowMenu(Number, Apply, value);
    }

    private void OpenPractice(object sender, RoutedEventArgs e)
    {
        BeginMenu("Тренировка", 326);
        var plan = _engine.Practice;
        var count = Select("Тактов до старта", [0, 1, 2], plan.CountIn);
        var ramp = new ToggleButton { Style = (Style)FindResource("FlatButton"), IsChecked = plan.Ramp };
        Row("Автоускорение", ramp);
        var increment = Input("Прибавлять, BPM", plan.Increment);
        var interval = Input("Тактов до прибавки", plan.Interval);
        var goal = Input("Цель, BPM", plan.Goal);
        var silence = Select("Каждый N-й такт без звука", [0, 2, 4, 8], plan.Silence);
        Fields.Children.Add(new TextBlock
        {
            FontSize = 13, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 4),
            Text = "0 отключает отсчёт или паузы. В тихом такте подсветка гаснет. После ускорения «Стоп» вернёт исходный темп."
        });
        void Sync()
        {
            bool enabled = ramp.IsChecked == true;
            ramp.Content = enabled ? "Вкл." : "Выкл.";
            increment.IsEnabled = interval.IsEnabled = goal.IsEnabled = enabled;
        }
        ramp.Checked += (_, _) => Sync();
        ramp.Unchecked += (_, _) => Sync();
        Sync();
        void Reset()
        {
            count.SelectedIndex = silence.SelectedIndex = 0;
            ramp.IsChecked = false;
            increment.Text = "5";
            interval.Text = "4";
            goal.Text = "160";
            Sync();
        }
        void Apply()
        {
            int step = plan.Increment, bars = plan.Interval, target = plan.Goal;
            if (ramp.IsChecked == true && (!Read(increment, 1, 30, out step) || !Read(interval, 1, 64, out bars)
                || !Read(goal, 30, 300, out target))) return;
            if (_engine.IsRunning && plan.Ramp) _engine.BPM = _startTempo;
            _startTempo = _engine.BPM;
            _engine.SetRhythm(_engine.BeatsPerMeasure, _engine.Subdivision, _engine.Levels,
                new((int)count.SelectedItem, ramp.IsChecked == true, step, bars, target, (int)silence.SelectedItem));
            Refresh(true);
            CloseMenu();
        }
        ShowMenu(Training, Apply, count, true, Reset);
    }

    private void OpenOptions(object sender, RoutedEventArgs e)
    {
        BeginMenu("Настройки метронома", 300);
        var motion = new ToggleButton { Style = (Style)FindResource("FlatButton"), IsChecked = _motion };
        void Sync() => motion.Content = motion.IsChecked == true ? "Вкл." : "Выкл.";
        motion.Click += (_, _) => Sync();
        Sync();
        Row("Анимация долей", motion);
        Fields.Children.Add(new TextBlock
        {
            TextWrapping = TextWrapping.Wrap, FontSize = 14, Margin = new Thickness(0, 12, 0, 0),
            Text = "Пробел — старт и стоп. T — задать темп. M — звук. F — крупный режим.\n\nНажмите на число BPM, чтобы изменить темп и быстрый шаг. Shift с плюсом или минусом меняет темп на этот шаг.\n\nНажимайте на доли, чтобы переключать акцент, паузу и обычный удар."
        });
        ShowMenu(_host.MetroOptions, () => { _motion = motion.IsChecked == true; Rebuild(); CloseMenu(); }, motion);
    }
}
