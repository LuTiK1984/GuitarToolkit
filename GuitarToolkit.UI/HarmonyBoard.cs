using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Input;
using System.Globalization;
using GuitarToolkit.Core.Models;
using GuitarToolkit.Core.Services;

namespace GuitarToolkit.UI;

internal enum NoteMode { Fingers, Notes, Degrees }
internal sealed record BoardState(UserSettings Options, int Root, string[] Notes, string[] Degrees, NoteMode Mode,
    int Highlight, int? Window, FretPoint[]? Route, int Step, Triad? Triad, IntervalMarkers? Interval = null, int[]? Character = null, bool DropD = false);

internal sealed record IntervalMarkers(FretPoint First, FretPoint Second, string FirstLabel, string SecondLabel, bool Together);

/// <summary>One drawing surface for chord charts, thumbnails and horizontal fretboards.</summary>
public sealed class HarmonyBoard : FrameworkElement
{
    private BoardState _state = null!;
    private GuitarFingering? _shape;
    private readonly List<(Point Center, double Radius, int Value, string Hint)> _targets = [];
    private Matrix _toBoard;
    private bool _mini;
    private bool _neck;
    private Typeface _face = null!;
    private UserSettings Options => _state.Options;
    private bool Simple => _mini || Options.FlatFretboard;
    internal event Action<int>? Picked;

    internal void Update(BoardState state, GuitarFingering? shape, bool neck = false, bool mini = false)
    {
        _state = state;
        _shape = shape;
        _mini = mini;
        _neck = neck;
        IsHitTestVisible = !mini;
        InvalidateVisual();
    }

    private Brush Ink(string key) => (Brush)FindResource(key);
    private Brush Accent => Ink("AccentBrush");
    private Brush Root => Ink("TargetBrush");
    private Brush Wire => Ink("TicksBrush");
    private Brush Dim => Ink("MutedTextBrush");

    private void Label(DrawingContext dc, Point at, string text, double size, Brush brush)
    {
        var label = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            _face, size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawText(label, new Point(at.X - label.Width / 2, at.Y - label.Height / 2));
    }

    protected override void OnRender(DrawingContext dc)
    {
        _targets.Clear();
        if (_state == null || ActualHeight <= 0 || ActualWidth <= 0) return;
        _face = new Typeface(TextElement.GetFontFamily(this), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        int n = _state.Interval != null ? 12 : Math.Max(Options.FretCount, _shape?.Chord.Frets.Max() ?? 0);
        double width = _neck ? Math.Max(1030, n * 61 + 96) : 360;
        double height = _neck ? 354 : 419;
        if (_state.Interval != null) width = Math.Clamp(ActualWidth * height / ActualHeight, 1030, 1240);
        double scale = Math.Min(ActualWidth / width, ActualHeight / height);
        var m = new Matrix(scale, 0, 0, scale, (ActualWidth - scale * width) / 2, (ActualHeight - scale * height) / 2);
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        dc.PushTransform(new MatrixTransform(m));
        m.Invert();
        _toBoard = m;
        if (_neck) DrawNeck(dc, n, width);
        else if (_shape != null) DrawChart(dc, _shape);
        dc.Pop();
    }

    private void WireString(DrawingContext dc, int s, Point a, Point b)
    {
        double thickness = Simple ? (_mini ? 3 : 1.35) : s switch { 0 => 4.6, 1 => 3.8, 2 => 3.1, 3 => 2.1, 4 => 1.7, _ => 1.25 };
        Brush paint = Dim;
        if (!Simple && s < 3)
        {
            paint = new LinearGradientBrush
            {
                MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(),
                EndPoint = _neck ? new Point(2.8, -.7) : new Point(.7, 2.8),
                SpreadMethod = GradientSpreadMethod.Repeat,
                GradientStops = new GradientStopCollection
                {
                    new(((SolidColorBrush)Ink("WireBrush")).Color, 0),
                    new(((SolidColorBrush)Ink("ToneTextBrush")).Color, .45),
                    new(((SolidColorBrush)Wire).Color, 1)
                }
            };
        }
        dc.DrawLine(new Pen(paint, thickness), a, b);
    }

    private void Fret(DrawingContext dc, Point a, Point b, bool nut)
    {
        Brush brush = Simple ? Wire : new LinearGradientBrush(
            ((SolidColorBrush)Ink("ToneTextBrush")).Color, ((SolidColorBrush)Ink("WireBrush")).Color, _neck ? 0 : 90);
        dc.DrawLine(new Pen(nut ? Dim : brush, nut ? 9 : _mini ? 4 : Simple ? 1.5 : 3.2), a, b);
    }

    private void Bar(DrawingContext dc, Point a, Point b)
    {
        dc.PushOpacity(.68);
        dc.DrawLine(new Pen(Accent, _neck ? 20 : 24), a, b);
        dc.Pop();
    }

    private void Node(DrawingContext dc, Point p, double radius, int pitch, int s, int fret,
        bool ghost = false, bool fade = false, int step = -1)
    {
        bool chosen = step >= 0 ? step == _state.Step : pitch == _state.Highlight;
        bool outline = !chosen && (ghost || (!_mini && Options.OutlineNotes && pitch != _state.Root));
        var color = pitch == _state.Root ? Root : Accent;
        string label = _state.Mode switch
        {
            NoteMode.Fingers when _shape != null => fret == 0 ? "○" : _shape.Fingers[s].ToString(),
            NoteMode.Degrees => step >= 0 && step == _state.Route!.Length - 1 ? "8" : _state.Degrees[pitch],
            _ => _state.Notes[pitch]
        };
        dc.PushOpacity(fade || (_state.Highlight >= 0 && !chosen) ? .19 : ghost && !chosen ? .72 : 1);
        if (_state.Character?.Contains(pitch) == true)
            dc.DrawEllipse(null, new Pen(JamNeck.Amber, 2), p, radius + 1.5, radius + 1.5);
        if (chosen) dc.DrawEllipse(null, new Pen(color, 1.6), p, radius + 5, radius + 5);
        dc.DrawEllipse(outline ? Ink("PanelBrush") : color, new Pen(outline ? color : Ink("AppBackgroundBrush"), 1.5), p, radius, radius);
        if (!_mini)
        {
            Label(dc, p, label, radius * (label.Length switch { 1 => 1.04, 2 => .82, _ => .69 }), outline ? color : Ink("DarkBrush"));
            string finger = _shape?.Fingers[s] switch
            {
                '1' => "Указательный · ", '2' => "Средний · ", '3' => "Безымянный · ", '4' => "Мизинец · ", _ => ""
            };
            _targets.Add((p, radius + 2, step >= 0 ? step : pitch,
                $"{(ghost ? "" : finger)}{_state.Notes[pitch]} · {6 - s}-я струна · {(fret == 0 ? "открытая" : $"лад {fret}")}"));
        }
        dc.Pop();
    }

    private void DrawChart(DrawingContext dc, GuitarFingering shape)
    {
        int start = shape.Chord.BaseFret;
        double X(int s) => 55 + (Options.LeftHanded ? 5 - s : s) * 50;
        double Y(int f) => 53 + (f - start + .5) * 64;
        double edge = Simple ? 55 : 37;
        if (!Simple) dc.DrawRoundedRectangle(Ink("PanelBrush"), new Pen(Ink("KnobEdgeBrush"), 1), new Rect(37, 53, 286, 320), 4, 4);
        for (int i = 0; i <= 5; i++)
        {
            double y = 53 + i * 64;
            Fret(dc, new(edge, y), new(360 - edge, y), start == 1 && i == 0);
            if (i == 5 || _mini) continue;
            int fret = start + i;
            Label(dc, new(Options.LeftHanded ? 342 : 18, Y(fret)), fret.ToString(), 15, Dim);
            if (!Simple && fret % 12 is 0 or 3 or 5 or 7 or 9)
            {
                if (fret % 12 == 0)
                {
                    dc.DrawEllipse(Ink("WireBrush"), null, new(105, Y(fret)), 6, 6);
                    dc.DrawEllipse(Ink("WireBrush"), null, new(255, Y(fret)), 6, 6);
                }
                else dc.DrawEllipse(Ink("WireBrush"), null, new(180, Y(fret)), 6, 6);
            }
        }
        for (int s = 0; s < 6; s++)
        {
            double x = X(s);
            int f = shape.Chord.Frets[s], pitch = shape.Pitch(s);
            WireString(dc, s, new(x, 53), new(x, 373));
            var ink = pitch == _state.Root ? Root : Dim;
            var pen = new Pen(ink, _mini ? 5 : 2.3);
            dc.PushOpacity(_state.Highlight >= 0 && _state.Highlight != pitch ? .3 : 1);
            if (f < 0)
            {
                dc.DrawLine(pen, new(x - 7, 17), new(x + 7, 31));
                dc.DrawLine(pen, new(x - 7, 31), new(x + 7, 17));
            }
            if (f == 0)
            {
                dc.DrawEllipse(null, pen, new(x, 24), 8, 8);
                _targets.Add((new(x, 24), 15, pitch, $"{_state.Notes[pitch]} · открытая струна"));
            }
            if (!_mini)
            {
                var labels = _state.Mode == NoteMode.Degrees ? _state.Degrees : _state.Notes;
                Label(dc, new(x, 400), f < 0 ? "–" : labels[pitch], 17, ink);
            }
            dc.Pop();
        }
        foreach (var b in shape.Bars) Bar(dc, new(X(b.First), Y(b.Fret)), new(X(b.Last), Y(b.Fret)));
        for (int s = 0; s < 6; s++)
        {
            int fret = shape.Chord.Frets[s];
            if (fret > 0) Node(dc, new(X(s), Y(fret)), 20, shape.Pitch(s), s, fret);
        }
    }

    private void DrawNeck(DrawingContext dc, int count, double width)
    {
        double span = width - 102;
        double Mirror(double x) => Options.LeftHanded ? width - x : x;
        double FretX(int f) => Mirror(76 + span * (1 - Math.Pow(2, -f / 31d)) / (1 - Math.Pow(2, -count / 31d)));
        double X(int f) => f == 0 ? Mirror(36) : (FretX(f - 1) + FretX(f)) / 2;
        double Y(int s) => 270 - s * 44;
        double radius = count == 12 ? 17 : 15;
        if (!Simple)
            dc.DrawRectangle(Ink("PanelBrush"), new Pen(Ink("KnobEdgeBrush"), 1), new Rect(new Point(FretX(0), 30), new Point(FretX(count), 290)));
        if (_state.Window is int start)
        {
            var a = new Point(FretX(Math.Max(0, start - 1)), 30);
            dc.DrawRectangle(Ink("KeyBrush"), new Pen(Wire, 1), new Rect(a, new Point(FretX(start + 4), 290)));
        }
        for (int f = 0; f <= count; f++)
        {
            Fret(dc, new(FretX(f), 30), new(FretX(f), 290), f == 0);
            if (f == 0)
            {
                if (_state.Interval != null) Label(dc, new(X(0), 320), "0", 16, Dim);
                continue;
            }
            bool dot = f % 12 is 0 or 3 or 5 or 7 or 9;
            if (dot)
            {
                dc.DrawEllipse(Ink("WireBrush"), null, new(X(f), f % 12 == 0 ? 116 : 160), 5, 5);
                if (f % 12 == 0) dc.DrawEllipse(Ink("WireBrush"), null, new(X(f), 204), 5, 5);
            }
            Label(dc, new(X(f), 320), f.ToString(), 16, dot ? Ink("ToneTextBrush") : Dim);
        }
        for (int s = 0; s < 6; s++)
        {
            WireString(dc, s, new(FretX(0), Y(s)), new(FretX(count), Y(s)));
            Label(dc, new(X(0), Y(s)), _shape?.Chord.Frets[s] == -1 ? "×" : ScaleLibrary.NoteNames[Harmony.OpenNote(s, _state.DropD) % 12], 16, Dim);
        }
        if (_state.Interval is { } pair)
        {
            var a = new Point(X(pair.First.Fret), Y(pair.First.String));
            var b = new Point(X(pair.Second.Fret), Y(pair.Second.String));
            Vector delta = b - a;
            double r = delta.Length < 50 ? 18 : 22;
            dc.DrawLine(new Pen(Ink("AppBackgroundBrush"), 7), a, b);
            dc.DrawLine(new Pen(Accent, 2.5), a, b);
            if (!pair.Together && delta.Length > 60)
            {
                var middle = a + delta / 2;
                delta.Normalize();
                var side = new Vector(-delta.Y, delta.X) * 6;
                foreach (var tip in new[] { side, -side })
                    dc.DrawLine(new Pen(Accent, 2.3), middle + delta * 4, middle - delta * 4 + tip);
            }
            void Mark(Point p, Brush color, string text)
            {
                dc.DrawEllipse(Ink("AppBackgroundBrush"), new Pen(color, 1.4), p, r + 2, r + 2);
                dc.DrawEllipse(color, null, p, r, r);
                Label(dc, p, text, r * (text.Length == 3 ? .64 : text.Length == 2 ? .82 : 1), Ink("DarkBrush"));
            }
            Mark(a, Accent, pair.FirstLabel);
            Mark(b, Root, pair.SecondLabel);
            return;
        }
        if (_state.Route is { } route)
        {
            Point At(FretPoint p) => new(X(p.Fret), Y(p.String));
            for (int i = 1; i < route.Length; i++)
            {
                var pen = i <= _state.Step ? new Pen(Root, 3) : new Pen(Accent, 2) { DashStyle = DashStyles.Dash };
                dc.DrawLine(pen, At(route[i - 1]), At(route[i]));
            }
            for (int i = 0; i < route.Length; i++)
                Node(dc, At(route[i]), radius, route[i].Pitch, route[i].String, route[i].Fret, i > _state.Step, step: i);
            return;
        }
        if (_shape != null)
            foreach (var b in _shape.Bars) Bar(dc, new(X(b.Fret), Y(b.First)), new(X(b.Fret), Y(b.Last)));
        for (int s = 0; s < 6; s++)
        for (int f = 0; f <= count; f++)
        {
            int pitch = new FretPoint(s, f, _state.DropD).Pitch;
            if (_state.Notes[pitch] == null) continue;
            bool other = _shape != null && _shape.Chord.Frets[s] != f;
            if (other && _state.Mode == NoteMode.Fingers) continue;
            bool dim = (_state.Window is int first && (f < first || f > first + 4)) ||
                       (_state.Triad != null && !_state.Triad.Pitches.Contains(pitch));
            Node(dc, new(X(f), Y(s)), other || dim ? radius - 2 : radius, pitch, s, f, other || dim, dim && _state.Highlight < 0);
        }
    }

    private (Point Center, double Radius, int Value, string Hint) Hit(MouseEventArgs e)
    {
        var point = _toBoard.Transform(e.GetPosition(this));
        return _targets.FirstOrDefault(t => (point - t.Center).Length <= t.Radius);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var target = Hit(e);
        Cursor = target.Radius > 0 ? Cursors.Hand : Cursors.Arrow;
        if (!Equals(ToolTip, target.Hint)) ToolTip = target.Hint;
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        var target = Hit(e);
        if (target.Radius > 0) Picked?.Invoke(target.Value);
    }
}
