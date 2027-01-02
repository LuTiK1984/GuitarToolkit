using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using GuitarToolkit.Core.Models;
using GuitarToolkit.Core.DSP;
using GuitarToolkit.Core.Services;

namespace GuitarToolkit.UI;

public partial class ComposerView
{
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(20) };
    private readonly PlaybackTransport _transport = new();
    private SampleSequence? sequence => _transport.Clip;
    private CancellationTokenSource? _render;
    private bool playing, rendering;

    private void InitAudio() => timer.Tick += (_, _) => Advance();
    private void Halt()
    {
        _render?.Cancel();
        _render = null;
        Stop();
        timer.Stop(); HighlightNote(null);
        if (playing) Audio.StopPlayback();
        playing = rendering = false; _transport.Pause(); CursorLine.Visibility = Visibility.Collapsed;
    }

    private void PreviewChord()
    {
        Halt();
        var preview = Score with { Bars = [Bar] };
        Sound(rate => ComposerAudio.Render(preview, ScorePart.Chords, rate));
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
        int rate = Audio.SampleRate;
        if (rate <= 0 || !Audio.OutputAvailable) { Notice("Аудиовыход недоступен"); return; }
        var score = Score.Copy(); var part = Page == 2 ? mix : ScorePart.Chords;
        using var request = new CancellationTokenSource();
        _render = request;
        rendering = true; BuildTransport();
        try
        {
            var samples = await Task.Run(() => ComposerAudio.Render(score, part, rate, request.Token), request.Token);
            if (request.IsCancellationRequested || !IsVisible) return;
            rendering = false; playing = true;
            if (!Audio.OutputAvailable) { Halt(); BuildTransport(); Notice("Аудиовыход недоступен"); return; }
            var clip = _transport.Start(samples, rate, Audio.OutputGeneration);
            clip.Loop = Session.Loop;
            Audio.PlaySequence(clip); timer.Start(); BuildTransport(); Advance();
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (_render != request) return;
            AppLogger.Warning("Sketch playback failed", ex);
            Halt(); BuildTransport(); Notice("Не удалось воспроизвести эскиз");
        }
        finally { if (_render == request) _render = null; }
    }

    private void Advance()
    {
        if (!playing || sequence == null) return;
        int frame = _transport.Position(Audio.OutputGeneration, Audio.DeviceFrame) ?? sequence.Length;
        if (frame >= sequence.Length) { Halt(); BuildTransport(); return; }
        var (t, note) = ComposerAudio.Locate(Score, sequence.SampleRate, frame);
        if (t < First || t >= First + VisibleCount)
        {
            Index = Math.Min(Bars.Count - 1, (int)t); Selected = 0; Refresh();
        }
        CursorLine.Margin = new Thickness(TimelineX(t), 0, 0, 0);
        CursorLine.Visibility = Visibility.Visible;
        if (Page == 2 && mix != ScorePart.Chords) HighlightNote(note);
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
            var generate = Primary(Model.Generating ? "Отмена" : Page == 1 ? "Новая идея" : "Новая фраза", _ => Generate());
            generate.IsEnabled = !Model.Loading;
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
        if (Page != 2) right.Children.Add(Btn(Page == 0 ? "К мелодии" : "В прогрессии", b =>
        {
            int target = Page == 0 ? 2 : 0;
            MenuAt(b, 335);
            Item("Открыть свой черновик", () => Host.ShowComposer(target));
            Item("Заменить его копией этого эскиза", () => Host.Transfer(Score, (Core.Services.SketchPage)target));
            Items.Children.Add(Txt("   Вернуть прежний эскиз можно через Ctrl+Z", 13, Dim));
        }, true, Arrow));
        else right.Children.Add(Pick(new[] { "Вместе", "Мелодия", "Аккорды" }[(int)mix], Mixer));
        right.Children.Add(Symbol("Громкость", Sliders, Mixer));
        Layout(Transport, left, center, right);
    }
}
