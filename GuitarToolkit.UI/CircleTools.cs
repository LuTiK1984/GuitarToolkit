using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using GuitarToolkit.Core.Models;

namespace GuitarToolkit.UI;

public partial class CircleOfFifthsView
{
    private void BuildTransition()
    {
        Button Picker(CircleKey key, bool source)
        {
            var b = Btn(key.Name, anchor =>
            {
                MenuAt(anchor, 245);
                foreach (var k in CircleKey.All)
                    Item($"{k.Name}     {k.Title}", () =>
                    {
                        if (source)
                        {
                            _key = k;
                            Settings.CircleKey = k.Slot;
                            _bridge = null;
                            Refresh();
                        }
                        else Pick(k.Slot);
                    }, key == k);
            }, true);
            b.Content = Row(Txt(key.Name + "  ", 33, source ? Mint : Accent), Glyph(Down, size: 12));
            b.Width = 136;
            return b;
        }

        var switcher = Symbol("Поменять местами", "M3 8h17l-4-4M21 16H4l4 4", _ =>
        {
            Stop();
            (_key, _target) = (_target, _key);
            Settings.CircleKey = _key.Slot;
            _bridge = null;
            Refresh();
        });
        switcher.Width = 158;
        Details.Children.Add(Row(Picker(_key, true), switcher, Picker(_target, false)));
        int d = (_target.Index - _key.Index + 12) % 12;
        Details.Children.Add(Txt(_key == _target ? "Одна тональность" : d == 0 ? "Параллельные тональности" :
            d <= 6 ? $"По кругу квинт  →  {d}" : $"По кругу квинт  ←  {12 - d}", 15, Dim));
        var shared = _key.Pitches.Intersect(_target.Pitches).ToArray();
        Heading("Общие ноты", Txt(shared.Length + " из 7", 14, Accent), 12);
        foreach (var k in new[] { _key, _target })
        {
            var row = new UniformGrid { Rows = 1 };
            row.Children.Add(Txt(k.Name, 16));
            foreach (int i in Enumerable.Range(0, 7))
            {
                var b = Btn(k.Notes[i], _ => Sound(sr => Core.DSP.NoteSynth.GenerateNote(
                    IntervalTrainer.Frequency(60 + k.Root + k.Scale.Intervals[i]), sr)), shared.Contains(k.Pitches[i]));
                b.Padding = new Thickness(2);
                b.Margin = new Thickness(2);
                if (!shared.Contains(k.Pitches[i])) b.Opacity = .55;
                row.Children.Add(b);
            }
            Details.Children.Add(row);
        }
        Heading("Общие аккорды", space: 9);
        var common = _key.Shared(_target);
        var path = _key.Transition(_target, _bridge);
        var choices = new UniformGrid { Rows = 1 };
        if (common.Length == 0) choices.Children.Add(Txt("Нет общих трезвучий", 14, Dim));
        foreach (var c in common)
        {
            var b = Btn(c.Name, _ => { _bridge = c; Refresh(); }, path[1] == c);
            b.Padding = new Thickness(2);
            choices.Children.Add(b);
        }
        Details.Children.Add(choices);
        Heading("Вариант перехода", Listen(path), 9);
        Flow(path, false);
        var accept = Btn("Открыть " + _target.Name + "   →", _ => SelectKey(_target.Slot), true);
        accept.HorizontalAlignment = HorizontalAlignment.Center;
        accept.Margin = new Thickness(0, 13, 0, 0);
        Details.Children.Add(accept);
    }

    private static string ChordName((int Pitch, string Type) c) =>
        Harmony.Name(c.Pitch, c.Pitch is 3 or 8 or 10) + KeyChord.Suffix(c.Type);

    private void Toggle((int Pitch, string Type) chord)
    {
        if (!_filter.Remove(chord))
        {
            if (_filter.Count == 7) { Notice("Можно выбрать до семи аккордов"); return; }
            _filter.Add(chord);
        }
        Refresh();
    }

    private void BuildSearch(CircleKey[] matches)
    {
        Details.Children.Add(Txt("Подбор по аккордам", 29));
        var hint = Txt("Выберите тип и отметьте тоники аккордов.", 15, Dim);
        hint.Margin = new Thickness(0, 6, 0, 16);
        Details.Children.Add(hint);
        Details.Children.Add(Segments(["Мажор", "Минор", "Уменьшённый"], _quality, i => { _quality = i; Refresh(); }));
        var grid = new UniformGrid { Columns = 6, Margin = new Thickness(0, 12, 0, 0) };
        foreach (int i in Enumerable.Range(0, 12))
        {
            var chord = (i, Types[_quality]);
            var b = Btn(ChordName(chord), _ => Toggle(chord));
            b.SetResourceReference(BackgroundProperty, _filter.Contains(chord) ? "KeyBrush" : "SubtleBrush");
            b.Margin = new Thickness(3);
            grid.Children.Add(b);
        }
        Details.Children.Add(grid);
        Heading("Выбрано · " + _filter.Count, Btn("Сбросить", _ => { _filter.Clear(); Refresh(); }), 13);
        var selected = new WrapPanel();
        foreach (var c in _filter)
        {
            var b = Btn(ChordName(c) + "  ×", _ => Toggle(c), true);
            b.Margin = new Thickness(2);
            b.Padding = new Thickness(9, 3, 9, 3);
            selected.Children.Add(b);
        }
        if (_filter.Count == 0) selected.Children.Add(Txt("Пока нет аккордов", 14, Dim));
        Details.Children.Add(selected);
        Heading("Подходящие тональности", Txt(matches.Length.ToString(), 14, Accent), 12);
        var results = new WrapPanel();
        foreach (var k in matches)
        {
            var b = Btn(k.Name + " →", _ => SelectKey(k.Slot), true);
            b.SetResourceReference(ForegroundProperty, Mint);
            b.Margin = new Thickness(2);
            b.ToolTip = k.Title;
            results.Children.Add(b);
        }
        if (matches.Length == 0)
            results.Children.Add(Txt(_filter.Count == 0 ? "Добавьте хотя бы один аккорд" : "Совпадений нет. Уберите один из аккордов.", 14, Dim));
        Details.Children.Add(results);
    }
}
