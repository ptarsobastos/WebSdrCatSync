namespace WebSdrCatSync;

internal sealed record RadioSyncState(int FrequencyHz, string Mode)
{
    public bool IsValid => FrequencyHz > 0 && !string.IsNullOrWhiteSpace(Mode);
}

internal sealed class RadioToWebSync(Func<RadioSyncState, CancellationToken, Task<string>> tune) : IDisposable
{
    private static readonly TimeSpan StabilizationDelay = TimeSpan.FromMilliseconds(150);
    private CancellationTokenSource? _session;
    private RadioSyncState? _lastRequestedState;
    private RadioSyncState? _pendingState;
    private bool _writing;

    // Starts a fresh session after the operator explicitly checks Sync.
    public void Start(RadioSyncState? baseline = null)
    {
        Stop();
        _session = new CancellationTokenSource();
        _lastRequestedState = baseline;
    }

    // Cancels pending work before another browser command can be queued.
    public void Stop()
    {
        var session = _session;
        _session = null;
        _lastRequestedState = null;
        _pendingState = null;
        session?.Cancel();
        session?.Dispose();
    }

    // Coalesces rapid CAT updates so the latest effective state is the only state sent to the page.
    public async Task<string?> FollowAsync(RadioSyncState state)
    {
        if (_session is null || !state.IsValid || state == _lastRequestedState)
        {
            return null;
        }

        _pendingState = state;
        if (_writing)
        {
            return null;
        }

        _writing = true;
        try
        {
            string? result = null;
            while (_session is { } session && _pendingState is { } target && !session.IsCancellationRequested)
            {
                _pendingState = null;
                await Task.Delay(StabilizationDelay, session.Token);
                if (session.IsCancellationRequested)
                {
                    break;
                }

                target = _pendingState ?? target;
                _pendingState = null;
                if (target == _lastRequestedState)
                {
                    continue;
                }

                _lastRequestedState = target;
                result = await tune(target, session.Token);
            }

            return _session?.IsCancellationRequested == false ? result : null;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception)
        {
            return _session?.IsCancellationRequested == false ? "Sync: falha ao ajustar o Pardinho." : null;
        }
        finally
        {
            _writing = false;
        }
    }

    // Identifies a page state that was requested by the radio-to-WebSDR direction.
    public bool IsExpectedState(RadioSyncState state) => state == _lastRequestedState;

    // Invalidates any in-flight operation during form shutdown.
    public void Dispose() => Stop();
}
