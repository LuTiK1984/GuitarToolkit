using System.Globalization;
using System.Windows;
using System.Windows.Media;
using AlphaTab.Model;

namespace GuitarToolkit.UI;

public sealed class TabNeck : FrameworkElement
{
    private Beat? _beat;
    private int _shift;
    private bool _frets;

    internal void SetBeat(Beat? beat, int shift, bool frets)
    {
        _beat = beat;
        _shift = shift;
        _frets = frets;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if (ActualWidth < 150 || ActualHeight < 60) return;
        var ink = ThemeManager.GetBrush("TextBrush");
        var dim = ThemeManager.GetBrush("MutedTextBrush");
        var mint = ThemeManager.GetBrush("TargetBrush");
        var accent = ThemeManager.GetBrush("AccentBrush");
        var wood = ThemeManager.GetBrush("SectionBrush");
        void Label(string s, double x, double y, Brush brush, double size = 13)
        {
            var text = new FormattedText(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface((FontFamily)FindResource("StudioFont"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
                size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(text, new Point(x - text.Width / 2, y - text.Height / 2));
        }
        var tuning = _beat?.Voice.Bar.Staff.Tuning;
        if (_beat == null || tuning == null || tuning.Count == 0 || _beat.Voice.Bar.Staff.IsPercussion)
        {
            Label("Выбери дорожку с аппликатурой", ActualWidth / 2, ActualHeight / 2, dim);
            return;
        }
        const int left = 74;
        int n = tuning.Count, cells = Math.Clamp((int)(ActualWidth / 63), 7, 15);
        var next = _beat.NextBeat;
        int high = (int)_beat.Notes.Concat(next?.Notes ?? Array.Empty<Note>()).Select(x => x.Fret).DefaultIfEmpty().Max();
        int start = Math.Max(0, high - cells);
        double dx = (ActualWidth - left - 4) / cells, dy = Math.Min(33, (ActualHeight - 57) / Math.Max(1, n - 1));
        double h = dy * (n - 1), top = (ActualHeight - h - 15) / 2;
        dc.DrawRectangle(wood, null, new Rect(left, top - 12, cells * dx, h + 24));
        for (int i = 0; i <= cells; i++)
        {
            double x = left + i * dx;
            int fret = i + start;
            dc.DrawLine(new Pen(fret == 0 ? ink : dim, fret == 0 ? 5 : 1.75), new Point(x, top - 12), new Point(x, top + h + 12));
            if (i == 0) continue;
            Label(fret.ToString(), x - dx / 2, top + h + 25, _beat.Notes.Any(v => v.Fret == fret) ? mint : dim);
            if (fret % 12 is 0 or 3 or 5 or 7 or 9)
                foreach (double p in fret % 12 == 0 ? new[] { .25, .75 } : new[] { .5 })
                    dc.DrawEllipse(ThemeManager.GetBrush("KeyBrush"), null, new Point(x - dx / 2, top + p * h), 6, 6);
        }
        for (int i = 0; i < n; i++)
        {
            double y = top + dy * i;
            Label(TabPlayerView.Pitch(tuning[i] + _shift), 13, y, dim);
            dc.DrawLine(new Pen(ThemeManager.GetBrush("TicksBrush"), 1 + i * .54), new Point(left, y), new Point(ActualWidth - 4, y));
            if (i >= n - 3) dc.DrawLine(new Pen(dim, 1 + i * .5) { DashStyle = new DashStyle([.55, .65], 0) }, new Point(left, y), new Point(ActualWidth - 4, y));
        }
        void Mark(Beat? b, bool active)
        {
            if (b == null) return;
            foreach (var note in b.Notes)
            {
                if (note.String < 1 || note.String > n || note.IsDead || note.Fret < 0 || note.Fret > 0 && note.Fret <= start) continue;
                double x = note.Fret == 0 ? 45 : left + (note.Fret - start - .5) * dx, y = top + (n - note.String) * dy, r = Math.Clamp(dy * .51, 9, 17);
                dc.DrawEllipse(active ? mint : wood, active ? null : new Pen(accent, 1.8) { DashStyle = DashStyles.Dash }, new Point(x, y), r, r);
                Label(_frets ? note.Fret.ToString() : TabPlayerView.Pitch(note.RealValue + _shift), x, y, active ? ThemeManager.GetBrush("DarkBrush") : accent, Math.Min(14, r));
            }
        }
        Mark(next, false);
        Mark(_beat, true);
    }
}
