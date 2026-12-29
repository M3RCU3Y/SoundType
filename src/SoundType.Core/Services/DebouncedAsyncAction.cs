namespace SoundType.Core.Services;

/// <summary>Coalesces pending calls while letting the current action finish before its successor.</summary>
public sealed class DebouncedAsyncAction(TimeSpan delay, Func<CancellationToken, Task> action) : IAsyncDisposable
{
    private readonly TimeSpan _delay = delay < TimeSpan.Zero ? TimeSpan.Zero : delay;
    private readonly object _syncRoot = new();
    private CancellationTokenSource? _pending;
    private Task _running = Task.CompletedTask;
    private bool _disposed;

    public void Schedule()
    {
        lock (_syncRoot)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _pending?.Cancel();
            _pending = new CancellationTokenSource();
            _ = RunAfterDelayAsync(_pending);
        }
    }

    public Task FlushAsync(CancellationToken cancellationToken = default)
    {
        lock (_syncRoot)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return FlushLocked(cancellationToken).WaitAsync(cancellationToken);
        }
    }

    public ValueTask DisposeAsync()
    {
        lock (_syncRoot)
        {
            _disposed = true;
            return new ValueTask(FlushLocked(CancellationToken.None));
        }
    }

    private Task FlushLocked(CancellationToken token)
    {
        if (_pending is not null)
        {
            _pending.Cancel();
            _pending = null;
            _running = RunNextAsync(_running, token);
        }
        // A delay may already have elapsed while the write is still in progress.
        return _running;
    }

    private async Task RunAfterDelayAsync(CancellationTokenSource timer)
    {
        using (timer)
        {
            try
            {
                await Task.Delay(_delay, timer.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (timer.IsCancellationRequested)
            {
                return;
            }

            lock (_syncRoot)
            {
                if (_pending != timer) return;
                _pending = null;
                _running = RunNextAsync(_running, CancellationToken.None);
            }
        }
    }

    private async Task RunNextAsync(Task previous, CancellationToken token)
    {
        // Invoke outside the lock. A failed write must not block a later retry.
        await previous.ConfigureAwait(ConfigureAwaitOptions.ForceYielding | ConfigureAwaitOptions.SuppressThrowing);
        token.ThrowIfCancellationRequested();
        await action(token).ConfigureAwait(false);
    }
}
