using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GuitarToolkit.Core.Models;

namespace GuitarToolkit.UI;

public partial class ComposerView
{
    private static readonly int[] Lengths = [1, 2, 4, 6, 8];
    private static string LengthName(int n) => n == 6 ? "1/4 с точкой" : 16 % n == 0 ? "1/" + 16 / n : n + "/16";
    private const string Keys = "AWSEDFTGYHUJ";
    private Action? cancelDrag;
    private static (int s, int f)? Position(int midi) =>
        Enumerable.Range(0, 6).Select(s => (s, f: midi - new FretPoint(s, 0).Midi)).Where(n => n.f >= 0 && n.f <= 24)
        .OrderBy(n => Math.Abs(n.f - 4)).Select(n => ((int, int)?)n).FirstOrDefault();

    private readonly Dictionary<ScoreNote, Button> noteButtons = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<int, Button> pianoKeys = [];
    private Button? sounding, litKey;
    private Brush? previousKeyBrush;
    private void HighlightNote(ScoreNote? note)
    {
        var next = note == null ? null : noteButtons.GetValueOrDefault(note);
        if (sounding == next) return;
        if (sounding != null) sounding.RenderTransform = Transform.Identity;
        sounding = next;
        if (litKey != null) litKey.Background = previousKeyBrush;
        litKey = note == null ? null : pianoKeys.GetValueOrDefault(note.Midi);
        if (litKey != null)
        {
            previousKeyBrush = litKey.Background;
            litKey.Background = Paint(Mint);
        }
        if (next != null)
        {
            next.RenderTransformOrigin = new Point(.5, .5);
            next.RenderTransform = new ScaleTransform(1.32, 1.32);
        }
    }

    private void DrawNotes()
    {
        HighlightNote(null);
        noteButtons.Clear();
        if (Alternative)
        {
            for (int j = 0; j < 6; j++)
            {
                double y = 80 + (H - 112) * j / 5;
                Segment(24, y, W, y, Ink, .5, 1 + j * .29);
                Label("EBGDAE"[j].ToString(), 10, y - 1, 12, Dim, 18);
            }
        }
        else for (int j = 0; j < 5; j++) Segment(0, 80 + (H - 112) * j / 4, W, 80 + (H - 112) * j / 4, Dim, .13);

        var notes = WindowBars.SelectMany(i => Bars[i].Notes.Select((n, j) => (i, j, n))).ToList();
        if (notes.Count == 0) { Label("Выберите такт и нажмите клавишу пианино", W / 2, H / 2, 16, Dim, 480); return; }
        var pitches = Bars.SelectMany(b => b.Notes).Select(n => n.Midi).ToArray();
        int min = pitches.Min(), max = pitches.Max();
        var points = new List<Point>();
        foreach (var (i, j, n) in notes)
        {
            double x = TimelineX(i + (double)n.Start / Score.Ticks);
            double y = Alternative ? 80 + (H - 112) * (5 - (Position(n.Midi)?.s ?? 2.5)) / 5 :
                90 + (H - 125) * (.5 - (n.Midi - (min + max) * .5) / Math.Max(9, max - min));
            points.Add(new(x, y));
        }
        if (!Alternative)
        {
            // Hold each pitch until the next attack. Leave actual rests blank.
            var line = new List<Point>();
            for (int j = 0; j < points.Count; j++)
            {
                var (bar, _, n) = notes[j];
                var p = points[j];
                var end = TimelineX(bar + (double)(n.Start + n.Length) / Score.Ticks);
                bool tied = j + 1 < points.Count && Math.Abs(points[j + 1].X - end) < .001;
                line.Add(p);
                line.Add(new Point(end - (tied ? Math.Min(12, (end - p.X) * .35) : 0), p.Y));
                if (tied) continue;
                Curve(line, Accent, 2.4, .95, true);
                line.Clear();
            }
        }
        for (int k = 0; k < notes.Count; k++)
        {
            var (i, j, n) = notes[k];
            var pt = points[k];
            bool chosen = i == Index && j == Selected;
            string color = ComposerScore.Tones(Chord(i)).Contains(n.Midi % 12) ? Mint : Accent;
            string name = PitchName(n.Midi);
            var position = Position(n.Midi);
            string label = Alternative ? (position?.f.ToString() ?? "–") : "";
            var b = Orb(label, null, color, chosen || !Alternative, () => { Select(i, j); PreviewNote(n.Midi); });
            noteButtons[n] = b;
            b.ToolTip = name + " · " + LengthName(n.Length) + (position is { } z ? $" · {6 - z.s}-я струна, {z.f} лад" : " · вне грифа");
            System.Windows.Automation.AutomationProperties.SetName(b, name + " · такт " + (i + 1));
            double gap = Math.Min(k == 0 ? 100 : pt.X - points[k - 1].X, k + 1 == points.Count ? 100 : points[k + 1].X - pt.X);
            if (Alternative && b.Content is Border { Child: StackPanel stack } && stack.Children[0] is TextBlock fret) fret.FontSize = Math.Clamp(gap * .52, 9, 14);
            double size = Alternative ? Math.Clamp(gap, 16, 30) : chosen ? 21 : Math.Clamp(gap, 12, 17);
            if (!Alternative && (chosen || gap >= 28)) Label(name, Math.Clamp(pt.X, 23, W - 23), pt.Y - 23, chosen ? 14 : 12, chosen ? color : Ink, 54);
            if (chosen)
                Place(new System.Windows.Shapes.Ellipse { Stroke = Paint(color), StrokeThickness = 1.6, IsHitTestVisible = false }, pt.X, pt.Y, size + 5, size + 5);
            Place(b, pt.X, pt.Y, size, size);
            InstallPitchDrag(b, i, j, n, pt);
        }
    }

    private void InstallPitchDrag(Button b, int i, int j, ScoreNote note, Point point)
    {
        double? y = null; int midi = note.Midi;
        var hint = Txt("", 15, Mint);
        hint.IsHitTestVisible = false;
        b.PreviewMouseLeftButtonDown += (_, e) => { y = e.GetPosition(Surface).Y; };
        b.PreviewMouseMove += (_, e) =>
        {
            if (y == null || e.LeftButton != MouseButtonState.Pressed || !b.IsMouseCaptured) return;
            int delta = (int)Math.Round((y.Value - e.GetPosition(Surface).Y) / 13);
            if (delta == 0 && cancelDrag == null) return;
            midi = Math.Clamp(note.Midi + delta, 0, 127);
            cancelDrag = () => { y = null; cancelDrag = null; b.ReleaseMouseCapture(); DrawSurface(); };
            double offset = Math.Clamp((note.Midi - midi) * 13, 40 - point.Y, H - point.Y - 16);
            b.RenderTransform = new TranslateTransform(0, offset);
            Panel.SetZIndex(b, 4);
            Surface.Children.Remove(hint); hint.Text = PitchName(midi);
            Place(hint, point.X + 12, point.Y + offset - 23, 64, 24);
        };
        b.PreviewMouseLeftButtonUp += (_, e) =>
        {
            y = null;
            if (cancelDrag == null) return;
            e.Handled = true; cancelDrag = null; b.ReleaseMouseCapture(); Index = i; Selected = j;
            Edit(() => Notes[j] = note with { Midi = midi }); PreviewNote(midi);
        };
        b.LostMouseCapture += (_, _) => { y = null; cancelDrag?.Invoke(); };
    }

    private void MelodyEditor()
    {
        pianoKeys.Clear();
        Layout(ContextBar, Pager(), Row(Symbol("На полтона ниже", Minus, _ => Transpose(-1)),
            Txt(Current == null ? "—" : PitchName(Current.Midi), 16), Symbol("На полтона выше", Plus, _ => Transpose(1)),
            Pick(LengthName(Current?.Length ?? duration), DurationMenu, Music),
            Symbol("Добавить ноту", Plus, _ => InsertNote()), Symbol("Удалить ноту", Bin, _ => DeleteNote())),
            Row(Symbol("Октавой ниже", Prev, _ => { octave = Math.Max(2, octave - 1); Refresh(); }), Txt("C" + octave),
                Symbol("Октавой выше", Next, _ => { octave = Math.Min(5, octave + 1); Refresh(); }),
                Btn("Ввод", _ => { Record = !Record; Refresh(); }, Record, "M20 12a8 8 0 1 1-16 0 8 8 0 1 1 16 0Z")));
        Editor.Height = Math.Clamp(ActualHeight * .16, 84, 135);
        var grid = new Grid();
        for (int col = 0; col < 28; col++) grid.ColumnDefinitions.Add(new ColumnDefinition());
        int white = 0;
        for (int j = 0; j < 24; j++)
        {
            int midi = (octave + 1) * 12 + j;
            bool black = j % 12 is 1 or 3 or 6 or 8 or 10;
            var key = Btn(PitchName(midi), _ => PianoKey(midi), midi == Current?.Midi);
            key.Content = Txt(j < 12 ? Keys[j].ToString() : j == 12 ? PitchName(midi) : "", 11);
            key.VerticalAlignment = VerticalAlignment.Top;
            key.VerticalContentAlignment = VerticalAlignment.Bottom;
            key.Margin = new Thickness(1, 0, 1, 0);
            key.Padding = new Thickness(0, 0, 0, 8);
            key.Height = Editor.Height * (black ? .6 : 1);
            ((TextBlock)key.Content).Margin = new Thickness(0, key.Height * .58, 0, 0);
            key.Background = midi == Current?.Midi ? Paint(Accent) : black ? new SolidColorBrush(Color.FromRgb(32, 27, 46)) : new SolidColorBrush(Color.FromRgb(237, 234, 248));
            ((TextBlock)key.Content).Foreground = midi == Current?.Midi ? Paint("DarkBrush") : black ? Brushes.White : Brushes.Black;
            Grid.SetColumn(key, black ? white * 2 - 1 : white++ * 2); Grid.SetColumnSpan(key, 2);
            if (black) { key.Width = Math.Max(24, W * .043); Panel.SetZIndex(key, 1); }
            pianoKeys.Add(midi, key);
            grid.Children.Add(key);
        }
        Editor.Children.Add(grid);
    }

    private void Transpose(int delta)
    {
        if (Current is not { } n) return;
        int midi = Math.Clamp(n.Midi + delta, 0, 127);
        Edit(() => Notes[Selected] = n with { Midi = midi }); PreviewNote(midi);
    }
    private void DeleteNote()
    {
        if (Current != null) Edit(() => Notes.RemoveAt(Selected));
    }
    private void InsertNote()
    {
        int start = 0;
        foreach (var n in Notes) { if (n.Start > start) break; start = n.Start + n.Length; }
        if (start >= Score.Ticks && (Current == null || Current.Length <= 1)) { Notice("В такте нет свободного места"); return; }
        Edit(() =>
        {
            int len;
            if (start < Score.Ticks) len = Math.Min(duration, (Notes.FirstOrDefault(n => n.Start > start)?.Start ?? Score.Ticks) - start);
            else
            {
                var old = Current!; len = old.Length / 2;
                Notes[Selected] = old with { Length = old.Length - len }; start = old.Start + old.Length - len;
            }
            var note = new ScoreNote(Current?.Midi ?? 60 + Score.Root, start, len);
            Notes.Add(note); Notes.Sort((a, b) => a.Start.CompareTo(b.Start)); Selected = Notes.IndexOf(note);
        });
    }
    private void PianoKey(int midi)
    {
        if (Record || Current == null)
        {
            Edit(() =>
            {
                var n = Current;
                if (n == null) Notes.Add(new(midi, 0, duration)); else Notes[Selected] = n with { Midi = midi };
                if (Record) StepNote(1);
            });
        }
        else Edit(() => Notes[Selected] = Current! with { Midi = midi });
        PreviewNote(midi);
    }
    private void StepNote(int step)
    {
        if (Selected + step >= 0 && Selected + step < Notes.Count) Selected += step;
        else if (Index + step >= 0 && Index + step < Bars.Count) { Index += step; Selected = step > 0 ? 0 : Math.Max(0, Notes.Count - 1); }
        else Record = false;
    }

    private void DurationMenu(Button b)
    {
        MenuAt(b, 180);
        foreach (int length in Lengths)
            Item(LengthName(length), () => Edit(() =>
            {
                duration = length;
                if (Current is not { } n) return;
                int end = Math.Min(n.Start + length, Score.Ticks);
                Notes.RemoveAll(x => x.Start > n.Start && x.Start < end);
                Notes[Selected] = n with { Length = end - n.Start };
            }), length == (Current?.Length ?? duration));
    }
}
