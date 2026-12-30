using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using GuitarToolkit.Core.Models;
using GuitarToolkit.Core.DSP;

namespace GuitarToolkit.UI;

public partial class ComposerView
{
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(20) };
    private SampleSequence? sequence;
    private int playbackId;
    private bool playing, rendering;

    private void InitAudio() => timer.Tick += (_, _) => Advance();
    private void Halt()
    {
        playbackId++;
        Stop();
        timer.Stop(); HighlightNote(null);
        if (playing) Audio.StopPlayback();
        playing = rendering = false; sequence = null; CursorLine.Visibility = Visibility.Collapsed;
    }

    private void PreviewChord()
    {
        Halt(); Sound(rate => ChordPlayer.Synthesize(ComposerScore.Shape(Chord(Index)).Chord, rate, .9f));
    }
    private void PreviewNote(int midi)
    {
        Halt(); Sound(rate => NoteSynth.GenerateNote(IntervalTrainer.Frequency(midi), rate, .4f, .22f));
    }
    private async void Toggle()
    {
        if (SynchronizationContext.Current == null) { await Dispatcher.InvokeAsync(Toggle); return; }
        if (playing || rendering) { Halt(); BuildTransport(); return; }
        Halt();
        int id = playbackId, rate = Audio.SampleRate;
        if (rate <= 0) { Notice("Аудиовыход недоступен"); return; }
        var score = Score.Copy(); var part = Page == 2 ? mix : ScorePart.Chords;
        rendering = true; BuildTransport();
        try
        {
            var samples = await Task.Run(() => ComposerAudio.Render(score, part, rate));
            if (id != playbackId || !IsVisible) return;
            rendering = false; playing = true;
            sequence = new SampleSequence(samples) { Loop = Session.Loop };
            Audio.PlaySequence(sequence); timer.Start(); BuildTransport(); Advance();
        }
        catch (Exception) { if (id == playbackId) { Halt(); BuildTransport(); Notice("Не удалось воспроизвести эскиз"); } }
    }

    private void Advance()
    {
        if (!playing || sequence == null) return;
        int frame = sequence.Position(Audio.DeviceFrame);
        if (frame >= sequence.Length) { Halt(); BuildTransport(); return; }
        double t = (double)frame / sequence.Length * Bars.Count;
        if (t < First || t >= First + VisibleCount)
        {
            Index = Math.Min(Bars.Count - 1, (int)t); Selected = 0; Refresh();
        }
        CursorLine.Margin = new Thickness(TimelineX(t), 0, 0, 0);
        CursorLine.Visibility = Visibility.Visible;
        if (Page == 2 && mix != ScorePart.Chords)
        {
            int bar = (int)t;
            double tick = (t - bar) * Score.Ticks;
            HighlightNote(Bars[bar].Notes.FirstOrDefault(n => n.Start <= tick && tick < n.Start + n.Length));
        }
    }

    private void Mixer(Button b)
    {
        MenuAt(b, 355);
        if (Page == 2)
        {
            Items.Children.Add(Segments(["Вместе", "Мелодия", "Аккорды"], (int)mix, i =>
            {
                Halt(); mix = (ScorePart)i; Dismiss(); BuildTransport();
            }));
            Items.Children.Add(Range("Мелодия", Score.NoteVolume, i => Score.NoteVolume = i));
        }
        Items.Children.Add(Range("Аккорды", Score.ChordVolume, i => Score.ChordVolume = i));
        Item("Готово", () => { Halt(); BuildTransport(); });
    }

    private void BuildTransport()
    {
        var left = Row();
        if (Page == 0)
        {
            left.Children.Add(Pick("Пресеты", Presets, Sheet));
            left.Children.Add(Btn("Сохранить", OpenLibrary, icon: Star));
        }
        else
        {
            var generate = Primary(generating ? "Отмена" : Page == 1 ? "Новая идея" : "Новая фраза", _ => Generate());
            generate.IsEnabled = !loading;
            left.Children.Add(generate);
            if (Page == 2) left.Children.Add(Symbol("Параметры фразы", Sliders, Parameters));
            left.Children.Add(ModelIndicator());
        }
        var play = Btn(playing || rendering ? "Стоп" : "Играть", _ => Toggle());
        play.Width = 60; play.Height = 56;
        play.Content = Glyph(playing || rendering ? "M5 5h14v14H5Z" : Triangle, true, 21, Base);
        play.SetResourceReference(BackgroundProperty, Accent);
        play.Name = "Play";
        var repeat = Symbol("Цикл", "M4 13V9a3 3 0 0 1 3-3h13l-3-3m3 3-3 3M20 11v4a3 3 0 0 1-3 3H4l3 3m-3-3 3-3", _ => { Session.Loop = !Session.Loop; if (sequence != null) sequence.Loop = Session.Loop; BuildTransport(); });
        if (Session.Loop) repeat.SetResourceReference(BackgroundProperty, "KeyBrush");
        var center = Row(Symbol("В начало", "M5 5v14m14 0L8 12l11-7z", _ => { Halt(); Select(0); }), play, repeat);
        var right = Row();
        if (Page != 0) right.Children.Add(Symbol("Сохранить", Star, OpenLibrary));
        if (Page != 2) right.Children.Add(Btn(Page == 0 ? "К мелодии" : "В прогрессии", _ => Host.ShowComposer(Page == 0 ? 2 : 0), true, Arrow));
        else right.Children.Add(Pick(new[] { "Вместе", "Мелодия", "Аккорды" }[(int)mix], Mixer));
        right.Children.Add(Symbol("Громкость", Sliders, Mixer));
        Layout(Transport, left, center, right);
    }
}
