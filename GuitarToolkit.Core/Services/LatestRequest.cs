namespace GuitarToolkit.Core.Services;

// A single UI owner starts, cancels and applies requests. Some importers cannot
// interrupt a parse. Allow a replacement to proceed but bound abandoned work.
public sealed class LatestRequest<T>
{
    private readonly SemaphoreSlim _workers = new(2);
    private CancellationTokenSource? _current;
    public bool IsBusy => _current != null;

    public void Cancel()
    {
        var old = _current;
        _current = null;
        old?.Cancel();
    }

    public async Task RunAsync(Func<CancellationToken, T> work, Action<T> accept, Action<Exception> fail)
    {
        Cancel();
        using var request = new CancellationTokenSource();
        _current = request;
        var token = request.Token;
        T result;
        try
        {
            await _workers.WaitAsync(token);
            try { result = await Task.Run(() => work(token), token); }
            finally { _workers.Release(); }
        }
        catch (Exception ex)
        {
            if (_current == request)
            {
                _current = null;
                fail(ex);
            }
            return;
        }

        if (_current != request) return;
        _current = null;
        accept(result);
    }
}
