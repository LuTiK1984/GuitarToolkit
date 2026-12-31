using System.Windows;
using System.Windows.Controls;
using System.Windows.Shapes;
using Microsoft.Win32;
using GuitarToolkit.Core.Generation;
using FilePath = System.IO.Path;

namespace GuitarToolkit.UI;

public partial class ComposerView
{
    private const string IdeaFile = "ProgressionNextTokenModel.onnx", PhraseFile = "MelodyPhraseTransformer.onnx", DictFile = "MelodyPhraseTransformer.vocab.json";
    private ComposerModel? _controller;
    private ComposerModel Model => _controller ??= new ComposerModel(Page == 1);
    private string Builtin => FilePath.Combine(RuntimeModelPaths.BundledModelDirectory, Page == 1 ? IdeaFile : PhraseFile);
    private string Source => !Model.Connected ? (Model.Demo ? "Без модели" : "Нет связи") : string.Equals(Model.ModelPath, Builtin, StringComparison.OrdinalIgnoreCase) ? "Встроенная" : "Своя";
    private string Status => Model.Loading ? "Проверка…" : Model.Generating ? "Генерация…" : Model.Problem != null && !Model.Demo && !Model.Connected ? "Ошибка" : Source;

    private Button ModelIndicator()
    {
        var b = Btn("Модель · " + Status, ModelMenu);
        b.Padding = new Thickness(9, 4, 6, 4);
        b.ToolTip = Model.Problem ?? (!Model.Connected ? "Выбор модели" : "Подключена · " + Model.ModelPath);
        var dot = new Ellipse { Width = 8, Height = 8, Fill = Paint(Model.Loading ? Accent : Model.Problem != null ? "WarnBrush" : !Model.Connected ? Dim : Mint) };
        b.Content = Row(dot, Txt("  " + Status + "  ", 13), Glyph(Down, size: 10, color: Dim));
        return b;
    }

    private void EnsureModel()
    {
        if (Page == 0 || Model.Loading || Model.Generating || Model.Connected || Model.Demo || Model.Problem != null) return;
        if (Page == 1) Connect(Settings.IdeaModelPath ?? RuntimeModelPaths.ResolveSingle(IdeaFile), null, false);
        else
        {
            var pair = RuntimeModelPaths.ResolvePair(PhraseFile, DictFile);
            Connect(Settings.PhraseModelPath ?? pair.ModelPath, Settings.PhraseDictionary ?? pair.VocabularyPath, false);
        }
    }

    private async void Connect(string path, string? vocab, bool save)
    {
        if (SynchronizationContext.Current == null) { await Dispatcher.InvokeAsync(() => Connect(path, vocab, save)); return; }
        if (Model.Loading || Model.Generating) return;
        var task = Model.ConnectAsync(path, vocab);
        BuildTransport();
        if (await task)
        {
            if (save)
            {
                if (Page == 1) Settings.IdeaModelPath = path;
                else { Settings.PhraseModelPath = path; Settings.PhraseDictionary = vocab; }
                if (IsVisible) Notice("Модель подключена · " + FilePath.GetFileName(path));
            }
        }
        else if (IsVisible && Model.Problem != null)
            Notice(Model.Connected ? "Файл отклонён. Прежняя модель активна." : "Модель не подключена. Откройте индикатор.");
        if (IsVisible) BuildTransport();
    }

    private void ModelMenu(Button anchor)
    {
        MenuAt(anchor, 425, true);
        Items.Children.Add(Txt(Page == 1 ? "Модель · Идеи" : "Модель · Мелодии", 21));
        void Detail(string text, string color = Dim)
        {
            var t = Txt(text, 13, color); t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(4, 5, 4, 7); Items.Children.Add(t);
        }
        Detail(Model.Connected ? "Подключена · " + Source : Status, Model.Connected ? Mint : Accent);
        if (Model.Connected) Detail(Model.ModelPath + (Model.DictionaryPath != null ? "\n" + Model.DictionaryPath : ""));
        if (Model.Problem != null) Detail(Model.Problem, "WarnBrush");
        if (Score.Mode is not (0 or 1 or 2 or 4 or 6)) Detail("Модель поддерживает пять ладов. Для текущего лада контекст — " + (Score.ModelMode == "Major" ? "мажор." : "минор."));
        if (Model.Loading || Model.Generating) { Item("Закрыть", () => { }); return; }
        Detail(Page == 1 ? "Нужна ONNX-модель следующего аккорда со словарём Guitar-Toolkit." : "Выберите ONNX-модель мелодии и её словарь .vocab.json.");
        Detail("Открывайте файлы из доверенных источников. Программа запоминает путь к проверенной модели.");
        Item("Выбрать свою модель…", Browse, true);
        Item("Подключить встроенную", () => Connect(Builtin, Page == 2 ? FilePath.Combine(RuntimeModelPaths.BundledModelDirectory, DictFile) : null, true));
        Item("Работать без модели", () =>
        {
            Model.UseDemo(); BuildTransport(); Notice("Без модели до закрытия программы");
        });
        Item("Закрыть", () => { Model.DismissProblem(); BuildTransport(); });
    }

    private void Browse()
    {
        var model = new OpenFileDialog { Title = "Модель Guitar-Toolkit", Filter = "ONNX (*.onnx)|*.onnx", CheckFileExists = true };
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
        if (Model.Generating) { Model.Cancel(); return; }
        if (Model.Loading) return;
        if (!Model.Connected && !Model.Demo) { ModelMenu(ModelIndicator()); return; }
        if (Page == 1 && Bars.All(b => b.Locked)) { Notice("Снимите хотя бы один замок"); return; }
        Halt();
        var task = Model.GenerateAsync(Session);
        BuildTransport();
        var result = await task;
        if (!IsVisible) return;
        if (result == GenerationResult.Applied) { Halt(); Refresh(); return; }
        if (result == GenerationResult.Edited) Notice("Эскиз изменился. Повторите генерацию.");
        if (result == GenerationResult.Failed) Notice("Ошибка генерации. Эскиз оставлен без изменений.");
        BuildTransport();
    }
}
