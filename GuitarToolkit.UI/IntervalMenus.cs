using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using GuitarToolkit.Core.Models;

namespace GuitarToolkit.UI;

public partial class IntervalTrainerView
{
    private void Dialog(string title)
    {
        MenuAt(this, 404, true);
        var bar = Split(Txt(title, 21), Symbol("Закрыть", Close, _ => Dismiss()));
        bar.Margin = new Thickness(4, 0, 0, 10);
        Items.Children.Add(bar);
    }

    private void ConfirmExam(Action action)
    {
        if (!Exam || _trainer.ExamCount == 0) { action(); return; }
        Dialog("Завершить экзамен?");
        Items.Children.Add(Txt("Ответы останутся в общей статистике.", 14, Dim));
        Item("Продолжить", action, true);
        Item("Отмена", () => { });
    }

    private void RangeClick(object sender, RoutedEventArgs e)
    {
        Dialog("Выбор интервалов");
        var selected = _trainer.Pool.ToHashSet();
        var grid = new UniformGrid { Columns = 2, Margin = new Thickness(0, 8, 0, 12) };
        var apply = Btn("Применить", _ =>
        {
            Dismiss();
            ConfirmExam(() => Start(TrainingMode.Practice, selected));
        }, true);

        void Update()
        {
            apply.IsEnabled = selected.Count >= 2;
            foreach (Button b in grid.Children)
            {
                int i = (int)b.Tag;
                var info = IntervalTrainer.AllIntervals[i];
                bool on = selected.Contains(i);
                b.Content = Row(Txt(info.ShortName + "  ", 13, on ? Accent : Dim), Txt(info.Name, 13, on ? Accent : Ink),
                    Txt(on ? "  ✓" : "", 13, Accent));
                b.SetResourceReference(BackgroundProperty, on ? "KeyBrush" : "AppBackgroundBrush");
            }
        }

        Button Preset(string label, IEnumerable<int> values) => Btn(label, _ =>
        {
            selected.Clear();
            selected.UnionWith(values);
            Update();
        });

        Items.Children.Add(Row(Preset("До квинты", Easy), Preset("До октавы", Enumerable.Range(1, 12)),
            Preset("Все", Enumerable.Range(0, 13)), Preset("Очистить", [])));
        foreach (var item in IntervalTrainer.AllIntervals)
        {
            int n = item.Semitones;
            var b = Btn(item.Name, _ =>
            {
                if (!selected.Remove(n)) selected.Add(n);
                Update();
            });
            b.Tag = n;
            b.Padding = new Thickness(3);
            b.Margin = new Thickness(2);
            grid.Children.Add(b);
        }
        Items.Children.Add(grid);
        Items.Children.Add(Split(Txt("Минимум два интервала", 13, Dim), apply));
        Update();
    }

    private void StatsClick(object sender, RoutedEventArgs e) => Statistics(false);

    private void Statistics(bool exam)
    {
        Dialog(exam ? "Результат экзамена" : "Статистика");
        var results = exam ? _trainer.Exam : _trainer.Scores;
        int total = results.Sum(s => s.Total), correct = results.Sum(s => s.Correct);
        Items.Children.Add(Row(Txt(Percent(correct, total), 34, Accent), Txt($"     Верно {correct} из {total}")));
        if (total == 0) Items.Children.Add(Txt("Здесь появится точность по каждому интервалу.", 14, Dim));
        for (int i = 0; i < results.Length; i++)
        {
            var s = results[i];
            if (s.Total == 0) continue;
            var name = Txt(IntervalTrainer.AllIntervals[i].Name);
            name.Width = 175;
            var bar = new Grid { Width = 135, Height = 7 };
            bar.SetResourceReference(BackgroundProperty, "KeyBrush");
            var fill = new Border { Width = bar.Width * s.Correct / s.Total, HorizontalAlignment = HorizontalAlignment.Left };
            fill.SetResourceReference(Border.BackgroundProperty, Mint);
            bar.Children.Add(fill);
            var stat = Row(name, bar, Txt($"    {s.Correct} / {s.Total}", 13));
            stat.Height = 30;
            Items.Children.Add(stat);
        }
        var first = Btn(exam ? "Ещё раз" : "Сбросить", _ =>
        {
            Dismiss();
            if (exam) Start(TrainingMode.Exam);
            else
            {
                Dialog("Сбросить статистику?");
                Items.Children.Add(Txt("Ответы и список ошибок будут удалены.", 14, Dim));
                Item("Сбросить", () => { Stop(); _trainer.ResetStats(); _hint = false; Refresh(); });
                Item("Отмена", () => Statistics(false), true);
            }
        });
        first.IsEnabled = exam || total > 0;
        var retry = Btn("Повторить ошибки", _ => { Dismiss(); ConfirmExam(() => Start(TrainingMode.Review)); }, true);
        retry.IsEnabled = _trainer.Missed.Length != 0;
        var actions = Split(first, retry);
        first.HorizontalAlignment = HorizontalAlignment.Left;
        actions.Margin = new Thickness(0, 13, 0, 0);
        Items.Children.Add(actions);
    }
}
