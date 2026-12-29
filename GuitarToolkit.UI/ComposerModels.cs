using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Shapes;
using Microsoft.Win32;
using GuitarToolkit.Core.Generation;
using GuitarToolkit.Core.Models;
using FilePath = System.IO.Path;

namespace GuitarToolkit.UI;

public partial class ComposerView
{
    private const string IdeaFile = "ProgressionNextTokenModel.onnx", PhraseFile = "MelodyPhraseTransformer.onnx", DictFile = "MelodyPhraseTransformer.vocab.json";
    private IDisposable? active;
    private bool loading, generating, demo;
    private string? modelPath, dictionary, problem;
    private int lifetime;
    private CancellationTokenSource? job;
    private string Builtin => FilePath.Combine(RuntimeModelPaths.BundledModelDirectory, Page == 1 ? IdeaFile : PhraseFile);
    private string Source => active == null ? (demo ? "Без модели" : "Нет связи") : string.Equals(modelPath, Builtin, StringComparison.OrdinalIgnoreCase) ? "Встроенная" : "Своя";
    private string Status => loading ? "Проверка…" : generating ? "Генерация…" : problem != null && !demo && active == null ? "Ошибка" : Source;

    private Button ModelIndicator()
    {
        var b = Btn("Модель · " + Status, ModelMenu);
        b.Padding = new Thickness(9, 4, 6, 4);
        b.ToolTip = problem ?? (active == null ? "Выбор модели" : "Подключена · " + modelPath);
        var dot = new Ellipse { Width = 8, Height = 8, Fill = Paint(loading ? Accent : problem != null ? "WarnBrush" : active == null ? Dim : Mint) };
        b.Content = Row(dot, Txt("  " + Status + "  ", 13), Glyph(Down, size: 10, color: Dim));
        return b;
    }

    private void EnsureModel()
    {
        if (Page == 0 || loading || generating || active != null || demo || problem != null) return;
        if (Page == 1) Connect(Settings.IdeaModelPath ?? RuntimeModelPaths.ResolveSingle(IdeaFile), null, false);
        else
        {
            var pair = RuntimeModelPaths.ResolvePair(PhraseFile, DictFile);
            Connect(Settings.PhraseModelPath ?? pair.ModelPath, Settings.PhraseDictionary ?? pair.VocabularyPath, false);
        }
    }

    private static IDisposable Probe(int page, string path, string? vocab)
    {
        IDisposable? result = null;
        try
        {
            if (page == 1)
            {
                var m = new OnnxProgressionModel(path); result = m;
                var r = m.PredictNext(new ProgressionModelInput { PreviousRomanNumerals = ["i"] });
                if (!r.IsAvailable || r.NextTokenProbabilities.Count == 0) throw new InvalidDataException(r.Status);
            }
            else
            {
                if (string.IsNullOrEmpty(vocab)) throw new InvalidDataException("Выберите .vocab.json для этой модели.");
                var m = new OnnxMelodyPhraseModel(path, MelodyVocabulary.LoadChecked(vocab)); result = m;
                var r = m.PredictNext(new MelodyModelInput { ProgressionRomanNumerals = ["i", "VI", "III", "VII"], Bars = 4 });
                if (!r.IsAvailable || r.NextTokenProbabilities.Count == 0) throw new InvalidDataException(r.Status);
            }
            return result;
        }
        catch { result?.Dispose(); throw; }
    }

    private async void Connect(string path, string? vocab, bool save)
    {
        if (SynchronizationContext.Current == null) { await Dispatcher.InvokeAsync(() => Connect(path, vocab, save)); return; }
        if (loading || generating) return;
        int version = lifetime, page = Page;
        loading = true; problem = null; BuildTransport();
        try
        {
            var instance = await Task.Run(() => Probe(page, path, vocab));
            if (version != lifetime) { instance.Dispose(); return; }
            active?.Dispose(); active = instance; modelPath = path; dictionary = vocab; demo = false;
            if (save)
            {
                if (page == 1) Settings.IdeaModelPath = path;
                else { Settings.PhraseModelPath = path; Settings.PhraseDictionary = vocab; }
                if (IsVisible) Notice("Модель подключена · " + FilePath.GetFileName(path));
            }
        }
        catch (Exception ex)
        {
            if (version != lifetime) return;
            problem = ProblemText(ex);
            if (IsVisible) Notice(active != null ? "Файл отклонён. Прежняя модель активна." : "Модель не подключена. Откройте индикатор.");
        }
        finally
        {
            if (version == lifetime) { loading = false; if (IsVisible) BuildTransport(); }
        }
    }

    private static string ProblemText(Exception e)
    {
        string message = e.Message.ReplaceLineEndings(" ");
        return message[..Math.Min(message.Length, 245)];
    }

    private void ReleaseModel()
    {
        lifetime++; loading = false; problem = null;
        job?.Cancel(); job = null;
        if (!generating) active?.Dispose();
        active = null; generating = false;
    }

    private void ModelMenu(Button anchor)
    {
        MenuAt(anchor, 425, true);
        Items.Children.Add(Txt(Page == 1 ? "Модель · Идеи" : "Модель · Мелодии", 21));
        void Detail(string text, string color = Dim)
        {
            var t = Txt(text, 13, color); t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(4, 5, 4, 7); Items.Children.Add(t);
        }
        Detail(active != null ? "Подключена · " + Source : Status, active != null ? Mint : Accent);
        if (active != null) Detail(modelPath + (dictionary != null ? "\n" + dictionary : ""));
        if (problem != null) Detail(problem, "WarnBrush");
        if (Score.Mode is not (0 or 1 or 2 or 4 or 6)) Detail("Модель поддерживает пять ладов. Для текущего лада контекст — " + (Score.ModelMode == "Major" ? "мажор." : "минор."));
        if (loading || generating) { Item("Закрыть", () => { }); return; }
        Detail(Page == 1 ? "Нужна ONNX-модель следующего аккорда со словарём GuitarToolkit." : "Выберите ONNX-модель мелодии и её словарь .vocab.json.");
        Detail("Открывайте файлы из доверенных источников. Программа запоминает путь к проверенной модели.");
        Item("Выбрать свою модель…", Browse, true);
        Item("Подключить встроенную", () => Connect(Builtin, Page == 2 ? FilePath.Combine(RuntimeModelPaths.BundledModelDirectory, DictFile) : null, true));
        Item("Работать без модели", () =>
        {
            active?.Dispose(); active = null; demo = true; problem = null; BuildTransport(); Notice("Без модели до закрытия программы");
        });
        Item("Закрыть", () => { problem = active != null ? null : problem; BuildTransport(); });
    }

    private void Browse()
    {
        var model = new OpenFileDialog { Title = "Модель GuitarToolkit", Filter = "ONNX (*.onnx)|*.onnx", CheckFileExists = true };
        if (model.ShowDialog() != true) return;
        string? vocab = null;
        if (Page == 2)
        {
            var dict = new OpenFileDialog
            {
                Title = "Словарь мелодий",
                Filter = "Словарь (*.json)|*.json",
                InitialDirectory = FilePath.GetDirectoryName(model.FileName),
                FileName = FilePath.GetFileNameWithoutExtension(model.FileName) + ".vocab.json"
            };
            if (dict.ShowDialog() != true) return;
            vocab = dict.FileName;
        }
        Connect(model.FileName, vocab, true);
    }

    private async void Generate()
    {
        if (SynchronizationContext.Current == null) { await Dispatcher.InvokeAsync(Generate); return; }
        if (generating) { job?.Cancel(); return; }
        if (loading) return;
        if (active == null && !demo) { ModelMenu(ModelIndicator()); return; }
        if (Page == 1 && Bars.All(b => b.Locked)) { Notice("Снимите хотя бы один замок"); return; }
        Halt();
        using var cancel = new CancellationTokenSource();
        int version = lifetime, page = Page;
        var engine = active; var work = Score.Copy(); var before = Score;
        var snapshot = System.Text.Json.JsonSerializer.Serialize(Score);
        generating = true; job = cancel; BuildTransport();
        try
        {
            await Task.Run(() =>
            {
                if (page == 1) ComposerGenerator.Ideas(work, engine as IProgressionNextTokenModel ?? new DemoProgressionNextTokenModel(), cancel.Token);
                else ComposerGenerator.Melody(work, engine as IMelodyNextTokenModel ?? new DemoMelodyPhraseModel(), cancel.Token);
            });
            if (version != lifetime || cancel.IsCancellationRequested || !IsVisible) return;
            if (before != Score || snapshot != System.Text.Json.JsonSerializer.Serialize(Score)) { Notice("Эскиз изменился. Повторите генерацию."); return; }
            problem = null;
            Edit(() => { Session.Score = work; Selected = 0; });
        }
        catch (OperationCanceledException) { }
        catch (Exception e)
        {
            if (version != lifetime) return;
            problem = ProblemText(e); active?.Dispose(); active = null;
            Notice("Ошибка генерации. Эскиз оставлен без изменений.");
        }
        finally
        {
            if (version != lifetime) engine?.Dispose();
            else { generating = false; job = null; if (IsVisible) BuildTransport(); }
        }
    }
}
