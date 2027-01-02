using System.IO;
using System.Windows.Controls;
using GuitarToolkit.Core.DSP;
using GuitarToolkit.Core.Jam;
using Microsoft.Win32;
using NAudio.Wave;

namespace GuitarToolkit.UI;

public partial class JamView
{
    CancellationTokenSource? loading;
    JamChart? lastBand;
    void SourceMenu(Button b)
    {
        MenuAt(b, 272);
        Item("Виртуальная группа", () => { if (chart.Source != JamSource.Band) SelectChart(lastBand ?? JamChart.Presets[0].Copy()); }, chart.Source == JamSource.Band);
        Item("Из моей прогрессии", () => FromSketch(Host.CurrentSketch));
        Item("Табулатура…", () => Browse(JamSource.Tab), chart.Source == JamSource.Tab);
        Item("Аудиозапись…", () => Browse(JamSource.Audio), chart.Source == JamSource.Audio);
    }

    internal void FromSketch(Core.Models.ComposerScore score)
    {
        if (score.Bars.Count == 0) { Notice("В эскизе пока нет аккордов"); return; }
        SelectChart(JamChart.FromSketch(score));
    }

    void SelectChart(JamChart item, JamMedia? imported = null)
    {
        loading?.Cancel();
        if (!item.Valid()) { Notice("Не удалось открыть пресет"); return; }
        if (chart.Source == JamSource.Band) lastBand = chart with { Learn = Opt.Learn };
        if (item.DropD is bool drop) Settings.PracticeDropD = drop;
        if (item.Learn is bool learn) Opt.Learn = learn;
        Pause(); chart = item; media = imported; undo.Clear(); Go(chart.Start, false);
    }

    void Browse(JamSource source)
    {
        var picker = new OpenFileDialog { Filter = source == JamSource.Tab ? "Guitar Pro и MusicXML|*.gp;*.gp3;*.gp4;*.gp5;*.gpx;*.musicxml;*.xml;*.mxl" : "Аудиозаписи|*.wav;*.mp3;*.flac" };
        if (picker.ShowDialog() == true) LoadFile(picker.FileName, source);
    }
    internal async void LoadFile(string file, JamSource source, int skip = 0, JamChart? saved = null, (int A, int B)? range = null, int speed = 100)
    {
        Pause(); loading?.Cancel();
        using var request = new CancellationTokenSource();
        loading = request;
        Notice("Открываю файл…");
        try
        {
            var (item, music) = await Task.Run(() => source == JamSource.Tab ? ReadScore(file, skip, request.Token) : ReadAudio(file, request.Token));
            if (request.IsCancellationRequested || !IsVisible) return;
            if (saved != null)
            {
                if (saved.Parts.Length != item.Parts.Length || source == JamSource.Tab && saved.Bars.Length != item.Bars.Length)
                    throw new InvalidDataException("Состав или длина файла изменились.");
                item = saved.Copy();
            }
            else if (source == JamSource.Tab)
            {
                item.Tempo = Math.Clamp((int)Math.Round(item.Tempo * speed / 100d), 30, 260);
                if (range is { } pair && pair.A >= 0 && pair.B >= pair.A && pair.B < item.Bars.Length)
                {
                    item.First = pair.A; item.Last = pair.B; item.Loop = true;
                }
            }
            SelectChart(item, music);
            Notice(source == JamSource.Audio ? "Укажи исходный BPM и размер. Гармонию можно вписать вручную." : "Проверь тональность и микшер. Прочерк означает отсутствие подписи аккорда.");
        }
        catch (Exception ex)
        {
            if (!request.IsCancellationRequested) Notice(ex is InvalidDataException ? ex.Message : "Не удалось прочитать файл. Проверь путь и формат.");
        }
        finally { if (loading == request) loading = null; }
    }

    static (JamChart, JamMedia) ReadScore(string path, int skip, CancellationToken token)
    {
        if (path != "" && new FileInfo(path).Length > 32 * 1024 * 1024) throw new InvalidDataException("Партитура больше 32 МБ.");
        var score = TabPlayerView.ParseTab(path, token);
        if (score.MasterBars.Count > 10000 || score.Tracks.Count > 256) throw new InvalidDataException("Слишком большая партитура.");
        var parts = score.Tracks.Select((t, i) => new JamPart(string.IsNullOrEmpty(t.Name) ? $"Партия {i + 1}" : t.Name, 77, score.Tracks.Count > 1 && i == skip)).ToArray();
        var chart = new JamChart
        {
            Name = string.IsNullOrWhiteSpace(score.Title) ? Path.GetFileName(path) : score.Title,
            Source = JamSource.Tab,
            File = path,
            Parts = parts,
            Tempo = Math.Clamp((int)score.Tempo, 30, 260),
            Bars = new string[score.MasterBars.Count],
            Last = score.MasterBars.Count - 1
        };
        var tuning = score.Tracks.ElementAtOrDefault(skip)?.Staves.FirstOrDefault()?.Tuning;
        chart.DropD = tuning?.Select(x => (int)x).ToArray() switch
        {
            [64, 59, 55, 50, 45, 38] => true,
            [64, 59, 55, 50, 45, 40] => false,
            _ => null
        };
        var measures = new JamMeasure[chart.Bars.Length];
        double bpm = chart.Tempo;
        for (int i = 0; i < measures.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            var m = score.MasterBars[i];
            if (m.TempoAutomations.Count > 0) bpm = Math.Clamp(m.TempoAutomations.Last().Value, 20, 400);
            if (m.Section?.Text is { Length: > 0 } section) chart.Sections[i] = section;
            var notes = new List<JamNote>();
            double ticks = Math.Max(1, m.CalculateDuration(true));
            chart.Bars[i] = "—";
            for (int j = 0; j < parts.Length; j++)
                foreach (var staff in score.Tracks[j].Staves)
                {
                    if (i >= staff.Bars.Count) continue;
                    int patch = (int)score.Tracks[j].PlaybackInfo.Program;
                    foreach (var voice in staff.Bars[i].Voices)
                        foreach (var beat in voice.Beats)
                        {
                            if (chart.Bars[i] == "—" && beat.HasChord && beat.Chord?.Name is { Length: > 0 and <= 30 } symbol) chart.Bars[i] = symbol;
                            double at = beat.PlaybackStart / ticks;
                            if (at < 0 || at >= 1) continue;
                            foreach (var note in beat.Notes)
                            {
                                if (note.IsDead) continue;
                                int midi = (int)note.RealValue;
                                var kind = staff.IsPercussion ? midi switch
                                {
                                    35 or 36 => VoiceKind.Kick,
                                    37 or 38 or 39 or 40 => VoiceKind.Snare,
                                    42 or 44 => VoiceKind.Hat,
                                    41 or 43 or 45 or 47 or 48 or 50 => VoiceKind.Tom,
                                    _ => VoiceKind.OpenHat
                                } : patch switch { >= 32 and <= 39 => VoiceKind.Bass, 29 or 30 => VoiceKind.Drive, >= 24 and <= 31 => VoiceKind.Guitar, >= 40 and <= 55 => VoiceKind.Pad, _ => VoiceKind.Keys };
                                notes.Add(new(at, Math.Clamp(beat.PlaybackDuration / ticks, .005, 4), j, kind, Math.Clamp(midi, 0, 127), staff.IsPercussion ? .38 : .22));
                            }
                        }
                }
            measures[i] = new(Math.Clamp(ticks / 960, .05, 64), Math.Clamp((int)m.TimeSignatureNumerator, 1, 64), bpm / chart.Tempo, notes.OrderBy(e => e.At).ToArray());
        }
        return (chart, new JamMedia(measures));
    }

    static (JamChart, JamMedia) ReadAudio(string path, CancellationToken token)
    {
        using var reader = new MediaFoundationReader(path);
        var format = reader.WaveFormat;
        int rate = format.SampleRate, channels = format.Channels;
        long length = reader.Length / format.BlockAlign;
        if (length <= 0 || length > 48_000_000 || channels is < 1 or > 8) throw new InvalidDataException("Для джема нужна запись до 48 млн аудиокадров.");
        var pcm = new float[(int)length]; int offset = 0;
        var provider = reader.ToSampleProvider();
        float[] buffer = new float[4096 * channels];
        while (offset < pcm.Length)
        {
            token.ThrowIfCancellationRequested();
            int read = provider.Read(buffer, 0, buffer.Length);
            if (read < channels) break;
            for (int i = 0; i + channels <= read && offset < pcm.Length; i += channels)
            {
                float sum = 0;
                for (int c = 0; c < channels; c++) sum += buffer[i + c];
                pcm[offset++] = sum / channels;
            }
        }
        if (offset < 2) throw new InvalidDataException("Пустая запись.");
        Array.Resize(ref pcm, offset);
        var chart = new JamChart { Name = Path.GetFileNameWithoutExtension(path), Source = JamSource.Audio, File = path, Tempo = 100, OriginalTempo = 100, Bars = ["—"], Parts = [new("Запись", 95)] };
        var recording = new JamRecording(pcm, rate);
        MatchBars(chart, recording);
        return (chart, new JamMedia(null, recording));
    }
    static void MatchBars(JamChart item, JamRecording recording)
    {
        var units = item.Meter.Split('/');
        double seconds = int.Parse(units[0]) * 240d / int.Parse(units[1]) / item.OriginalTempo;
        int count = Math.Clamp((int)Math.Ceiling(recording.Data.Length / seconds / recording.Rate), 1, 10000);
        var bars = Enumerable.Repeat("—", count).ToArray();
        Array.Copy(item.Bars, bars, Math.Min(count, item.Bars.Length));
        item.Bars = bars; item.First = 0; item.Last = count - 1;
        item.Sections = new(item.Sections.Where(pair => pair.Key < count));
    }
    void ResizeRecording()
    {
        if (media?.Recording is { } rec) MatchBars(chart, rec);
    }
}
