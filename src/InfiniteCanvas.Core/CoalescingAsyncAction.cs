namespace InfiniteCanvas.Core;

public sealed class CoalescingAsyncAction : IAsyncDisposable
{
    private readonly object _gate = new();
    private readonly Func<CancellationToken, Task> _action;
    private readonly Action<Exception>? _onActionFault;
    private readonly CancellationTokenSource _lifetime = new();
    private Task? _processingTask;
    private bool _requested;
    private bool _disposed;

    public CoalescingAsyncAction(
        Func<CancellationToken, Task> action,
        Action<Exception>? onActionFault = null)
    {
        ArgumentNullException.ThrowIfNull(action);
        _action = action;
        _onActionFault = onActionFault;
    }

    public Task RequestAsync()
    {
        TaskCompletionSource completion;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _requested = true;
            if (_processingTask is not null) return _processingTask;

            completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _processingTask = completion.Task;
        }

        _ = ProcessAsync(completion);
        return completion.Task;
    }

    public async ValueTask DisposeAsync()
    {
        Task? processingTask;

        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _requested = false;
            processingTask = _processingTask;
        }

        _lifetime.Cancel();
        if (processingTask is not null)
        {
            try
            {
                await processingTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
            {
            }
        }

        _lifetime.Dispose();
    }

    private async Task ProcessAsync(TaskCompletionSource completion)
    {
        while (true)
        {
            lock (_gate)
            {
                if (!_requested || _disposed)
                {
                    Retire(completion);
                    return;
                }

                _requested = false;
            }

            try
            {
                await _action(_lifetime.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
            {
                lock (_gate) Retire(completion);
                return;
            }
            catch (Exception exception)
            {
                ReportActionFault(exception);
            }
        }
    }

    // Called under the gate so a requester either joins this worker or starts the next.
    private void Retire(TaskCompletionSource completion)
    {
        _processingTask = null;
        if (_disposed) completion.SetCanceled(_lifetime.Token);
        else completion.SetResult();
    }

    private void ReportActionFault(Exception exception)
    {
        try
        {
            _onActionFault?.Invoke(exception);
        }
        catch (Exception ex)
        {
            // Swallow intentionally but log to aid diagnostics in case the fault handler throws.
            try
            {
                Serilog.Log.Error(ex, "Exception thrown from CoalescingAsyncAction fault handler");
            }
            catch
            {
            }
        }
    }
}