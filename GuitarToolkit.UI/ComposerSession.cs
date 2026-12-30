using GuitarToolkit.Core.Models;
using GuitarToolkit.Core.Services;

namespace GuitarToolkit.UI;

internal sealed class ComposerSession
{
    internal ComposerScore Score;
    internal int Index, Note, First;
    internal bool Loop = true;
    internal readonly List<ComposerScore> Undo = [], Redo = [];

    public ComposerSession(UserSettings settings)
    {
        settings.Sketches ??= [];
        settings.Sketches.RemoveAll(item => item?.Score?.Bars is not { Count: > 0 });
        foreach (var sketch in settings.Sketches) sketch.Score.Normalize();
        Score = settings.Composer ?? new ComposerScore
        {
            Root = Math.Max(0, Array.IndexOf(ProgressionBuilder.AllRoots.ToArray(), settings.LastProgressionKey)),
            Mode = Math.Clamp(settings.LastModeIndex, 0, ProgressionBuilder.AllModes.Length - 1),
            Tempo = Math.Clamp(settings.ProgressionBPM, 35, 260)
        };
        Score.Normalize();
        if (Score.Bars.Count == 0)
            foreach (int d in Score.Mode == 0 ? new[] { 0, 4, 5, 3 } : [0, 5, 2, 6]) Score.Bars.Add(Score.CreateBar(d));
        ProgressionBuilder.LoadPresetsFromDisk();
    }

    internal void Remember()
    {
        Undo.Add(Score.Copy());
        if (Undo.Count > 64) Undo.RemoveAt(0);
        Redo.Clear();
    }

    internal void Restore(bool redo)
    {
        var source = redo ? Redo : Undo;
        if (source.Count == 0) return;
        (redo ? Undo : Redo).Add(Score);
        Score = source[^1];
        source.RemoveAt(source.Count - 1);
        Note = 0;
    }

    internal void Save(UserSettings settings)
    {
        settings.Composer = Score;
        settings.LastProgressionKey = Score.Tonic;
        settings.LastModeIndex = Score.Mode;
        settings.ProgressionBPM = Score.Tempo;
    }
}
