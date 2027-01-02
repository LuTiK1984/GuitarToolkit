using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using GuitarToolkit.Core.DSP;
using GuitarToolkit.Core.Models;
using GuitarToolkit.Core.Jam;

namespace GuitarToolkit.UI;

public partial class CircleOfFifthsView : TheoryView
{
    private enum Page { Key, Transition, Search }
    private Page _page;
    private static readonly int[][] Major = [[0,4,5,3], [1,4,0], [0,3,4,0], [0,5,3,4], [5,3,0,4]];
    private static readonly int[][] Minor = [[0,5,2,6], [0,3,4,0], [0,6,5,4], [0,2,6,3], [5,6,0]];
    private static readonly string[] Types = ["Major", "m", "dim"];
    private readonly List<(int Pitch, string Type)> _filter = [(9,"m"), (5,"Major"), (0,"Major"), (7,"Major")];
    private CircleKey _key = CircleKey.All[0], _target = CircleKey.All[1];
    private KeyChord? _bridge;
    private int _degree = -1, _tone = -1, _preset, _capo, _quality;
    private int[]? _custom;
    private ComposerScore? _written;
    private int[] Sequence => _custom ?? (_key.Minor ? Minor : Major)[_preset];
    private CircleKey Current => _page == Page.Transition ? _target : _key;
    private CircleKey[] Matches => _filter.Count == 0 ? [] :
        CircleKey.All.Where(k => _filter.All(c => k.Has(c.Pitch, c.Type))).ToArray();

    public CircleOfFifthsView()
    {
        InitializeComponent();
        Dial.PickKey += Pick;
        Dial.PickDegree += ChooseDegree;
    }

    protected override void Setup()
    {
        _key = CircleKey.All[Math.Clamp(Settings.CircleKey, 0, 23)];
        _target = _key.Shift(1);
        Settings.FavoriteKeys.RemoveWhere(i => i is < 0 or > 23);
        Play.Content = Row(Glyph(Triangle, true, 15), Txt("  Гамма"));
    }

    public override void ApplyTheme()
    {
        base.ApplyTheme();
        Dial.InvalidateVisual();
    }

    private void Pick(int slot)
    {
        if (_page != Page.Transition) { SelectKey(slot); return; }
        Stop();
        _target = CircleKey.All[slot];
        _bridge = null;
        Refresh();
    }

    internal void SelectKey(int slot)
    {
        _key = CircleKey.All[slot];
        _target = _key.Shift(1);
        Settings.CircleKey = slot;
        ChangePage(0);
    }

    private void ChangePage(int page)
    {
        Stop();
        _page = (Page)page;
        _tone = _degree = -1;
        _bridge = null;
        Refresh();
    }

    private void ChooseDegree(int i)
    {
        _tone = -1;
        _degree = _degree == i ? -1 : i;
        Refresh();
        if (_degree >= 0) Sound(rate => TheoryAudio.Progression([_key.Chords[i]], rate));
        else Stop();
    }

    private void PlayClick(object sender, RoutedEventArgs e) => Sound(rate => TheoryAudio.Scale(Current, rate), Play);
    private void PrevClick(object sender, RoutedEventArgs e) => Pick(Current.Shift(-1).Slot);
    private void NextClick(object sender, RoutedEventArgs e) => Pick(Current.Shift(1).Slot);

    protected override bool Shortcut(Key key)
    {
        switch (key)
        {
            case Key.P: PlayClick(this, new RoutedEventArgs()); break;
            case Key.Left: Pick(Current.Shift(-1).Slot); break;
            case Key.Right: Pick(Current.Shift(1).Slot); break;
            case Key.Up: Pick(Current.Index); break;
            case Key.Down: Pick(Current.Index + 12); break;
            case Key.Escape when Dial.IsMouseCaptured: Dial.ReleaseMouseCapture(); break;
            case Key.Escape when _tone >= 0 || _degree >= 0: Clear(); break;
            default: return false;
        }
        return true;
    }

    private void Clear() { Stop(); _tone = _degree = -1; Refresh(); }

    protected override void Refresh()
    {
        if (Playing && !IsPlaying(Play)) Stop();
        Details.Children.Clear();
        Footer.Height = new GridLength(Zoom ? 0 : 73);
        Right.Width = new GridLength(Zoom ? 0 : 45, GridUnitType.Star);
        PanelBox.Visibility = Modes.Visibility = Transport.Visibility = Show(!Zoom);
        Modes.Content = Segments(["Тональность", "Переход", "Подбор"], (int)_page, ChangePage,
            ["M21 12a9 9 0 1 1-18 0 9 9 0 1 1 18 0ZM12 3v9l8 4m-8-4-8 4",
             "M4 19c0-7 16-6 16-13M15 6h5v5M7 6a2 2 0 1 1-4 0 2 2 0 1 1 4 0",
             "M17 10a7 7 0 1 1-14 0 7 7 0 1 1 14 0M15 15l6 6"]);
        var matches = _page == Page.Search ? Matches : null;
        Dial.Update(Current, _degree, _tone, _page == Page.Transition ? _key : null, matches?.Select(k => k.Slot).ToArray());
        if (Zoom) return;
        if (_page == Page.Key) BuildKey();
        else if (_page == Page.Transition) BuildTransition();
        else BuildSearch(matches!);
    }

    private void Heading(string text, UIElement? controls = null, double space = 24)
    {
        var row = Split(Txt(text, 17), controls ?? new Border());
        row.Height = 40;
        row.Margin = new Thickness(0, space, 0, 5);
        Details.Children.Add(row);
    }

    private void BuildKey()
    {
        bool favorite = Settings.FavoriteKeys.Contains(_key.Slot);
        var star = Symbol(favorite ? "Убрать из избранного" : "В избранное", Star, _ =>
        {
            if (!Settings.FavoriteKeys.Remove(_key.Slot)) Settings.FavoriteKeys.Add(_key.Slot);
            Notice(favorite ? "Удалено из избранного" : "Добавлено в избранное");
            Refresh();
        }, favorite);
        star.Margin = new Thickness(14, 0, 0, 0);
        Details.Children.Add(Row(Txt(_key.Title, 40), star));
        var relative = Btn(CircleKey.All[_key.Relative].Name, _ => Pick(_key.Relative));
        relative.Content = Row(Glyph("M8 16l8-8M6 11l-2 2a5 5 0 0 0 7 7l2-2M11 6l2-2a5 5 0 0 1 7 7l-2 2", size: 15, color: Mint),
            Txt("  " + CircleKey.All[_key.Relative].Name, 15, Mint));
        relative.ToolTip = "Параллельная тональность";
        Details.Children.Add(Row(Txt(_key.Signature + "   ·  ", 15, Dim), relative));

        var selected = _key.Chords.ElementAtOrDefault(_degree);
        var caption = selected == null ? "Снять выделение" : selected.Name + "   " +
            string.Join("  ", selected.Pitches.Select(p => _key.Notes[Array.IndexOf(_key.Pitches, p)]));
        Heading("Ноты гаммы", selected == null && _tone < 0 ? null : Btn(caption + "   ×", _ => Clear()));
        var notes = new UniformGrid { Rows = 1 };
        var chords = new UniformGrid { Rows = 1 };
        foreach (int i in Enumerable.Range(0, 7))
        {
            bool lit = _tone == i || selected?.Pitches.Contains(_key.Pitches[i]) == true;
            var b = Btn(_key.Notes[i], _ =>
            {
                _degree = -1;
                _tone = _tone == i ? -1 : i;
                Refresh();
                if (_tone >= 0) Sound(sr => NoteSynth.GenerateNote(IntervalTrainer.Frequency(60 + _key.Root + _key.Scale.Intervals[i]), sr));
                else Stop();
            });
            var txt = Txt(_key.Notes[i], 17, lit ? "DarkBrush" : i == 0 ? Mint : Ink);
            txt.HorizontalAlignment = HorizontalAlignment.Center;
            var disc = new Border { Width = 44, Height = 44, CornerRadius = new CornerRadius(22), BorderThickness = new Thickness(1), Child = txt };
            disc.SetResourceReference(Border.BackgroundProperty, lit ? Accent : "PanelBrush");
            disc.SetResourceReference(Border.BorderBrushProperty, i == 0 ? Mint : "KnobEdgeBrush");
            b.Content = disc;
            b.Padding = new Thickness(0);
            notes.Children.Add(b);

            var c = _key.Chords[i];
            var chord = Btn(c.Name, _ => ChooseDegree(i));
            var cell = new StackPanel();
            var deg = Txt(c.Degree, 13, Dim);
            var name = Txt(c.Name, 17, _degree == i ? Accent : Ink);
            deg.HorizontalAlignment = name.HorizontalAlignment = HorizontalAlignment.Center;
            cell.Children.Add(deg);
            cell.Children.Add(name);
            chord.Content = cell;
            chord.Height = 64;
            chord.Padding = new Thickness(1);
            chord.Margin = new Thickness(2);
            chord.SetResourceReference(BackgroundProperty, _degree == i ? "KeyBrush" : "SubtleBrush");
            if (_tone >= 0 && !c.Pitches.Contains(_key.Pitches[_tone])) chord.Opacity = .4;
            chords.Children.Add(chord);
        }
        Details.Children.Add(notes);
        Heading("Аккорды", _tone >= 0 ? Txt("С нотой " + _key.Notes[_tone], 13, Accent) : null);
        Details.Children.Add(chords);
        var capo = Btn(_capo == 0 ? "Капо" : $"Капо {_capo}", CapoMenu, _capo != 0, "M4 5h16v3H4zM5 8v7c0 3 2 4 5 4l9-2M9 10v3m5-3v2");
        var shuffle = Symbol("Следующая прогрессия", Shuffle, _ => { _written = null; _custom = null; _preset = (_preset + 1) % Major.Length; Clear(); });
        var copy = Symbol("Копировать", "M9 8h11v13H9zM5 16H3V3h11v2", _ => Copy());
        var edit = Symbol("Ввод аккордов", ProgressionEditor.Pencil, _ => EditProgression());
        var play = _written == null ? Listen(Sequence.Select(i => _key.Chords[i]).ToArray())
            : Symbol("Сыграть прогрессию", Triangle, b =>
            {
                var score = CircleScore(0);
                Sound(sr => ComposerAudio.Render(score, ScorePart.Chords, sr), b);
            }, true);
        Heading(_capo == 0 ? "Прогрессия" : "Аппликатуры", Row(capo, edit, shuffle, copy, play));
        if (_written == null) Flow(Sequence.Select(i => _key.Capo(_capo).Chords[i]).ToArray(), true);
        else
        {
            var line = Txt(Progression(_capo), 17, Accent);
            line.TextWrapping = TextWrapping.Wrap;
            var open = Btn("Изменить прогрессию", _ => EditProgression());
            open.Content = line;
            Details.Children.Add(open);
        }
    }

    private void EditProgression()
    {
        Stop();
        Host.HarmonyInput.OpenScore(CircleScore(0), 0, score => { _written = score; Refresh(); },
            caption: _capo == 0 ? "Круг квинт" : "Звучащие аккорды без капо");
    }

    private ComposerScore CircleScore(int fret)
    {
        var key = _key.Capo(fret);
        var score = _written?.Copy() ?? new ComposerScore { Root = _key.Root, Mode = _key.Minor ? 1 : 0 };
        if (_written == null) score.ReplaceHarmony(Sequence.Select(i => _key.Chords[i].Name).ToArray());
        if (key.Root != score.Root || key.Minor != (score.Mode == 1))
            score.ChangeKey(key.Root, key.Minor ? 1 : 0);
        return score;
    }

    private Button Listen(KeyChord[] chords) => Symbol("Сыграть прогрессию", Triangle,
        b => Sound(sr => TheoryAudio.Progression(chords, sr), b), true);

    private string Progression(int fret)
    {
        if (_written == null) return string.Join(" – ", Sequence.Select(i => _key.Capo(fret).Chords[i].Name));
        var score = CircleScore(fret);
        return JamNotation.Format(Enumerable.Range(0, score.Bars.Count).Select(score.Symbols));
    }

    private void Copy()
    {
        try
        {
            Clipboard.SetText((_capo == 0 ? "" : $"Капо {_capo} · ") + Progression(_capo));
            Notice("Скопировано в буфер обмена");
        }
        catch (System.Runtime.InteropServices.COMException) { Notice("Буфер обмена занят"); }
    }

    private void CapoMenu(Button b)
    {
        MenuAt(b, 292);
        foreach (int n in Enumerable.Range(0, 13))
            Item((n == 0 ? "Без капо" : $"Лад {n}") + "     " + Progression(n), () =>
            {
                _capo = n;
                Refresh();
                if (n > 0) Notice("Звучит   " + Progression(0));
            }, _capo == n);
    }

    private void Flow(KeyChord[] sequence, bool edit)
    {
        var row = Row();
        foreach (int i in Enumerable.Range(0, sequence.Length))
        {
            var c = sequence[i];
            if (i > 0) row.Children.Add(Glyph(Arrow, size: 17, color: Dim));
            var b = Btn(edit ? c.Degree + "  " + c.Name : c.Name, anchor =>
            {
                if (!edit) { Sound(sr => TheoryAudio.Progression([c], sr)); return; }
                MenuAt(anchor, 145);
                foreach (int j in Enumerable.Range(0, 7))
                {
                    var alt = _key.Capo(_capo).Chords[j];
                    Item(alt.Degree + "   " + alt.Name, () =>
                    {
                        _custom = Sequence.ToArray();
                        _custom[i] = j;
                        _degree = j;
                        _tone = -1;
                        Refresh();
                    }, Sequence[i] == j);
                }
            });
            b.Padding = new Thickness(3);
            b.Width = (430 - (sequence.Length - 1) * 17) / sequence.Length - 6;
            b.Margin = new Thickness(3, 0, 3, 0);
            b.Height = 48;
            b.FontSize = 16;
            b.SetResourceReference(BackgroundProperty, edit && Sequence[i] == _degree ? "KeyBrush" : "ControlBrush");
            if (edit) b.ToolTip = "Звучит " + _key.Chords[Sequence[i]].Name + " · Заменить аккорд";
            row.Children.Add(b);
        }
        Details.Children.Add(row);
    }
}
