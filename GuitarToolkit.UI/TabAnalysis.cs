using System.IO;
using System.Windows.Controls;
using GuitarToolkit.Core.Models;

namespace GuitarToolkit.UI;

public partial class TabPlayerView
{
    private void TuningMenu(Button anchor)
    {
        Panel("Строй и высота");
        Hint(Tuning + (Current.Staves[0].Capo > 0 ? $"    ·    Каподастр {Current.Staves[0].Capo}" : ""));
        void Shift(int n)
        {
            _shift = Math.Clamp(n, -12, 12);
            ApplyMix();
            Refresh();
            Go(AlphaTab.Api!.TickPosition, _bar);
            TuningMenu(anchor);
        }
        Option("Полутоны", Row(Btn("−", _ => Shift(_shift - 1)), Btn(_shift.ToString("+0;-0;0"), _ => Shift(0)), Btn("+", _ => Shift(_shift + 1))));
        Hint("Высота синтезатора и целевой строй меняются вместе. Лады остаются прежними.");
        if (Current.Staves[0].Tuning.Count > 0)
            Item("Настроить гитару", () => Host.TuneFor(Current.Staves[0].Tuning.Reverse().Select(n => (int)n + _shift).ToArray()));
        Hint("Сопровождение");
        Item(_backing == null ? "Добавить MP3 или WAV" : "Заменить запись", OpenBacking);
        if (_backing != null)
        {
            Hint(Path.GetFileName(_backing));
            Switch("Вместо синтезатора", _recording, on => { Pause(); _recording = on; ApplyMix(); UpdateTransport(); });
            var delay = Number("Сдвиг записи, мс", (int)Settings.TabSyncOffsetMilliseconds, -60000, 60000);
            Item("Применить сдвиг", () => Settings.TabSyncOffsetMilliseconds = delay(), true);
            Item("Отключить запись", () => { CloseBacking(); UpdateTransport(); });
        }
    }

    private void ContextMenuFor(int i)
    {
        Pause();
        Panel($"Такт {i + 1}");
        var l = _loop is { } range && range.A <= i && i <= range.B ? range : (A: i, B: i);
        Item("Разобрать   ·   " + RangeLabel(l.A, l.B), () => Analyze(l.A, l.B), true);
        Item("Повторять такт " + (i + 1), () => SetLoop(i, i));
        Item("Границы и закладка", () => RangeMenu(l.A == l.B ? i : null));
        Item("Строй и минусовка", () => TuningMenu(_where!));
        Item("Печать видимой области", PrintScore);
        Item("Управление и приёмы", () =>
        {
            Panel("Приёмы игры");
            Hint("H   Хаммер     P   Пулл-офф     B   Бенд\nR   Возврат бенда     ~   Вибрато\n/   Слайд вверх     \\   Слайд вниз\nP.M.   Приглушение ладонью\n×   Глухая нота     let ring   Оставить звучать");
            Hint("Пробел   Пуск и пауза     ← →   Такт\nL   Петля     F   Фокус     R   Разбор\nN   Метроном     C   Отсчёт\nПотяни по тактам, чтобы зациклить их.");
        });
    }

    private void PrintScore()
    {
        var dialog = new PrintDialog();
        if (dialog.ShowDialog() != true) return;
        var drawing = new System.Windows.Media.DrawingVisual();
        using (var dc = drawing.RenderOpen())
        {
            double w = dialog.PrintableAreaWidth - 48, h = dialog.PrintableAreaHeight - 48;
            var scale = Math.Min(w / Paper.ActualWidth, h / Paper.ActualHeight);
            var rect = new System.Windows.Rect(24, 24, Paper.ActualWidth * scale, Paper.ActualHeight * scale);
            dc.DrawRectangle(Background, null, rect);
            dc.DrawRectangle(new System.Windows.Media.VisualBrush(Paper), null, rect);
        }
        dialog.PrintVisual(drawing, Title);
    }

    private void Analyze(int first, int last)
    {
        Panel("Разбор   ·   " + RangeLabel(first, last), 365);
        var staff = Current.Staves[0];
        if (staff.IsPercussion) { Hint("Выберите мелодическую дорожку."); return; }
        var labels = staff.Bars.Skip(first).Take(last - first + 1)
            .SelectMany(b => b.Voices).SelectMany(v => v.Beats).Where(b => b.HasChord)
            .Select(b => b.Chord?.Name).Where(n => !string.IsNullOrWhiteSpace(n)).Take(16).ToArray();
        if (labels.Length > 0) Hint("Аккорды в файле   ·   " + string.Join(" → ", labels));
        var bars = staff.Bars.Skip(first).Take(last - first + 1).Select(b => b.Voices.SelectMany(v => v.Beats)
            .OrderBy(v => v.PlaybackStart).SelectMany(v => v.Notes).Where(n => !n.IsDead)
            .Select(n => (int)n.RealValue + _shift).ToArray()).ToArray();
        var notes = bars.SelectMany(x => x).ToArray();
        if (notes.Length == 0) { Hint("В этом фрагменте нет нот."); return; }
        int Pc(int n) => (n % 12 + 12) % 12;
        var tones = notes.Select(Pc).Distinct().Order().ToArray();
        Hint(string.Join("   ·   ", tones.Select(x => Pitch(x))));
        if (notes.Length >= 2)
        {
            string[] names = ["прима", "малая секунда", "большая секунда", "малая терция", "большая терция", "кварта", "тритон", "квинта", "малая секста", "большая секста", "малая септима", "большая септима", "октава"];
            int gap = Math.Abs(notes[1] - notes[0]);
            Hint($"{Pitch(notes[0])} → {Pitch(notes[1])}   ·   " + (gap < names.Length ? names[gap] : $"{gap} полутонов"));
        }
        var scale = ProgressionBuilder.AllModes[0].Scale;
        var roots = Enumerable.Range(0, 12).OrderByDescending(r => tones.Count(p => scale.Contains(Pc(p - r)))).ThenByDescending(r => r == Pc(notes[0])).ToArray();
        int root = roots[0];
        Hint("Ближайшие гаммы по составу нот");
        Items.Children.Add(Row(Btn(Pitch(root) + " мажор", _ => { Dismiss(); Host.OpenHarmony(true, root, 0); }),
            Btn(Pitch(root + 9) + " минор", _ => { Dismiss(); Host.OpenHarmony(true, Pc(root + 9), 1); })));
        int[] degrees = bars.Select(bar => Enumerable.Range(0, 7).OrderByDescending(i =>
            bar.Select(Pc).Distinct().Count(p => new[] { 0, 2, 4 }.Any(d => Pc(root + scale[(i + d) % 7]) == p)) * 10 +
            (bar.Length > 0 && Pc(bar[0]) == Pc(root + scale[i]) ? 1 : 0)).First()).ToArray();
        Hint("Предполагаемые трезвучия по тактам");
        var score = new ComposerScore { Root = root, Mode = 0, Tempo = Math.Clamp((int)_score!.Tempo, 35, 260) };
        var chords = score.Palette;
        var line = new WrapPanel();
        foreach (int degree in degrees.Take(16))
        {
            var c = chords[degree];
            line.Children.Add(Btn(ComposerScore.Name(c), _ => { Dismiss(); Host.OpenHarmony(false, ComposerScore.Pitch(c), Math.Max(0, Array.IndexOf(ChordLibrary.Types, c.ChordType))); }));
            score.Bars.Add(new(c.Degree, false, []));
        }
        Items.Children.Add(line);
        if (degrees.Length <= 16 && bars.All(b => b.Length > 0))
        {
            Hint("Заменит текущий эскиз. Вернуть его можно через Ctrl+Z.");
            Item("Перенести в прогрессии", () => Host.ImportProgression(score), true);
        }
    }
}
