using GuitarToolkit.Core.Models;

namespace GuitarToolkit.Core.Services;

// Writes run in order, even while the trainer advances faster than storage.
// Retry failures by bookmark ID so switching loops cannot discard a pending update.
public sealed class PracticeTempoWriter
{
    private Task<bool> _tail = Task.FromResult(true);
    private readonly Dictionary<Guid, (int Speed, int? Target)> _pending = [];
    private MusicLibrary? _library;

    public Task<bool> SaveAsync(MusicLibrary library, TabPractice practice, IEnumerable<TabBookmark> marks, int track)
    {
        var ids = practice.MatchingBookmarks(marks, track, !_tail.IsCompletedSuccessfully || !_tail.Result);
        if (ids.Length == 0) return Task.FromResult(true);
        _library = library;
        int speed = practice.Speed;
        int? target = practice.Mode == PracticeMode.Accelerate ? practice.Target : null;
        return _tail = _tail.ContinueWith(_ =>
        {
            foreach (var id in ids)
                _pending[id] = (speed, target ?? _pending.GetValueOrDefault(id).Target);
            return Store(library);
        }, TaskScheduler.Default);
    }

    private bool Store(MusicLibrary library)
    {
        foreach (var group in _pending.GroupBy(pair => pair.Value).ToArray())
        {
            var ids = group.Select(pair => pair.Key).ToArray();
            if (!library.SetTempo(ids, group.Key.Speed, group.Key.Target) && library.WriteFailed) return false;
            foreach (var id in ids) _pending.Remove(id);
        }
        return true;
    }

    public bool Flush()
    {
        if (_tail.GetAwaiter().GetResult()) return true;
        if (!Store(_library!)) return false;
        _tail = Task.FromResult(true);
        return true;
    }
}
