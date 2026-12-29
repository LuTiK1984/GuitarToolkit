using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace GuitarToolkit.UI;

public sealed class TempoRuler : Slider
{
    private int _origin;
    private double _start;
    private bool _dragged;
    private double Step => ActualWidth / 72;
    private Brush Ink(string key) => (Brush)FindResource(key);

    public TempoRuler()
    {
        Minimum = 30;
        Maximum = 300;
        SmallChange = 1;
        LargeChange = 10;
        Cursor = Cursors.ScrollWE;
        Template = new ControlTemplate(typeof(Slider));
        ValueChanged += (_, _) => InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        var accent = Ink("AccentBrush");
        var dim = Ink("MutedTextBrush");
        var ticks = Ink("TicksBrush");
        var face = new Typeface(TextElement.GetFontFamily(this), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        for (int i = -36; i <= 36; i++)
        {
            int mark = (int)Value + i;
            if (mark < Minimum || mark > Maximum) continue;
            double x = ActualWidth / 2 + i * Step;
            bool major = mark % 10 == 0;
            dc.PushOpacity(Math.Min(1, (36 - Math.Abs(i)) / 12d));
            dc.DrawRoundedRectangle(mark % 5 == 0 ? dim : ticks, null,
                new Rect(x - .8, 14, 1.6, major ? 24 : mark % 5 == 0 ? 17 : 10), .8, .8);
            if (major)
            {
                var text = new FormattedText(mark.ToString(), CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                    face, 13, i == 0 ? accent : dim, VisualTreeHelper.GetDpi(this).PixelsPerDip);
                dc.DrawText(text, new Point(x - text.Width / 2, 45));
            }
            dc.Pop();
        }
        dc.PushTransform(new TranslateTransform(ActualWidth / 2, 0));
        dc.DrawGeometry(accent, null, Geometry.Parse("M-6 2H6L2 9V41H-2V9Z"));
        dc.Pop();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        Focus();
        CaptureMouse();
        _origin = (int)Value;
        _start = e.GetPosition(this).X;
        _dragged = false;
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (!IsMouseCaptured) return;
        double distance = _start - e.GetPosition(this).X;
        if (Math.Abs(distance) > 3) _dragged = true;
        if (_dragged) Value = Math.Round(_origin + distance / Step);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (!IsMouseCaptured) return;
        if (!_dragged) Value = Math.Round(_origin + (_start - ActualWidth / 2) / Step);
        ReleaseMouseCapture();
        e.Handled = true;
    }

    internal void CancelDrag()
    {
        if (!IsMouseCaptured) return;
        Value = _origin;
        ReleaseMouseCapture();
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        Value += Math.Sign(e.Delta);
        e.Handled = true;
    }
}

internal sealed class BeatPulse : FrameworkElement
{
    public int Number { get; init; }
    public char Level { get; set; }
    public bool Active { get; set; }
    public bool Animate { get; set; }
    public bool Compact { get; init; }

    protected override void OnRender(DrawingContext dc)
    {
        var accent = (SolidColorBrush)FindResource("AccentBrush");
        bool strong = Level == '2';
        var ink = strong || Active ? accent : (Brush)FindResource("ToneTextBrush");
        double x = ActualWidth / 2, y = (ActualHeight - (Compact ? 25 : 24)) / 2;
        double scale = Active && Animate && SystemParameters.ClientAreaAnimation ? 1.08 : 1;
        double amplitude = ActualHeight * (strong ? .286 : Level == '1' ? .105 : 0) * scale;
        if (Active)
        {
            dc.PushOpacity(.17);
            dc.DrawEllipse(new RadialGradientBrush(accent.Color, Colors.Transparent), null,
                new Point(x, y), x, ActualHeight * .45);
            dc.Pop();
        }
        int count = Math.Clamp((int)(x / 3), 9, 36);
        var pen = new Pen(ink, Math.Clamp(x / count * (strong ? .68 : .51), 1, 3))
            { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        for (int i = -count; i <= count; i++)
        {
            double d = (double)Math.Abs(i) / count;
            double h = amplitude * Math.Exp(-d / (strong ? .29 : .18)) * (.46 + .54 * Math.Pow(Math.Cos(i * .55), 2));
            double px = x + i * x * .97 / count;
            dc.PushOpacity((1 - .88 * d) * (strong || Active ? 1 : Level == '0' ? .36 : .76));
            dc.DrawLine(pen, new Point(px, y - h), new Point(px, y + h));
            dc.Pop();
        }

        double size = Compact ? 13 : Math.Clamp(ActualHeight * .11, 16, 23);
        var center = new Point(x, ActualHeight - size * 1.1);
        if (Active) dc.DrawEllipse(accent, null, center, size, size);
        var face = new Typeface(TextElement.GetFontFamily(this), FontStyles.Normal,
            strong ? FontWeights.Bold : FontWeights.SemiBold, FontStretches.Normal);
        var text = new FormattedText(Number.ToString(), CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            face, size, Active ? (Brush)FindResource("DarkBrush") : ink, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        if (Level == '0') text.SetTextDecorations(TextDecorations.Strikethrough);
        dc.DrawText(text, new Point(x - text.Width / 2, center.Y - text.Height / 2));
    }
}
