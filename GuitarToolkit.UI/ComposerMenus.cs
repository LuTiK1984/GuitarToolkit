using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using GuitarToolkit.Core.Models;

namespace GuitarToolkit.UI;

public partial class ComposerView
{
    private void Choices(Button anchor, string[] options, int current, Action<int> select)
    {
        MenuAt(anchor, 215);
        foreach (int i in Enumerable.Range(0, options.Length))
            Item(options[i], () => Edit(() => select(i)), i == current);
    }

    private void KeyMenu(Button b)
    {
        MenuAt(b, 395);
        int root = Score.Root, mode = Score.Mode;
        void Populate()
        {
            Items.Children.Clear();
            var tonics = new UniformGrid { Columns = 6 };
            foreach (int i in Enumerable.Range(0, 12))
            {
                var cell = Btn(roots[i], _ => { root = i; Populate(); }, i == root);
                cell.Padding = new Thickness(4); tonics.Children.Add(cell);
            }
            Items.Children.Add(tonics);
            var variants = new UniformGrid { Columns = 2, Margin = new Thickness(0, 12, 0, 10) };
            foreach (int i in Enumerable.Range(0, modes.Length)) variants.Children.Add(Btn(modes[i], _ => { mode = i; Populate(); }, i == mode));
            Items.Children.Add(variants);
            Item("Применить", () => Edit(() => Score.ChangeKey(root, mode)), true);
        }
        Populate();
    }

    private void LengthMenu(Button anchor)
    {
        MenuAt(anchor, 255);
        var grid = new UniformGrid { Columns = 4 };
        foreach (int n in Enumerable.Range(1, 16))
            grid.Children.Add(Btn(n.ToString(), _ =>
            {
                Dismiss();
                Edit(() =>
                {
                    if (Bars.Count > n) Bars.RemoveRange(n, Bars.Count - n);
                    while (Bars.Count < n) Bars.Add(Score.CreateBar(0));
                });
            }, n == Bars.Count));
        Items.Children.Add(grid);
    }

    private void TempoMenu(Button anchor)
    {
        MenuAt(anchor, 250);
        var input = new TextBox { Text = Score.Tempo.ToString(), FontSize = 22, HorizontalContentAlignment = HorizontalAlignment.Center, Margin = new Thickness(3) };
        void Commit()
        {
            if (!int.TryParse(input.Text, out int n) || n is < 35 or > 260) { input.SelectAll(); input.Focus(); return; }
            Dismiss(); Edit(() => Score.Tempo = n);
        }
        Items.Children.Add(Txt("Темп · 35–260 BPM"));
        Items.Children.Add(input);
        input.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Commit(); } };
        Items.Children.Add(Btn("Применить", _ => Commit(), true));
    }

    private void SampleMenu(Button anchor)
    {
        MenuAt(anchor, 235);
        Item("Топ 1 · выбор модели", () => Edit(() => Score.TopK = 1), Score.TopK == 1);
        foreach (int i in new[] { 2, 3, 5, 8, 12, 16 }) Item("Топ " + i, () => Edit(() => Score.TopK = i), i == Score.TopK);
    }

    private StackPanel Range(string text, int value, Action<int> change, double width = 135)
    {
        var slider = new Slider { Minimum = 0, Maximum = 100, Value = value, Width = width, IsSnapToTickEnabled = true, TickFrequency = 1, VerticalAlignment = VerticalAlignment.Center };
        System.Windows.Automation.AutomationProperties.SetName(slider, text);
        var display = Txt($"  {value}%", 14, Accent); display.Width = 56;
        bool started = false;
        slider.ValueChanged += (_, _) =>
        {
            if (!started) { Session.Remember(); started = true; }
            change((int)slider.Value); display.Text = $"  {slider.Value:0}%";
        };
        slider.PreviewMouseLeftButtonUp += (_, _) => started = false;
        return Row(Txt("  " + text + "   ", 14, Dim), slider, display);
    }
    private StackPanel Variation() => Range("Вариативность", Score.Variation, i => Score.Variation = i);

    private void Parameters(Button anchor)
    {
        MenuAt(anchor, 380, true);
        Items.Children.Add(Txt("Параметры фразы", 20));
        Items.Children.Add(Pick(styles[Score.Style], b => Choices(anchor, styles, Score.Style, i => Score.Style = i), Wave));
        Items.Children.Add(Pick(moods[Score.Mood], b => Choices(anchor, moods, Score.Mood, i => Score.Mood = i), Spark));
        Items.Children.Add(Pick("Топ " + Score.TopK, _ => SampleMenu(anchor)));
        Items.Children.Add(Variation());
        Items.Children.Add(Txt(Score.TopK == 1 ? "Без коррекции повторов и пауз" : "Топ 1 отключает коррекцию повторов и пауз", 13, Dim));
        Item("Готово", () => { });
    }

    private void Presets(Button anchor)
    {
        MenuAt(anchor, 345);
        foreach (var preset in ProgressionBuilder.CustomPresets.Concat(ProgressionBuilder.BuiltInPresets).Where(p => p.Degrees is { Length: > 0 }))
        {
            var load = Btn(preset.Name, _ =>
            {
                Dismiss(); Edit(() =>
                {
                    Score.Bars = preset.Degrees.Take(16).Select(d => Score.CreateBar(Math.Max(d, 0))).ToList();
                    Index = Selected = First = 0;
                });
            });
            if (!preset.IsCustom) Items.Children.Add(load);
            else Items.Children.Add(Split(load, Symbol("Удалить пресет", Bin, _ =>
            {
                ProgressionBuilder.CustomPresets.Remove(preset); ProgressionBuilder.SavePresetsToDisk(); Presets(anchor);
            })));
        }
    }

    internal override void OpenLibrary(Button anchor)
    {
        MenuAt(anchor, 380, true);
        Items.Children.Add(Txt("Мои эскизы", 20));
        Items.Children.Add(Btn("Открыть прогрессию в джеме", _ => { Dismiss(); Host.SendToJam(Score); }));
        var library = Settings.Library;
        if (!library.Refresh()) Items.Children.Add(Txt("Не удалось обновить библиотеку", 13, Dim));
        var name = new TextBox { Text = string.Join(" – ", Bars.Select((_, i) => BarName(i)).Take(6)), MaxLength = 60, Margin = new Thickness(5), Padding = new Thickness(6) };
        Items.Children.Add(name);
        Items.Children.Add(Btn("Сохранить аккорды и мелодию", _ =>
        {
            if (string.IsNullOrWhiteSpace(name.Text)) { name.Focus(); return; }
            if (!library.AddSketch(name.Text, Score))
            {
                Notice("Не удалось записать эскиз. Повторите сохранение");
                return;
            }
            Dismiss();
            Notice("Эскиз сохранён");
        }, true, Star));
        foreach (var sketch in library.Sketches)
        {
            var load = Btn(sketch.Name, _ => { Dismiss(); Edit(() => { Session.Score = sketch.Score.Copy(); First = Selected = Index = 0; }); });
            Items.Children.Add(Split(load, Symbol("Удалить эскиз", Bin, _ =>
            {
                Items.Children.Clear(); Items.Children.Add(Txt("Удалить эскиз?", 19));
                Item("Удалить", () =>
                {
                    if (!library.DeleteSketch(sketch.Id))
                        Notice(library.WriteFailed ? "Не удалось удалить эскиз" : "Эскиз уже удалён");
                    OpenLibrary(anchor);
                });
                Item("Отмена", () => OpenLibrary(anchor));
            })));
        }
    }

    internal bool HandleEditorKey(KeyEventArgs e)
    {
        if (e.Key == Key.Escape && cancelDrag != null) { cancelDrag(); return e.Handled = true; }
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key is Key.Z or Key.Y) { Restore(e.Key == Key.Y); return e.Handled = true; }
        if (Keyboard.Modifiers == ModifierKeys.Shift && e.Key == Key.F) { SetFocus(!Zoom); return e.Handled = true; }
        return false;
    }

    protected override bool Shortcut(Key key)
    {
        if (key == Key.Escape && (playing || rendering)) { Halt(); BuildTransport(); return true; }
        if (key is Key.P or Key.Space) { Toggle(); return true; }
        if (key is Key.Left or Key.Right)
        {
            int dir = key == Key.Left ? -1 : 1;
            if (Page == 2) { StepNote(dir); Select(Index, Selected); }
            else Select(Math.Clamp(Index + dir, 0, Bars.Count - 1));
            return true;
        }
        if (Page != 2) return false;
        if (key is Key.Up or Key.Down) { Transpose(key == Key.Up ? 1 : -1); return true; }
        if (key == Key.Delete) { DeleteNote(); return true; }
        int semitone = key >= Key.A && key <= Key.Z ? Keys.IndexOf(key.ToString(), StringComparison.Ordinal) : -1;
        if (semitone < 0) return false;
        PianoKey(12 * (octave + 1) + semitone);
        return true;
    }
}
