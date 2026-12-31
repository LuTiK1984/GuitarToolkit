using System.Windows;
using System.Windows.Media;

namespace GuitarToolkit.UI;

public sealed class JamLandscape : FrameworkElement
{
    private (int Genre, int Energy, int Density, int View) scene;
    public void Set(int g, int energy, int density, int view)
    {
        if (scene == (g, energy, density, view)) return;
        scene = (g, energy, density, view);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (scene.Genre < 0 || ActualHeight <= 0 || ActualWidth <= 0) return;
        var (g, energy, density, view) = scene;
        var rock = g is 1 or 2 or 3;
        var city = g is 5 or 6 or 9;
        var water = g is 7 or 8;
        var rand = new Random(8147);
        double R() => rand.NextDouble();
        var bg = ThemeManager.GetColor("AppBackgroundBrush");
        var accent = ThemeManager.GetColor("AccentBrush");
        Color[] tint = [Color.FromRgb(248,146,209),Colors.Coral,Colors.Tomato,Colors.Crimson,Colors.SandyBrown,
            Colors.LightSalmon,Colors.HotPink,Colors.Turquoise,Colors.CornflowerBlue,Colors.Orchid];
        Color Blend(Color a, Color b, double t) => Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
        var sun = Blend(accent, tint[g], rock ? .85 : .55);
        var glow = new SolidColorBrush(sun);
        var star = ThemeManager.GetBrush("MutedTextBrush");
        dc.PushTransform(new ScaleTransform(ActualWidth / 1600, ActualHeight / 330));
        dc.PushOpacity((view == 1 ? .58 : city ? .75 : 1) * (ThemeManager.CurrentTheme.IsLight ? .66 : 1));
        dc.PushOpacityMask(new LinearGradientBrush(new GradientStopCollection {
            new(Colors.Transparent,0),new(Color.FromArgb(110,255,255,255),.23),new(Colors.White,.55),
            new(Colors.White,.76),new(Colors.Transparent,1)}, 90));
        dc.DrawRectangle(new RadialGradientBrush(Color.FromArgb(128, sun.R, sun.G, sun.B), Colors.Transparent)
        { Center = new(.5, .76), GradientOrigin = new(.5, .76), RadiusY = .68, RadiusX = .56 }, null, new(0, 0, 1600, 330));
        for (int i = 0; i < 195; i++)
        {
            double x = R() * 1600, y = R() * 215, r = Math.Pow(R(), 3) * 1.3 + .36;
            dc.DrawEllipse(star, null, new(x, y), r, r);
            if (i % 18 == 0)
            {
                dc.DrawEllipse(star, null, new(x, y), .6, 5);
                dc.DrawEllipse(star, null, new(x, y), 4, .6);
            }
        }
        if (rock || city)
        {
            dc.PushOpacity(.095);
            for (int y = 100; y <= 253; y += 10) dc.DrawLine(new(glow, (y - 94) * .027), new(0, y), new(1600, y));
            if (rock) for (int i = 0; i < 16; i++) { double x = R() * 1600; dc.DrawLine(new(glow, R() * 3), new(x, 18), new(x - 160, 257)); }
            dc.Pop();
        }
        double[] depth = [.39, .28, .21, .12, .05];
        for (int k = 0; k < (water ? 4 : 5); k++)
        {
            var fill = new SolidColorBrush(Blend(bg, k < 2 ? sun : accent, depth[k]));
            var shape = new StreamGeometry();
            var detail = new StreamGeometry();
            using (var line = shape.Open())
            using (var extras = detail.Open())
            {
                line.BeginFigure(new(-8, 355), true, true);
                double noise = 0;
                for (double x = -8; x < 1616;)
                {
                    double d = Math.Abs(800 - x) / 800;
                    double dx = city ? 9 + Math.Round(R() * 28) : water ? 4 : 3;
                    noise = noise * .91 + (R() - .5) * (water ? .4 : rock ? 8 : 3.4);
                    double y = 205 + k * 20 - (water ? 40 : rock ? 134 : 91) * Math.Pow(d, .7) + noise +
                        (12 + energy * .14) * Math.Sin(x * .012 + k * 4) * (d + .24) + Math.Sin(x * .024 + 2 * k) * d * 10;
                    if (rock) y += Math.Asin(Math.Sin(x * .037 + k)) * d * 30;
                    if (city) y -= Math.Round(R() * 94) * d;
                    line.LineTo(new(x, y), true, false);
                    if (city)
                    {
                        line.LineTo(new(x + dx, y), true, false);
                        for (int a = 4; a < dx - 3; a += 6) for (int b = 5; b < 45; b += 8) if (R() > .71)
                                {
                                    extras.BeginFigure(new(x + a, y + b), false, false);
                                    extras.LineTo(new(x + a + 2, y + b), true, false);
                                }
                    }
                    else if (!water && k >= 2 && R() < density / 110d)
                    {
                        double h = (Math.Pow(R(), 2) * .9 + .1) * (k - 1) * 15 * (d + .15);
                        extras.BeginFigure(new(x, y - h), true, true);
                        extras.LineTo(new(x + h * .16, y + 4), false, false);
                        extras.LineTo(new(x - h * .16, y + 4), false, false);
                    }
                    x += dx;
                }
                line.LineTo(new(1630, 355), false, false);
            }
            var edge = new SolidColorBrush(sun) { Opacity = .32 };
            dc.DrawGeometry(fill, new Pen(edge, 1), shape);
            dc.DrawGeometry(city ? null : fill, city ? new Pen(edge, 2) : null, detail);
        }
        if (!city && !rock)
        {
            dc.DrawRectangle(new SolidColorBrush(bg) { Opacity = .5 }, null, new(0, 248, 1600, 85));
            dc.PushOpacity(.27);
            for (int i = 0; i < 350; i++)
            {
                double y = 248 + R() * 74, x = 800 + (R() - .5) * (R() > .5 ? 1600 : (y - 240) * 7 + 150);
                dc.DrawLine(new(glow, .3 + R() * 1.5), new(x, y), new(x + R() * 50, y));
            }
            dc.Pop();
        }
        dc.Pop(); dc.Pop(); dc.Pop();
    }
}

public sealed class JamDial : FrameworkElement
{
    double phase;
    public int Beats { get; set; }
    public void Update(double fraction) { phase = fraction; InvalidateVisual(); }

    protected override void OnRender(DrawingContext dc)
    {
        double r = Math.Min(ActualWidth, ActualHeight) * .412;
        if (r < 10) return;
        Point center = new(ActualWidth / 2, ActualHeight / 2);
        Point At(double part, double radius) => new(center.X + radius * Math.Sin(part * Math.Tau), center.Y - radius * Math.Cos(part * Math.Tau));
        var accent = ThemeManager.GetBrush("AccentBrush");
        var mint = ThemeManager.GetBrush("TargetBrush");
        dc.PushOpacity(.52);
        dc.DrawEllipse(ThemeManager.GetBrush("AppBackgroundBrush"), new Pen(accent, 2), center, r, r);
        var tick = new Pen(accent, 1);
        for (int j = 0; j < 80; j++) dc.DrawLine(tick, At(j / 80d, r + 6), At(j / 80d, r + (j % 5 == 0 ? 13 : 9)));
        dc.Pop();
        var path = new StreamGeometry();
        using (var line = path.Open())
        {
            line.BeginFigure(At(0, r), false, false);
            line.ArcTo(At(phase, r), new(r, r), 0, phase > .5, SweepDirection.Clockwise, true, false);
        }
        dc.DrawGeometry(null, new(mint, 3), path);
        for (int j = 0; j < Beats; j++) dc.DrawEllipse(accent, null, At(j / (double)Beats, r), 2, 2);
        dc.DrawEllipse(mint, null, At(phase, r), 4.5, 4.5);
    }
}
