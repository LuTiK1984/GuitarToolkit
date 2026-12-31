using System.Text.Json;
using GuitarToolkit.Core.Models;
using GuitarToolkit.Core.Services;

namespace GuitarToolkit.Core.Generation;

public enum GenerationResult { Applied, Cancelled, Edited, Failed }

// Owned by a single editing session. ONNX operations run on a worker and
// ownership returns to the caller's context before publishing any result.
public sealed class ComposerModel(bool ideas) : IDisposable
{
    private IDisposable? _active;
    private CancellationTokenSource? _job;
    private int _lifetime;
    public bool Connected => _active != null;
    public bool Loading { get; private set; }
    public bool Generating => _job != null;
    public bool Demo { get; private set; }
    public string? ModelPath { get; private set; }
    public string? DictionaryPath { get; private set; }
    public string? Problem { get; private set; }

    private static IDisposable Probe(bool ideas, string path, string? vocab)
    {
        IDisposable? result = null;
        try
        {
            if (ideas)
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

    private void Report(Exception ex)
    {
        string message = ex.Message.ReplaceLineEndings(" ");
        Problem = message[..Math.Min(message.Length, 245)];
        AppLogger.Warning(ideas ? "Progression model failed" : "Melody model failed", ex, ideas ? "Модель идей" : "Модель мелодий");
    }

    public async Task<bool> ConnectAsync(string path, string? vocab)
    {
        if (Loading || Generating) return false;
        int version = _lifetime;
        Loading = true;
        Problem = null;
        try
        {
            var next = await Task.Run(() => Probe(ideas, path, vocab));
            if (version != _lifetime) { next.Dispose(); return false; }
            _active?.Dispose();
            _active = next;
            ModelPath = path;
            DictionaryPath = vocab;
            Demo = false;
            return true;
        }
        catch (Exception ex)
        {
            if (version == _lifetime) Report(ex);
            return false;
        }
        finally { if (version == _lifetime) Loading = false; }
    }

    public void UseDemo()
    {
        Release();
        Demo = true;
    }

    public void DismissProblem()
    {
        if (Connected) Problem = null;
    }

    public void Cancel() => _job?.Cancel();

    public async Task<GenerationResult> GenerateAsync(ComposerSession session)
    {
        if (Loading || Generating || (!Connected && !Demo)) return GenerationResult.Cancelled;
        using var cancel = new CancellationTokenSource();
        int version = _lifetime;
        var engine = _active;
        var original = session.Score;
        var snapshot = JsonSerializer.Serialize(original);
        var work = original.Copy();
        _job = cancel;
        try
        {
            await Task.Run(() =>
            {
                if (ideas) ComposerGenerator.Ideas(work, engine as IProgressionNextTokenModel ?? new DemoProgressionNextTokenModel(), cancel.Token);
                else ComposerGenerator.Melody(work, engine as IMelodyNextTokenModel ?? new DemoMelodyPhraseModel(), cancel.Token);
            }, cancel.Token);
            if (cancel.IsCancellationRequested || version != _lifetime) return GenerationResult.Cancelled;
            if (!ReferenceEquals(original, session.Score) || snapshot != JsonSerializer.Serialize(original))
                return GenerationResult.Edited;
            Problem = null;
            session.Remember();
            session.Score = work;
            session.Note = 0;
            return GenerationResult.Applied;
        }
        catch (Exception ex)
        {
            if (cancel.IsCancellationRequested || version != _lifetime) return GenerationResult.Cancelled;
            Report(ex);
            _active?.Dispose();
            _active = null;
            return GenerationResult.Failed;
        }
        finally
        {
            if (version != _lifetime) engine?.Dispose();
            else _job = null;
        }
    }

    public void Release()
    {
        _lifetime++;
        Loading = false;
        Problem = null;
        // A cancelled prediction may still be inside native code. Its owner
        // disposes the model only once PredictNext has returned.
        if (_job == null) _active?.Dispose();
        else _job.Cancel();
        _job = null;
        _active = null;
    }

    public void Dispose() => Release();
}
