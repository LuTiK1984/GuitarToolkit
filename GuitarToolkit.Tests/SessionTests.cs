using GuitarToolkit.Core.DSP;
using GuitarToolkit.Core.Generation;
using GuitarToolkit.Core.Models;
using GuitarToolkit.Core.Services;
using Xunit;

namespace GuitarToolkit.Tests;

public sealed class SessionTests : IDisposable
{
    private readonly string _profile = Directory.CreateTempSubdirectory("gt-session-").FullName;
    public void Dispose() => Directory.Delete(_profile, true);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ObsoleteParseCannotReplaceScoreOrReportAnError(bool fail)
    {
        var loader = new LatestRequest<string>();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        string result = "existing";
        var first = loader.RunAsync(_ =>
        {
            started.SetResult();
            release.Wait(TimeSpan.FromSeconds(10));
            return fail ? throw new InvalidDataException() : "old";
        }, x => result = x, _ => result = "error");
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            await loader.RunAsync(_ => "new", x => result = x, _ => result = "error");
            Assert.Equal("new", result);
        }
        finally { release.Set(); }
        await first;
        Assert.False(loader.IsBusy);
        Assert.Equal("new", result);
    }

    [Fact]
    public async Task CancelAndParseFailureLeavePreviousResultAlone()
    {
        var loader = new LatestRequest<int>();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int score = 17, errors = 0;
        var task = loader.RunAsync(token =>
        {
            started.SetResult();
            token.WaitHandle.WaitOne(TimeSpan.FromSeconds(5));
            token.ThrowIfCancellationRequested();
            return 25;
        }, x => score = x, _ => errors++);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        loader.Cancel();
        await task;
        Assert.Equal(0, errors);
        Assert.False(loader.IsBusy);
        await loader.RunAsync(_ => throw new InvalidDataException(), x => score = x, _ => errors++);
        Assert.Equal(1, errors);
        Assert.Equal(17, score);
    }

    [Theory]
    [InlineData(44100, 137, 0, 3)]
    [InlineData(48000, 173, 1, 7)]
    [InlineData(96000, 259, 2, 9)]
    public void PlayheadMatchesRenderedSamplesOnEveryEdge(int rate, int tempo, int meter, int bars)
    {
        var score = new ComposerScore { Tempo = tempo, Meter = meter };
        for (int i = 0; i < bars; i++)
            score.Bars.Add(new("i", false, [new(60 + i, 0, 2), new(65, 5, score.Ticks - 5)]));
        var samples = ComposerAudio.Render(score, ScorePart.Melody, rate);
        for (int i = 0; i < bars; i++)
        {
            int Frame(int local) => (int)Math.Round((double)(score.Ticks * i + local) * rate * 15 / tempo);
            var (position, first) = ComposerAudio.Locate(score, rate, Frame(0));
            Assert.Equal(i, position);
            Assert.Same(score.Bars[i].Notes[0], first);
            Assert.Same(first, ComposerAudio.Locate(score, rate, Frame(2) - 1).Note);
            Assert.Null(ComposerAudio.Locate(score, rate, Frame(2)).Note);
            Assert.Null(ComposerAudio.Locate(score, rate, Frame(5) - 1).Note);
            Assert.All(samples[Frame(2)..Frame(5)], sample => Assert.Equal(0f, sample));
            Assert.Same(score.Bars[i].Notes[1], ComposerAudio.Locate(score, rate, Frame(5)).Note);
            Assert.Same(score.Bars[i].Notes[1], ComposerAudio.Locate(score, rate, Frame(score.Ticks) - 1).Note);
        }
        Assert.Equal((bars, (ScoreNote?)null), ComposerAudio.Locate(score, rate, samples.Length));
    }

    [Fact]
    public void CancelBeforeRenderSkipsWholeSketch()
    {
        var score = new ComposerScore();
        score.Bars.Add(score.CreateBar(0));
        Assert.Throws<OperationCanceledException>(() =>
            ComposerAudio.Render(score, ScorePart.Both, 48000, new CancellationToken(true)));
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 5)]
    [InlineData(false, 11)]
    public async Task GenerationIsOneUndoStepAndPreservesLockedHarmony(bool ideas, int bars)
    {
        var session = new ComposerSession(UserSettings.Load(_profile));
        session.Score.TopK = 1;
        session.Score.Bars = Enumerable.Range(0, bars).Select(i => session.Score.CreateBar(i % 7)).ToList();
        session.Score.Bars[1] = session.Score.Bars[1] with { Locked = true };
        string locked = session.Score.Bars[1].Roman;
        var original = System.Text.Json.JsonSerializer.Serialize(session.Score);
        using var model = new ComposerModel(ideas);
        model.UseDemo();
        Assert.Equal(GenerationResult.Applied, await model.GenerateAsync(session));
        Assert.Equal(bars, session.Score.Bars.Count);
        Assert.Equal(locked, session.Score.Bars[1].Roman);
        if (!ideas) Assert.All(session.Score.Bars, b => Assert.NotEmpty(b.Notes));
        var generated = session.Score;
        session.Restore(false);
        Assert.Equal(original, System.Text.Json.JsonSerializer.Serialize(session.Score));
        session.Restore(true);
        Assert.Same(generated, session.Score);
    }

    [Fact]
    public void SelectionAndHistorySurviveShorteningAndBranching()
    {
        var session = new ComposerSession(UserSettings.Load(_profile)) { Index = 3, Note = 999, First = 2 };
        session.Remember();
        session.Score.Bars.RemoveRange(1, 3);
        session.ConstrainSelection(4);
        Assert.Equal(0, session.Index);
        Assert.Equal(0, session.First);
        session.Restore(false);
        Assert.Equal(4, session.Score.Bars.Count);
        session.Remember();
        session.Score.Tempo = 143;
        session.Restore(true);
        Assert.Equal(143, session.Score.Tempo);
    }

    [Fact]
    public async Task PendingPracticeUpdatesFollowTheirOriginalLoop()
    {
        var library = UserSettings.Load(_profile).Library;
        var first = new TabBookmark("a.gp5", "A", 0, 0, 1, 65, 140);
        var second = new TabBookmark("a.gp5", "B", 0, 2, 3, 80, 120);
        Assert.True(library.AddBookmark(first));
        Assert.True(library.AddBookmark(second));
        var practice = new TabPractice();
        var writer = new PracticeTempoWriter();
        practice.SetSpeed(90);
        practice.Start(PracticeMode.Accelerate, 1, 10, 130);
        Assert.True(practice.SelectLoop(0, 1, 4));
        Assert.False(practice.SelectLoop(1, 4, 4));
        practice.CompletePass();
        var a = writer.SaveAsync(library, practice, library.Bookmarks, 0);
        practice.ClearLoop();
        practice.SetSpeed(85);
        practice.SelectLoop(2, 3, 4);
        var b = writer.SaveAsync(library, practice, library.Bookmarks, 0);
        Assert.True(await a);
        Assert.True(await b);
        Assert.True(writer.Flush());
        var saved = UserSettings.Load(_profile).Library.Bookmarks;
        Assert.Contains(saved, m => m.Id == first.Id && m.Speed == 100 && m.Target == 130);
        Assert.Contains(saved, m => m.Id == second.Id && m.Speed == 85 && m.Target == 120);
    }
}
