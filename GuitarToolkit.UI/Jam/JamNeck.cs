using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using GuitarToolkit.Core.Jam;

namespace GuitarToolkit.UI;

public sealed class JamNeck : FrameworkElement
{
    internal JamLesson Lesson = new(null, null, [], "");
    internal JamScale? Scale;
    internal JamPreferences Options = new();
    internal int FocusNote = -1;
    internal JamMove? Trace { get; private set; }
    internal bool Arrival { get; private set; }
    internal void Highlight(JamMove? move, bool arrival = false)
    {
        Trace = move;
        Arrival = arrival;
        System.Windows.Automation.AutomationProperties.SetHelpText(this, move == null ? "" :
            arrival ? $"Цель, струна {move.String + 1}, лад {move.End}" : move.Label);
        InvalidateVisual();
    }
    internal bool DropD { get; set; }
    internal event Action<int>? Pick;
    readonly List<(Point Center, double Radius, int Note)> targets = [];
    internal static Brush Amber => new SolidColorBrush(ThemeManager.CurrentTheme.IsLight ? Color.FromRgb(139, 65, 6) : Color.FromRgb(255, 206, 134));

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        Point p = e.GetPosition(this);
        foreach (var target in targets)
            if ((target.Center - p).Length <= target.Radius) { Pick?.Invoke(target.Note); return; }
        Pick?.Invoke(-1);
    }

    protected override void OnRender(DrawingContext dc)
    {
        targets.Clear();
        if (Scale == null || ActualWidth < 480 || ActualHeight < 90) return;
        double dx = (ActualWidth - 20) / 25, top = 18, dy = (ActualHeight - 57) / 5;
        double nut = dx + 14, r = Math.Min(19, Math.Min(dx * .38, dy * .44));
        double X(int fret) => nut + dx * (fret - .5);
        var ink = ThemeManager.GetBrush("TextBrush");
        var dim = ThemeManager.GetBrush("MutedTextBrush");
        var mint = ThemeManager.GetBrush("TargetBrush");
        var panel = ThemeManager.GetBrush("PanelBrush");
        var accent = ThemeManager.GetBrush("AccentBrush");
        var wire = ThemeManager.GetBrush("WireBrush");
        var on = ThemeManager.GetBrush("DarkBrush");
        var amber = Amber;
        var font = new Typeface((FontFamily)FindResource("StudioFont"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        void Text(string s, double x, double y, double size, Brush brush)
        {
            var text = new FormattedText(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, font, size, brush, dpi);
            dc.DrawText(text, new(x - text.Width / 2, y - text.Height / 2));
        }
        dc.DrawRectangle(Brushes.Transparent, null, new(RenderSize));
        for (int f = 0; f <= 24; f++)
        {
            double x = nut + f * dx;
            dc.DrawLine(new(f == 0 ? ink : wire, f == 0 ? 4 : 1.75), new(x, top - 9), new(x, top + dy * 5 + 9));
            bool mark = f > 0 && f % 12 is 0 or 3 or 5 or 7 or 9;
            if (mark)
            {
                if (f % 12 == 0) foreach (double j in new[] { 1.5, 3.5 }) dc.DrawEllipse(wire, null, new(X(f), top + j * dy), 4, 4);
                else dc.DrawEllipse(wire, null, new(X(f), top + 2.5 * dy), 4, 4);
            }
            Text(f.ToString(), X(f), ActualHeight - 11, 12, mark ? accent : dim);
        }
        string[] chromatic = ["1", "♭2", "2", "♭3", "3", "4", "♭5", "5", "♭6", "6", "♭7", "7"];
        for (int i = 0; i < 6; i++)
        {
            double y = top + i * dy;
            double thickness = 1.15 + i * .51;
            dc.DrawLine(new(wire, thickness), new(nut, y), new(ActualWidth - 6, y));
            var pen = new Pen(dim, i >= 3 ? thickness : .92);
            if (i >= 3) pen.DashStyle = new DashStyle([.36, .56], 0);
            dc.DrawLine(pen, new(nut, y), new(ActualWidth - 6, y));
            for (int f = 0; f <= 24; f++)
            {
                int n = (JamTheory.OpenString(i, DropD) + f) % 12;
                int k = Array.IndexOf(Scale.Pitches, n);
                bool hit = Trace != null && i == Trace.String && (f == Trace.End || !Arrival && f == Trace.Fret);
                bool active = Options.Show != 1 && Lesson.Chord?.Has(n) == true;
                bool next = Options.NextNotes && Lesson.Next?.Has(n) == true && !active;
                bool special = Options.Learn && Lesson.Options.Length > 0 && Options.Show != 2 && k >= 0 && Scale.Color[k];
                if (!hit && !active && !next && (k < 0 || Options.Show == 2))
                {
                    if (f == 0) Text(JamChord.Names[n], X(f), y, 12, dim);
                    continue;
                }
                var point = new Point(X(f), y);
                string label = k < 0 ? JamChord.Names[n] : Scale.Labels[k];
                if (!hit && Options.Labels == 1) label = k >= 0 ? Scale.Degrees[k] : chromatic[(12 + n - Scale.Pitches[0]) % 12];
                if (!hit && Options.Labels == 2) label = "";
                double radius = active || hit ? r : label.Length == 0 && !next ? r * .48 : r * .83;
                dc.PushOpacity(Trace != null ? hit ? 1 : .2 : FocusNote >= 0 && n != FocusNote ? .2 : active || special || next ? 1 : .72);
                Brush color = active ? n == Lesson.Chord!.Root ? mint : accent : next ? mint : dim;
                if (special || hit) dc.DrawEllipse(null, new(amber, 1.7), point, radius + 2, radius + 2);
                if (n == FocusNote) dc.DrawEllipse(null, new(ink, 1.6), point, radius + 3, radius + 3);
                dc.DrawEllipse(active ? color : panel, new Pen(color, next ? 1.7 : 1) { DashStyle = next ? DashStyles.Dash : DashStyles.Solid }, point, radius, radius);
                if (label.Length > 0) Text(label, point.X, y, Math.Min(active ? 14 : 12, r * (label.Length > 1 ? .9 : 1.04)), active ? on : ink);
                dc.Pop();
                targets.Add((point, radius + 2, n));
            }
        }
        if (!Arrival && Trace is { } move && move.Fret != move.End)
        {
            int d = Math.Sign(move.End - move.Fret);
            double y = top + dy * move.String, a = X(move.Fret) + d * (r + 3), b = X(move.End) - d * (r + 3);
            var pen = new Pen(amber, 2);
            dc.DrawLine(pen, new(a, y), new(b, y));
            foreach (int side in new[] { -1, 1 }) dc.DrawLine(pen, new(b, y), new(b - 5 * d, y + 4 * side));
        }
    }
}
