using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using GuitarToolkit.Core.Models;
using GuitarToolkit.Core.DSP;
using GuitarToolkit.Core.Jam;

namespace GuitarToolkit.UI;

public partial class ComposerView
{
    private double W => Surface.ActualWidth;
    private double H => Surface.ActualHeight;
    private double LeftEdge => Page != 2 ? 0 : Alternative ? 38 : 18;
    private double Cell => (W - LeftEdge - (Page == 2 ? 12 : 0)) / VisibleCount;
    private double TimelineX(double bar) => LeftEdge + (bar - First) * Cell;
    private double X(int i) => TimelineX(i + .5);
    private IEnumerable<int> WindowBars => Enumerable.Range(First, VisibleCount);
    private Border? target;
    private const string DragKind = "GuitarToolkit.Composer.Cell";

    private void Place(FrameworkElement e, double x, double y, double w, double h)
    {
        e.Width = Math.Max(1, w); e.Height = Math.Max(1, h);
        Canvas.SetLeft(e, x - w / 2); Canvas.SetTop(e, y - h / 2); Surface.Children.Add(e);
    }

    private void Label(string text, double x, double y, int size = 13, string brush = Dim, double width = 120)
    {
        var label = Txt(text, size, brush);
        label.TextAlignment = TextAlignment.Center;
        label.IsHitTestVisible = false;
        Place(label, x, y, width, size * 1.6);
    }

    private void Segment(double x, double y, double x2, double y2, string brush = Dim, double opacity = .25, double thickness = 1)
    {
        Surface.Children.Add(new Line { X1 = x, Y1 = y, X2 = x2, Y2 = y2, Stroke = Paint(brush, opacity), StrokeThickness = thickness, IsHitTestVisible = false });
    }

    private void Curve(List<Point> pts, string brush, double width, double opacity, bool fill = false)
    {
        if (pts.Count < 2) return;
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(pts[0], fill, false);
            for (int i = 1; i < pts.Count; i++)
            {
                var a = pts[i - 1]; var b = pts[i];
                double d = (b.X - a.X) * .43;
                ctx.BezierTo(new(a.X + d, a.Y), new(b.X - d, b.Y), b, true, false);
            }
            if (fill) { ctx.LineTo(new(pts[^1].X, H), false, false); ctx.LineTo(new(pts[0].X, H), false, false); ctx.LineTo(pts[0], false, false); }
        }
        geo.Freeze();
        var c = ThemeManager.GetColor(brush);
        var fade = new LinearGradientBrush(c, Color.FromArgb(0, c.R, c.G, c.B), 90) { Opacity = .24 };
        Surface.Children.Add(new Path { Data = geo, Stroke = Paint(brush, opacity), StrokeThickness = width, Fill = fill ? fade : null, IsHitTestVisible = false });
    }

    private void DragSource(Button b, string value)
    {
        Point? down = null;
        b.PreviewMouseLeftButtonDown += (_, e) => down = e.GetPosition(Surface);
        b.PreviewMouseLeftButtonUp += (_, _) => down = null;
        b.PreviewMouseMove += (_, e) =>
        {
            if (down == null || e.LeftButton != MouseButtonState.Pressed || (e.GetPosition(Surface) - down.Value).Length < 7) return;
            down = null; b.ReleaseMouseCapture();
            try { DragDrop.DoDragDrop(b, new DataObject(DragKind, value), DragDropEffects.Move); }
            finally { ClearTarget(); }
        };
    }

    private void ClearTarget()
    {
        if (target != null) Surface.Children.Remove(target);
        target = null;
    }

    private int DropIndex(DragEventArgs e) => First + Math.Clamp((int)(e.GetPosition(Surface).X / Cell), 0, VisibleCount - 1);
    private void TrackDrop(object sender, DragEventArgs e)
    {
        if (Page != 0 || !e.Data.GetDataPresent(DragKind)) return;
        e.Effects = DragDropEffects.Move; e.Handled = true;
        ClearTarget();
        target = new Border { BorderBrush = Paint(Mint), BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(14), IsHitTestVisible = false };
        Place(target, X(DropIndex(e)), H / 2, Cell - 8, H - 4);
    }

    private void DropBar(object sender, DragEventArgs e)
    {
        ClearTarget();
        if (Page != 0 || e.Data.GetData(DragKind) is not string item) return;
        int j = DropIndex(e);
        if (int.TryParse(item, out int i) && i >= 0 && i < Bars.Count) Move(i, j);
        else if (Score.Palette.Any(t => t.Degree == item)) Edit(() => { Index = j; Bars[j] = Bar.WithDegree(item); });
        e.Handled = true;
    }

    private void DrawSurface()
    {
        Surface.Children.Clear();
        if (W < 100 || H < 100) return;
        if (Page == 1) { DrawIdeas(); return; }
        foreach (int i in WindowBars)
        {
            double x = X(i);
            if (i == Index) Place(new Border { Background = Paint(Accent, .055), CornerRadius = new CornerRadius(14), IsHitTestVisible = false }, x, H / 2, Cell - 5, H);
            if (i > First) Segment(x - Cell / 2, 8, x - Cell / 2, H - 8, Dim, .18);
            var b = Btn($"Такт {i + 1} · {BarName(i)}", _ => Select(i));
            b.Content = Fit(Row(Txt($"{i + 1:00}   ", 12, Dim), Txt(BarName(i), Page == 0 ? 34 : 24, i == Index ? Accent : Ink), Txt("   " + Degree(i), 16, Accent)));
            Place(b, x, Page == 0 ? 36 : 24, Cell - 12, Page == 0 ? 65 : 46);
            if (Page == 0) DragSource(b, i.ToString());
        }
        if (Page == 2) { DrawNotes(); return; }
        if (!Alternative) { Voices(); return; }
        foreach (int i in WindowBars)
        {
            var chord = Score.AtTick(i);
            var shape = chord == null ? null : ComposerAudio.Fingering(chord);
            if (shape == null || Score.Changes(i).Length > 1)
            {
                var list = new StackPanel();
                foreach (var change in Score.Changes(i))
                {
                    var c = JamChord.Parse(change.Symbol);
                    list.Children.Add(Txt(c?.Label ?? "Пауза", 20, Accent));
                    if (c != null) list.Children.Add(Txt(string.Join(" · ", JamTheory.ChordNotes(c)), 14));
                }
                var edit = Btn(BarName(i), _ => { Select(i); Host.HarmonyInput.OpenSession(Session, refresh: Refresh); });
                edit.Content = Fit(list);
                Place(edit, X(i), (H + 70) / 2, Cell - 5, H - 74);
                continue;
            }
            var board = new HarmonyBoard { IsHitTestVisible = false };
            board.Update(new BoardState(Settings, chord!.Root, roots, roots, NoteMode.Fingers, -1, null, null, -1, null), shape);
            var btn = Btn("Аппликатура " + BarName(i), _ => Select(i));
            btn.Content = board;
            double height = Math.Min(H - 74, Cell * 1.14);
            board.Width = height * .81; board.Height = height - 8;
            btn.Padding = new Thickness(0);
            Place(btn, X(i), (H + 70) / 2, Cell - 5, height);
        }
    }

    private static Viewbox Fit(UIElement child) => new() { Child = child, StretchDirection = StretchDirection.DownOnly, Margin = new(3) };

    private void Voices()
    {
        int[] prev = [0, 4, 7];
        var voicings = new List<(int Bar, double X, double Width, int[] Notes)>();
        for (int i = 0; i < First + VisibleCount; i++)
        foreach (var change in Score.Changes(i))
        {
            double x = TimelineX(i + (change.Beat + change.Length * .5) / Score.Beats);
            double width = Cell * change.Length / Score.Beats;
            if (JamChord.Parse(change.Symbol) is not { } chord)
            {
                if (i >= First) voicings.Add((i, x, width, []));
                continue;
            }
            var notes = chord.Intervals.Select(n => (n + chord.Root - Score.Root + 12) % 12).Order().ToArray();
            int[] candidate = Enumerable.Range(-1, 3).SelectMany(o => Enumerable.Range(0, notes.Length).Select(k =>
                Enumerable.Range(k, 3).Select(j => notes[j % notes.Length] + 12 * (o + j / notes.Length)).ToArray()))
                .MinBy(a => a.Select((n, j) => Math.Abs(n - prev[j]) + 2 * Math.Max(0, Math.Abs(n - 4) - 6)).Sum())!;
            if (i >= First) voicings.Add((i, x, width, candidate));
            prev = candidate;
        }
        double height = H - 140;
        for (int v = 0; v < 3; v++)
        {
            string color = v == 2 ? Mint : v == 1 ? Accent : "TextBrush";
            var pts = new List<Point>();
            void DrawLine()
            {
                if (pts.Count == 0) return;
                foreach (int offset in new[] { -7, -4, 4, 7 })
                    Curve(pts.Select(p => new Point(p.X, p.Y + offset)).ToList(), color, .8, .2);
                Curve(pts, color, 9, .09); Curve(pts, color, 2, .9);
                pts.Clear();
            }
            foreach (var (i, x, width, notes) in voicings)
            {
                if (notes.Length == 0) { DrawLine(); continue; }
                double y = 102 + height * (.5 - (notes[v] - 4) / 28.0 - (v - 1) * .14);
                if (pts.Count == 0) pts.Add(new(x - width / 2, y));
                pts.Add(new(x, y));
                int pitch = (Score.Root + notes[v] + 24) % 12;
                var b = Orb(roots[pitch], null, color, i == Index, () => Select(i));
                Panel.SetZIndex(b, 1);
                double size = Math.Min(37, width - 1);
                Place(b, x, y, size, size);
            }
            if (pts.Count > 0) pts.Add(new(W - 1, pts[^1].Y));
            DrawLine();
        }
    }

    private Button Orb(string label, string? sub, string color, bool active, Action action)
    {
        var b = Btn(label, _ => action());
        b.Padding = new Thickness(0); b.MinWidth = 0; b.MinHeight = 0;
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var top = Txt(label, sub == null ? 14 : active ? 25 : 17, active ? Base : Ink);
        top.HorizontalAlignment = HorizontalAlignment.Center; if (label.Length > 0) text.Children.Add(top);
        if (sub != null)
        {
            var bottom = Txt(sub, 12, active ? Base : Accent);
            bottom.HorizontalAlignment = HorizontalAlignment.Center; text.Children.Add(bottom);
        }
        var disk = new Border
        {
            CornerRadius = new CornerRadius(100),
            Background = Paint(active ? color : "PanelBrush"),
            BorderThickness = new Thickness(1.3),
            BorderBrush = Paint(color, active ? 1 : .65),
            Child = Fit(text)
        };
        b.Content = disk;
        b.SizeChanged += (_, _) => { disk.Width = Math.Max(1, Math.Min(b.ActualWidth, b.ActualHeight) - 3); disk.Height = Math.Max(1, Math.Min(b.ActualWidth, b.ActualHeight) - 3); };
        b.MouseEnter += (_, _) => disk.BorderBrush = Paint(Mint);
        b.MouseLeave += (_, _) => disk.BorderBrush = Paint(color, active ? 1 : .65);
        return b;
    }
}
