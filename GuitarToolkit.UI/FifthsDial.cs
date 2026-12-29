using System.Globalization;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using GuitarToolkit.Core.Models;

namespace GuitarToolkit.UI;

public sealed class FifthsDial : FrameworkElement
{
    private CircleKey _key = CircleKey.All[0];
    private int _degree = -1, _tone = -1, _hover = -1;
    private CircleKey? _source;
    private int[]? _matches;
    private double _scale;
    private Typeface _font = null!;
    private readonly Geometry _star = Geometry.Parse("M0 -5Q.4 -.4 5 0Q.4 .4 0 5Q-.4 .4 -5 0Q-.4 -.4 0 -5Z");
    private bool _drag;
    private bool Home => _source == null && _matches == null;
    internal event Action<int>? PickKey;
    internal event Action<int>? PickDegree;

    internal void Update(CircleKey key, int degree, int tone, CircleKey? source, int[]? matches)
    {
        _key = key;
        _source = source;
        _matches = matches;
        _degree = degree;
        _tone = tone;
        InvalidateVisual();
    }

    private Brush Ink(string name) => (Brush)FindResource(name);
    private Brush Accent => Ink("AccentBrush");
    private Brush Mint => Ink("TargetBrush");
    private Brush Text => Ink("TextBrush");
    private Brush Edge => Ink("KnobEdgeBrush");
    private Brush Base => Ink("AppBackgroundBrush");

    private static Point At(double angle, double radius)
    {
        double a = angle * Math.PI / 180;
        return new(Math.Sin(a) * radius, -Math.Cos(a) * radius);
    }

    private static void Arc(StreamGeometryContext ctx, double angle, double r, SweepDirection direction)
        => ctx.ArcTo(At(angle, r), new Size(r, r), 0, false, direction, true, true);

    private static StreamGeometry Sector(double angle, double inner, double outer)
    {
        var path = new StreamGeometry();
        using (var ctx = path.Open())
        {
            double a = angle - 14.45, b = angle + 14.45;
            ctx.BeginFigure(At(a, outer), true, true);
            Arc(ctx, b, outer, SweepDirection.Clockwise);
            ctx.LineTo(At(b, inner), true, false);
            Arc(ctx, a, inner, SweepDirection.Counterclockwise);
        }
        path.Freeze();
        return path;
    }

    private void Label(DrawingContext dc, Point p, string s, double size, Brush brush, double dy = 0)
    {
        var text = new FormattedText(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            _font, size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawText(text, new Point(p.X - text.Width / 2, p.Y - text.Height / 2 + dy));
    }

    protected override void OnRender(DrawingContext dc)
    {
        _scale = Math.Min(ActualHeight, ActualWidth) / 620;
        if (_scale <= 0) return;
        _font = new Typeface(TextElement.GetFontFamily(this), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        dc.PushTransform(new TranslateTransform(ActualWidth / 2, ActualHeight / 2));
        dc.PushTransform(new ScaleTransform(_scale, _scale));
        var edge = new Pen(Edge, 1);
        dc.DrawEllipse(Ink("SectionBrush"), edge, default, 266, 266);
        dc.DrawEllipse(null, edge, default, 272, 272);
        dc.DrawEllipse(null, edge, default, 303, 303);
        for (int i = 0; i < 240; i++)
        {
            if (i % 20 is < 3 or > 17) continue;
            bool large = i % 5 == 0;
            dc.DrawLine(large ? new Pen(Ink("TicksBrush"), 1) : edge, At(i * 1.5, large ? 290 : 296), At(i * 1.5, 301));
        }

        for (int i = 0; i < 12; i++)
        {
            var p = At(i * 30 + 15, 272);
            dc.PushTransform(new TranslateTransform(p.X, p.Y));
            dc.DrawGeometry(Ink("ToneTextBrush"), null, _star);
            dc.Pop();
            Label(dc, At(i * 30, 288), i == 0 ? "♮" : CircleOfFifths.GetKeySignatureText(i), 15,
                i == _key.Index ? Accent : Ink("MutedTextBrush"));
        }
        foreach (var k in CircleKey.All) DrawKey(dc, k);
        dc.DrawEllipse(Base, edge, default, 128, 128);
        dc.DrawEllipse(null, edge, default, 65, 65);
        if (Home) DrawDegrees(dc);
        if (_source != null) DrawTransition(dc, _source);
        if (_matches == null)
        {
            var arc = new StreamGeometry();
            using (var ctx = arc.Open())
            {
                ctx.BeginFigure(At(_key.Index * 30 - 12, 274), false, false);
                Arc(ctx, _key.Index * 30 + 12, 274, SweepDirection.Clockwise);
            }
            dc.DrawGeometry(null, new Pen(Accent, 3.5), arc);
            Label(dc, default, _key.Name, _key.Name.Length switch { 1 => 60, 2 => 48, _ => 38 }, _hover == 31 ? Accent : Text, -12);
            Label(dc, default, _key.Minor ? "минор" : "мажор", 17, Ink("ToneTextBrush"), 32);
        }
        else
        {
            Label(dc, default, _matches.Length.ToString(), 52, Text, -12);
            Label(dc, default, "найдено", 17, Accent, 32);
        }
        dc.Pop();
        dc.Pop();
    }

    private void DrawKey(DrawingContext dc, CircleKey k)
    {
        int angle = k.Index * 30;
        var chord = Home ? _key.Chords.FirstOrDefault(c => c.Slot == k.Slot) : null;
        bool active = _matches == null && _key == k;
        bool marked = _matches?.Contains(k.Slot) ?? (_key.Relative == k.Slot || k == _source ||
            _degree >= 0 && _key.Chords[_degree].Slot == k.Slot);
        bool near = _matches == null && Math.Abs(_key.Index - k.Index) is 1 or 11;
        Brush color = active ? Ink("DarkBrush") : marked ? Mint : k.Minor ? Ink("ToneTextBrush") : Text;
        Brush fill = active ? Accent : marked ? Mint : near ? Ink("KeyBrush") : k.Minor ? Base : Ink("SubtleBrush");
        Brush stroke = _hover == k.Slot ? Text : active ? Ink("ToneTextBrush") : marked ? Mint : near ? Ink("TicksBrush") : Edge;
        if (_matches != null && !marked && _hover != k.Slot) dc.PushOpacity(.48);
        var sector = k.Minor ? Sector(angle, 135, 199) : Sector(angle, 201, 264);
        if (marked && !active) dc.PushOpacity(.15);
        dc.DrawGeometry(fill, null, sector);
        if (marked && !active) dc.Pop();
        dc.DrawGeometry(null, new Pen(stroke, _hover == k.Slot ? 3 : marked || active ? 2 : 1), sector);
        var p = At(angle, k.Minor ? 166 : 233);
        if (chord == null) Label(dc, p, k.Name, k.Minor ? 21 : 30, color);
        else
        {
            Label(dc, p, chord.Name, k.Minor ? 20 : 25, color, -9);
            Label(dc, p, chord.Degree, 16, active || marked ? color : Accent, 14);
        }
        if (_matches != null && !marked && _hover != k.Slot) dc.Pop();
    }

    private void DrawDegrees(DrawingContext dc)
    {
        dc.DrawEllipse(null, new Pen(Edge, 1), default, 99, 99);
        for (int i = 0; i < 7; i++)
        {
            var chord = _key.Chords[i];
            var p = At(i * 360d / 7, 99);
            bool on = _degree == i || _tone >= 0 && chord.Pitches.Contains(_key.Pitches[_tone]);
            var pen = new Pen(_hover == i + 24 ? Text : on ? Mint : i == 0 ? Accent : Edge, _hover == i + 24 ? 2 : 1.3);
            dc.DrawEllipse(on ? Mint : Ink(i == 0 ? "KeyBrush" : "PanelBrush"), pen, p, 25, 25);
            Label(dc, p, chord.Degree, 14, on ? Ink("DarkBrush") : Accent, -10);
            Label(dc, p, chord.Name, 16, on ? Ink("DarkBrush") : Text, 8);
        }
    }

    private void DrawTransition(DrawingContext dc, CircleKey source)
    {
        int delta = (_key.Index - source.Index + 12) % 12;
        if (delta > 6) delta -= 12;
        var a = At(source.Index * 30, 106);
        var b = At(_key.Index * 30, 106);
        if (delta != 0)
        {
            var path = new StreamGeometry();
            using (var ctx = path.Open())
            {
                ctx.BeginFigure(a, false, false);
                Arc(ctx, _key.Index * 30, 106, delta > 0 ? SweepDirection.Clockwise : SweepDirection.Counterclockwise);
            }
            dc.DrawGeometry(null, new Pen(Mint, 2.5) { DashStyle = DashStyles.Dash }, path);
        }
        dc.DrawEllipse(Mint, null, a, 5, 5);
        dc.DrawEllipse(Accent, null, b, 5, 5);
    }

    private int Hit(MouseEventArgs e)
    {
        if (_scale <= 0) return -1;
        var v = (e.GetPosition(this) - new Point(ActualWidth / 2, ActualHeight / 2)) / _scale;
        if (v.Length is >= 134 and <= 305)
            return (int)Math.Round((Math.Atan2(v.X, -v.Y) * 6 / Math.PI + 12)) % 12 + (v.Length < 200 ? 12 : 0);
        if (!IsMouseCaptured && Home)
            for (int i = 0; i < 7; i++)
                if ((v - (Vector)At(i * 360d / 7, 99)).Length <= 26) return i + 24;
        return !IsMouseCaptured && v.Length <= 65 && _matches == null ? 31 : -1;
    }

    private void Hover(int id)
    {
        if (_hover == id) return;
        _hover = id;
        Cursor = id < 0 ? Cursors.Arrow : Cursors.Hand;
        ToolTip = id switch
        {
            < 0 => null,
            < 24 => CircleKey.All[id].Title,
            31 => "Параллельная тональность",
            _ => string.Join(" · ", _key.Chords[id - 24].Pitches.Select(p => _key.Notes[Array.IndexOf(_key.Pitches, p)]))
        };
        InvalidateVisual();
    }

    protected override void OnMouseMove(MouseEventArgs e) => Hover(Hit(e));
    protected override void OnMouseLeave(MouseEventArgs e) => Hover(-1);
    protected override void OnLostMouseCapture(MouseEventArgs e) { _drag = false; Hover(-1); }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        int hit = Hit(e);
        if (hit is >= 0 and < 24) _drag = CaptureMouse();
        else if (hit == 31) PickKey?.Invoke(_key.Relative);
        else if (hit >= 24) PickDegree?.Invoke(hit - 24);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (!_drag) return;
        int hit = Hit(e);
        ReleaseMouseCapture();
        if (hit is >= 0 and < 24) PickKey?.Invoke(hit);
    }
}
