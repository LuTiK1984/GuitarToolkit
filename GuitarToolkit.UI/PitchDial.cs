using System.Globalization;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace GuitarToolkit.UI;

/// <summary>One drawing surface for the cent scale and the two ends of the string.</summary>
public sealed class PitchDial : FrameworkElement
{
    private readonly Geometry ZeroMarker = Geometry.Parse("M-6 100L0 108 6 100Z");
    private const double Step = 1.38 * Math.PI / 180;
    private double? _cents;
    private int _limit = 5;
    private bool _animate = true;
    private DrawingGroup? _scale;

    public void Update(double? cents, int limit, bool animate)
    {
        if (_limit != limit) _scale = null;
        if (_cents == cents && _limit == limit && _animate == animate) return;
        _cents = cents;
        _limit = limit;
        _animate = animate;
        InvalidateVisual();
    }

    public void RefreshPalette()
    {
        _scale = null;
        InvalidateVisual();
    }

    private SolidColorBrush Brush(string key) => (SolidColorBrush)FindResource(key);
    private static Point At(double cents, double r) =>
        new(r * Math.Sin(cents * Step), 376 - r * Math.Cos(cents * Step));

    private static Pen Line(Brush brush, double width) =>
        new(brush, width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };

    private static StreamGeometry Arc(double from, double to, double radius)
    {
        var path = new StreamGeometry();
        using var ctx = path.Open();
        ctx.BeginFigure(At(from, radius), false, false);
        ctx.ArcTo(At(to, radius), new Size(radius, radius), 0, false, SweepDirection.Clockwise, true, false);
        return path;
    }

    private DrawingGroup DrawScale()
    {
        var group = new DrawingGroup();
        using (var dc = group.Open())
        {
            var target = Brush("TargetBrush");
            var text = Brush("TextBrush");
            var muted = Brush("MutedTextBrush");
            var fine = Brush("TicksBrush");
            var face = new Typeface(TextElement.GetFontFamily(this), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
            double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            dc.PushOpacity(.58);
            dc.DrawGeometry(null, Line(fine, 1.4), Arc(-50, 50, 285));
            dc.Pop();
            dc.PushOpacity(.14);
            dc.DrawGeometry(null, new Pen(target, 34), Arc(-_limit, _limit, 298));
            dc.Pop();
            dc.DrawGeometry(null, Line(target, 3), Arc(-_limit, _limit, 284));
            for (int i = -50; i <= 50; i++)
            {
                bool major = i % 10 == 0;
                bool edge = Math.Abs(i) == _limit;
                var color = i == 0 ? text : Math.Abs(i) <= _limit ? target : major ? text : i % 5 == 0 ? muted : fine;
                double length = edge ? 315 : major ? 317 : i % 5 == 0 ? 310 : 302;
                dc.DrawLine(Line(color, major ? 2.2 : edge ? 1.9 : 1.3), At(i, edge ? 284 : 293), At(i, length));
                if (!major) continue;
                var label = new FormattedText(i.ToString("+0;−0;0"), CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight, face, 14, i == 0 ? text : muted, dpi);
                Point pos = At(i, 343);
                dc.DrawText(label, new Point(pos.X - label.Width / 2, pos.Y - label.Height / 2));
            }
        }
        group.Freeze();
        return group;
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        RefreshPalette();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double scale = Math.Min(ActualHeight / 440, ActualWidth / 760);
        if (scale <= 0) return;
        dc.PushTransform(new TranslateTransform(ActualWidth / 2, (ActualHeight - 440 * scale) / 2));
        dc.PushTransform(new ScaleTransform(scale, scale));
        dc.DrawDrawing(_scale ??= DrawScale());
        if (_cents == null || Math.Abs(_cents.Value) > _limit)
            dc.DrawGeometry(Brush("TextBrush"), null, ZeroMarker);
        if (_cents is double cents)
        {
            double pos = Math.Clamp(cents, -50, 50);
            bool tuned = Math.Abs(cents) <= _limit;
            var tone = Brush(tuned ? "TargetBrush" : cents < 0 ? "AccentBrush" : "SharpBrush");
            double bend = tuned ? 0 : -Math.Sign(pos) * 77 * Math.Pow((Math.Abs(pos) - _limit) / (50 - _limit), .66);
            DrawString(dc, tone.Color, ActualWidth / (2 * scale), bend);

            if (_animate)
            {
                for (int i = Math.Max(-50, (int)pos - 6); i <= Math.Min(50, (int)pos + 6); i++)
                {
                    if (Math.Abs(i - pos) > 6 || (!tuned && Math.Abs(i) <= _limit)) continue;
                    double amount = .5 + .5 * Math.Cos(Math.PI * (i - pos) / 6);
                    dc.DrawLine(Line(tone, 1.3 + amount * 1.5), At(i, 293), At(i, 302 + 21 * amount));
                }
            }

            Point dot = At(pos, 285);
            dc.PushOpacity(.19);
            dc.DrawLine(Line(tone, 9), At(pos, 325), At(pos, 248));
            dc.DrawEllipse(tone, null, dot, 12, 12);
            dc.Pop();
            dc.DrawLine(Line(tone, 3.2), At(pos, 325), At(pos, 248));
            dc.DrawEllipse(Brush("DialDotBrush"), Line(tone, 2.6), dot, 5.6, 5.6);
        }
        dc.Pop();
        dc.Pop();
    }

    private static void DrawString(DrawingContext dc, Color tone, double halfWidth, double bend)
    {
        double reach = halfWidth - 128;
        var line = new StreamGeometry();
        using (var ctx = line.Open())
        {
            ctx.BeginFigure(new Point(-halfWidth, 302), false, false);
            ctx.BezierTo(new Point(-halfWidth + reach * .32, 302), new Point(-halfWidth + reach * .58, 302 + bend),
                new Point(-128, 302 + bend), true, false);
        }
        var gradient = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute,
            StartPoint = new Point(-halfWidth, 0), EndPoint = new Point(-128, 0) };
        void Stop(double at, byte alpha) => gradient.GradientStops.Add(
            new GradientStop(Color.FromArgb(alpha, tone.R, tone.G, tone.B), at));
        Stop(0, 22);
        if (bend < -12)
        {
            // Leave room for the end markings on the scale.
            double centre = Math.Clamp((halfWidth - 302) / reach, .2, .8);
            Stop(centre - .18, 184);
            Stop(centre, 28);
            Stop(centre + .18, 184);
        }
        else Stop(.5, 245);
        Stop(.85, 216);
        Stop(1, 0);
        for (int side = -1; side <= 1; side += 2)
        {
            dc.PushTransform(new ScaleTransform(side, 1));
            dc.PushOpacity(.09);
            dc.DrawGeometry(null, new Pen(gradient, 10), line);
            dc.Pop();
            dc.DrawGeometry(null, new Pen(gradient, 1.9), line);
            dc.Pop();
        }
    }
}
