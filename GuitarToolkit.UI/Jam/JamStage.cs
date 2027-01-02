using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using GuitarToolkit.Core.Jam;

namespace GuitarToolkit.UI;

public partial class JamView
{
    void DrawStage()
    {
        Stage.Children.Clear();
        Backdrop.Set(Opt.Landscape ? chart.Genre : -1, chart.Feel[0], chart.Feel[1], Opt.View);
        SectionName.Text = chart.Section(bar);
        BarName.Text = $"Такт {bar + 1} / {chart.Bars.Length}";
        double h = Math.Max(130, Stage.ActualHeight);
        var next = Following;
        System.Windows.Automation.AutomationProperties.SetHelpText(Stage, Current.Symbol + " → " + FollowingName);
        TextBlock Big(int i, double size, string brush = Ink)
        {
            var t = Txt(Part(i), Math.Min(size, 2.1 * size / Math.Max(2, Part(i).Length * .72)), brush);
            t.FontWeight = Opt.Landscape && chart.Genre is 7 or 8 ? FontWeights.Medium : FontWeights.ExtraBold;
            if (Opt.Landscape && chart.Genre is 1 or 2 or 3) t.RenderTransform = new SkewTransform(-9, 0);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            return t;
        }
        var name = new StackPanel();
        name.Children.Add(Big(bar, Math.Min(120, h * (Opt.View == 2 ? .155 : .255))));
        if (next != (bar, slot))
        {
            var label = Row(Glyph(Arrow, size: 16), Txt("  " + FollowingName, Math.Clamp(.067 * h, 14, 24), Dim));
            label.HorizontalAlignment = HorizontalAlignment.Center;
            name.Children.Add(label);
        }
        if (Opt.View == 0)
        {
            dial.Beats = Beats;
            Stage.Children.Add(dial);
            Place(Stage, name, HorizontalAlignment.Center);
        }
        else if (Opt.View == 1)
        {
            var belt = new UniformGrid { Columns = 7, Margin = new(28, 0, 28, 0) };
            int length = chart.Length;
            for (int d = -3; d <= 3; d++)
            {
                int i = bar + d;
                if (chart.Loop) i = chart.AtOffset(chart.Offset(bar) + d);
                if (i < 0 || i >= chart.Bars.Length || chart.Loop && (d < -(length - 1) / 2 || d > length / 2)) { belt.Children.Add(new Border()); continue; }
                int dist = Math.Abs(d);
                var b = Btn(Part(i), _ => Go(i));
                var number = Txt((i + 1).ToString(), 13, d == 0 ? Mint : Dim);
                number.HorizontalAlignment = HorizontalAlignment.Center;
                b.Content = new StackPanel { Children = { Big(i, Math.Min(h * .25, ActualWidth * .052) / (1 + dist * .68)), number } };
                b.Opacity = 1 - .12 * dist;
                belt.Children.Add(b);
            }
            Stage.Children.Add(belt);
        }
        else if (Opt.View == 2)
        {
            double length = Math.Min(h - 4, Stage.ActualWidth * .72);
            if (length < 60) return;
            var wheel = new Canvas { Width = length, Height = length };
            double mid = length * .5, r = length * .4;
            var orbit = new Ellipse { Width = 2 * r, Height = 2 * r, Stroke = ThemeManager.GetBrush(Accent) };
            Canvas.SetLeft(orbit, mid - r); Canvas.SetTop(orbit, mid - r); wheel.Children.Add(orbit);
            foreach (int i in PageBars)
            {
                double a = (i - pageStart) * Math.Tau / PageBars.Count(), size = length * .196;
                var b = Btn(Part(i), _ => Go(i));
                b.Padding = new Thickness(0);
                b.Content = new Border
                {
                    Width = size,
                    Height = size,
                    CornerRadius = new(size),
                    BorderThickness = new(1),
                    BorderBrush = ThemeManager.GetBrush(Accent),
                    Background = ThemeManager.GetBrush(i == bar ? Mint : "PanelBrush"),
                    Child = new Viewbox { StretchDirection = StretchDirection.DownOnly, Margin = new(3), Child = Txt(Part(i), Math.Clamp(size * .28, 12, 22), i == bar ? "DarkBrush" : Ink) }
                };
                Canvas.SetLeft(b, mid + r * Math.Sin(a) - size / 2); Canvas.SetTop(b, mid - r * Math.Cos(a) - size / 2); wheel.Children.Add(b);
            }
            Place(Stage, wheel, HorizontalAlignment.Center); Place(Stage, name, HorizontalAlignment.Center);
        }
        else
        {
            var groups = Row();
            foreach (int first in PageBars.Where(i => i == pageStart || chart.Sections.ContainsKey(i)))
            {
                int end = chart.Sections.Keys.Where(i => i > first).DefaultIfEmpty(chart.Bars.Length).Min() - 1;
                var group = new StackPanel();
                int sectionStart = chart.Sections.Keys.Where(i => i <= first).Max();
                var loop = Btn(chart.Section(first), _ => SetLoop(sectionStart, end, true), icon: RepeatIcon);
                loop.HorizontalAlignment = HorizontalAlignment.Left; loop.MaxWidth = 180;
                group.Children.Add(loop);
                var row = Row();
                foreach (int i in PageBars.Where(i => i >= first && i <= end))
                {
                    var b = Btn(Part(i), _ => Go(i), bar == i);
                    b.Content = Big(i, Math.Clamp(ActualWidth * .023, 19, 44), i == bar ? Mint : Ink);
                    b.Width = ActualWidth * .076; row.Children.Add(b);
                }
                group.Children.Add(row);
                groups.Children.Add(new Border { Child = group, Background = ThemeManager.GetBrush("PanelBrush"), Padding = new(10), CornerRadius = new(15), Margin = new(8) });
            }
            Place(Stage, new Viewbox { Child = groups, StretchDirection = StretchDirection.DownOnly, MaxWidth = ActualWidth * .8 }, HorizontalAlignment.Center);
        }
    }

    void DrawStrip()
    {
        Strip.Children.Clear();
        var row = new DockPanel();
        if (pageStart > 0) row.Children.Add(Symbol("Назад", Prev, _ => Go(pageStart - 1)));
        if (pageStart + 8 < chart.Bars.Length)
        {
            var next = Symbol("Дальше", Next, _ => Go(pageStart + 8));
            DockPanel.SetDock(next, Dock.Right); row.Children.Add(next);
        }
        var bars = new UniformGrid { Rows = 1 };
        foreach (int i in PageBars)
        {
            var cell = new Grid { Margin = new(3, 0, 3, 0) };
            var b = Btn("Такт " + (i + 1), _ => Go(i), i == bar);
            var symbols = Row();
            var parts = i == bar ? changes : JamNotation.Read(chart.Bars[i], BeatsAt(i));
            for (int k = 0; k < parts.Length; k++)
            {
                bool active = i == bar && k == slot;
                var text = Txt(parts[k].Symbol, Opt.View == 3 ? 17 : 25, active ? Mint : Ink);
                text.Margin = new(3, 0, 3, 0);
                if (active && parts.Length > 1) text.TextDecorations = TextDecorations.Underline;
                symbols.Children.Add(text);
            }
            b.Content = new Viewbox { StretchDirection = StretchDirection.DownOnly, Child = symbols };
            b.ToolTip = chart.Bars[i];
            b.Height = 53; b.HorizontalContentAlignment = HorizontalAlignment.Center;
            b.Padding = new(17, 0, 10, 0);
            cell.Children.Add(b);
            var num = Txt((i + 1).ToString(), 11, Dim); num.IsHitTestVisible = false; num.Margin = new(6, 5, 0, 0);
            num.VerticalAlignment = VerticalAlignment.Top; cell.Children.Add(num);
            var track = new Border { Height = 4, Background = ThemeManager.GetBrush("WireBrush"), VerticalAlignment = VerticalAlignment.Bottom };
            if (i == bar) track.Child = new Rectangle { Fill = ThemeManager.GetBrush(Mint), RenderTransform = progress };
            cell.Children.Add(track);
            if (!chart.Contains(i)) cell.Opacity = .45;
            bars.Children.Add(cell);
        }
        row.Children.Add(bars); Strip.Children.Add(row);
    }
}
