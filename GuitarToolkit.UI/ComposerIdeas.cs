using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using GuitarToolkit.Core.Models;

namespace GuitarToolkit.UI;

public partial class ComposerView
{
    // Prefer shared tones above the current chord and a stronger contrast below it.
    private ProgressionStep Replacement(int i, bool contrast)
    {
        var current = ComposerScore.Tones(Chord(i));
        var options = Score.Palette.Where(c => c.Root != Chord(i).Root).ToArray();
        int Common(ProgressionStep c) => ComposerScore.Tones(c).Intersect(current).Count();
        return contrast ? options.MinBy(Common)! : options.MaxBy(Common)!;
    }

    private void PickAlternative(int i, ProgressionStep step)
    {
        if (Bars[i].Locked) return;
        Edit(() => { Index = i; Bars[i] = Bar with { Roman = step.Degree }; Selected = 0; });
        PreviewChord();
    }

    private void DrawIdeas()
    {
        double dy = H / 3.65, mid = H / 2 + 17;
        double big = Math.Clamp(dy * .78, 54, 94), small = Math.Clamp(dy * .53, 43, 65);
        var points = WindowBars.Select((i) => new Point(X(i), mid + Math.Sin(i * 2.35) * 8)).ToList();
        for (int j = 0; j < 90; j++)
        {
            double d = j % 13 == 0 ? 3 : 1.6;
            Place(new Ellipse { Fill = Paint(Accent, .24 + j % 7 * .06), IsHitTestVisible = false }, W * (j * 41.735 % 100) / 100, 40 + (H - 45) * (j * j * 3.153 % 100) / 100, d, d);
        }
        var line = new List<Point>(points);
        line.Insert(0, new(0, mid + 16)); line.Add(new(W, mid - 20));
        for (int k = -9; k <= 9; k++)
            Curve(line.Select((p, j) => new Point(p.X, p.Y + (j % 2 == 0 ? 2.7 : 1.3) * k)).ToList(), k == 0 ? Mint : Accent, k == 0 ? 2.4 : 1, k == 0 ? 1 : .14);
        foreach (int i in WindowBars)
        {
            bool locked = Bars[i].Locked;
            double x = X(i), y = points[i - First].Y;
            var pin = Btn($"{i + 1:00}", _ => ToggleLock(i), locked, locked ? Lock : Unlock);
            pin.ToolTip = locked ? "Разрешить замену" : "Сохранить при новой генерации";
            Place(pin, x, 19, 84, 36);
            if (!locked) Segment(x, mid - dy, x, mid + dy, Accent, .4);
            Place(new Ellipse { Stroke = Paint(i == Index ? Mint : Accent, .65), StrokeThickness = i == Index ? 2 : 1, IsHitTestVisible = false }, x, y, big + 13, big + 13);
            if (i < WindowBars.Last()) Place(Glyph(Arrow, size: 19, color: Mint), x + Cell / 2, mid - 14, 18, 16);
            var active = Orb(BarName(i), Bars[i].Roman, locked ? Mint : Accent, true, () => { Select(i); PreviewChord(); });
            active.ToolTip = "Текущий аккорд · прослушать";
            Place(active, x, y, big, big);
            foreach (bool contrast in new[] { false, true })
            {
                double yy = mid + (contrast ? dy : -dy);
                if (locked) { Label("Закреплён", x, yy); continue; }
                var candidate = Replacement(i, contrast);
                var shared = ComposerScore.Tones(candidate).Intersect(ComposerScore.Tones(Chord(i))).Select(n => roots[n]).ToArray();
                string hint = shared.Length == 0 ? "Без общих нот" : "Общие   " + string.Join(" · ", shared);
                var option = Orb(ComposerScore.Name(candidate), candidate.Degree, Accent, false, () => PickAlternative(i, candidate));
                option.ToolTip = $"Заменить {BarName(i)} на {ComposerScore.Name(candidate)} · {hint}";
                var arrow = Glyph(contrast ? "M4 13l8-8 8 8M12 5v15" : "M4 11l8 8 8-8M12 19V4", size: 12);
                Place(arrow, x, (yy + y) / 2 + (contrast ? 7 : -7), 13, 13);
                if (Cell > 180) Label(contrast ? "Контраст" : "Близкий", x + (contrast ? 1 : -1) * (small * .5 + 39), yy, 12, Dim, 76);
                Place(option, x, yy, small, small);
            }
        }
    }

    private void ToggleLock(int i) => Edit(() => { Index = i; Bars[i] = Bar with { Locked = !Bar.Locked }; });
    private void IdeaEditor()
    {
        bool any = Bars.Any(b => b.Locked);
        var guide = Txt("Нажмите на аккорд сверху или снизу для замены", 14, Dim);
        Layout(ContextBar, Pager(), guide,
            Btn(any ? "Снять замки" : "Закрепить начало", _ =>
            {
                if (!any) ToggleLock(0);
                else Edit(() => { for (int j = 0; j < Bars.Count; j++) Bars[j] = Bars[j] with { Locked = false }; });
            }, icon: Lock));
        Editor.Height = 68;
        var options = Row(Pick(styles[Score.Style], b => Choices(b, styles, Score.Style, i => Score.Style = i), Wave),
            Pick(moods[Score.Mood], b => Choices(b, moods, Score.Mood, i => Score.Mood = i), Spark),
            Variation(), Pick("Топ " + Score.TopK, SampleMenu));
        options.HorizontalAlignment = HorizontalAlignment.Center;
        Editor.Children.Add(options);
    }
}
