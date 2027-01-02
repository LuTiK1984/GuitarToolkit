using GuitarToolkit.Core.Models;
using System.Text.Json;

namespace GuitarToolkit.Core.Services;

public enum SketchPage { Progressions, Ideas, Melody, Chords }

public sealed class ComposerSession
{
    public ComposerScore Score { get; set; }
    public int Index, Note, First;
    public bool Loop = true;
    private readonly List<ComposerScore> Undo = [], Redo = [];
    private string saved;

    public SketchPage Page { get; }
    public ComposerSession(UserSettings settings, SketchPage page = SketchPage.Progressions)
    {
        Page = page;
        Score = settings.Library.DraftFor(page) ?? new ComposerScore
        {
            Root = Math.Max(0, Array.IndexOf(ProgressionBuilder.AllRoots.ToArray(), settings.LastProgressionKey)),
            Mode = Math.Clamp(settings.LastModeIndex, 0, ProgressionBuilder.AllModes.Length - 1),
            Tempo = Math.Clamp(settings.ProgressionBPM, 35, 260)
        };
        Score.Normalize();
        if (Score.Bars.Count == 0)
            foreach (int d in Score.Mode == 0 ? new[] { 0, 4, 5, 3 } : [0, 5, 2, 6]) Score.Bars.Add(Score.CreateBar(d));
        saved = JsonSerializer.Serialize(Score);
    }

    public void ConstrainSelection(int visibleBars)
    {
        if (Score.Bars.Count == 0) { Index = First = Note = 0; return; }
        visibleBars = Math.Clamp(visibleBars, 1, Score.Bars.Count);
        Index = Math.Clamp(Index, 0, Score.Bars.Count - 1);
        Note = Math.Clamp(Note, 0, Math.Max(0, Score.Bars[Index].Notes.Count - 1));
        if (Index < First || Index >= First + visibleBars) First = Index / visibleBars * visibleBars;
        First = Math.Clamp(First, 0, Score.Bars.Count - visibleBars);
    }

    public bool CanUndo => Undo.Count != 0;

    public void Remember()
    {
        Undo.Add(Score.Copy());
        if (Undo.Count > 64) Undo.RemoveAt(0);
        Redo.Clear();
    }

    public void Replace(ComposerScore copy)
    {
        Remember();
        Score = copy.Copy();
        Index = Note = First = 0;
    }

    public void Restore(bool redo)
    {
        var source = redo ? Redo : Undo;
        if (source.Count == 0) return;
        (redo ? Undo : Redo).Add(Score);
        Score = source[^1];
        source.RemoveAt(source.Count - 1);
        Note = 0;
    }

    public bool Save(UserSettings settings)
    {
        // Opening an idle editor must not publish the default progression
        // over another window's draft.
        string current = JsonSerializer.Serialize(Score);
        if (current == saved) return true;
        if (!settings.Library.SaveDraft(Score, Page)) return false;
        saved = current;
        if (Page != SketchPage.Progressions) return true;
        settings.LastProgressionKey = Score.Tonic;
        settings.LastModeIndex = Score.Mode;
        settings.ProgressionBPM = Score.Tempo;
        return true;
    }
}
