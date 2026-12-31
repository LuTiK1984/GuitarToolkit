using System.Globalization;
using System.Windows;
using System.Windows.Media;
using AlphaTab.Model;

namespace GuitarToolkit.UI;

public sealed class TabNeck : FrameworkElement
{
    private const int MinimumFrets = 24;
    private Track? _track;
    private int _fretCount = MinimumFrets;
    private Beat? _beat;
    private int _shift;
    private bool _frets;

    // Keep the nut and every fret stationary through rests, seeks and loops.
    internal void SetTrack(Track track)
    {
        if (ReferenceEquals(_track, track)) return;
        _track = track;
        _beat = null;
        _fretCount = MinimumFrets;
        foreach (var staff in track.Staves.Where(s => !s.IsPercussion && s.Tuning.Count > 0))
        foreach (var bar in staff.Bars)
        foreach (var voice in bar.Voices)
        foreach (var beat in voice.Beats)
        foreach (var note in beat.Notes)
            if (!note.IsDead && note.String >= 1 && note.String <= staff.Tuning.Count)
                _fretCount = Math.Max(_fretCount, (int)note.Fret);
        InvalidateVisual();
    }

    internal void SetBeat(Beat? beat, int shift, bool frets)
    {
        if (beat != null && beat.Voice.Bar.Staff.Track != _track) return;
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
        var staff = _beat?.Voice.Bar.Staff ?? _track?.Staves.FirstOrDefault();
        var tuning = staff?.Tuning;
        if (staff == null || tuning == null || tuning.Count == 0 || staff.IsPercussion)
        {
            Label("Выбери дорожку с аппликатурой", ActualWidth / 2, ActualHeight / 2, dim);
            return;
        }
        const int left = 74;
        int n = tuning.Count;
        double dx = (ActualWidth - left - 4) / _fretCount, dy = Math.Min(33, (ActualHeight - 57) / Math.Max(1, n - 1));
        double h = dy * (n - 1), top = (ActualHeight - h - 15) / 2;
        dc.DrawRectangle(wood, null, new Rect(left, top - 12, _fretCount * dx, h + 24));
        for (int fret = 0; fret <= _fretCount; fret++)
        {
            double x = left + fret * dx;
            dc.DrawLine(new Pen(fret == 0 ? ink : dim, fret == 0 ? 5 : 1.75), new Point(x, top - 12), new Point(x, top + h + 12));
            if (fret == 0) continue;
            Label(fret.ToString(), x - dx / 2, top + h + 25, _beat?.Notes.Any(v => v.Fret == fret) == true ? mint : dim, Math.Min(13, dx * .6));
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
                if (note.String < 1 || note.String > n || note.IsDead || note.Fret < 0 || note.Fret > _fretCount) continue;
                double x = note.Fret == 0 ? 45 : left + (note.Fret - .5) * dx, y = top + (n - note.String) * dy;
                double r = Math.Min(dx * .46, Math.Clamp(dy * .51, 9, 17));
                dc.DrawEllipse(active ? mint : wood, active ? null : new Pen(accent, 1.8) { DashStyle = DashStyles.Dash }, new Point(x, y), r, r);
                Label(_frets ? note.Fret.ToString() : TabPlayerView.Pitch(note.RealValue + _shift), x, y, active ? ThemeManager.GetBrush("DarkBrush") : accent, Math.Min(14, r));
            }
        }
        Mark(_beat?.NextBeat, false);
        Mark(_beat, true);
    }
}
