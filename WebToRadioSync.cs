namespace WebSdrCatSync;

internal sealed class WebToRadioSync(Func<RadioSyncState, CancellationToken, Task<OmniRigWriteResult>> write) : IDisposable
{
    private static readonly TimeSpan StabilizationDelay = TimeSpan.FromMilliseconds(150);
    private static readonly TimeSpan ConfirmationTimeout = TimeSpan.FromSeconds(1.5);
    private CancellationTokenSource? _session;
    private RadioSyncState? _lastObserved;
    private RadioSyncState? _pending;
    private RadioSyncState? _awaitingConfirmation;
    private DateTimeOffset _writeStartedAt;
    private bool _writing;

    // Establishes a baseline so enabling Sync never sends the page's initial state to the radio.
    public void Start(RadioSyncState baseline)
    {
        Stop();
        _session = new CancellationTokenSource();
        _lastObserved = baseline;
    }

    // Cancels pending writes and forgets page state when Sync is disabled.
    public void Stop()
    {
        var session = _session;
        _session = null;
        _lastObserved = null;
        _pending = null;
        _awaitingConfirmation = null;
        session?.Cancel();
        session?.Dispose();
    }

    // Coalesces page changes and writes only the latest effective state.
    public async Task<string?> ObserveAsync(RadioSyncState state)
    {
        if (_session is null || !state.IsValid || state == _lastObserved)
        {
            return null;
        }

        _lastObserved = state;
        _pending = state;
        if (_writing || _awaitingConfirmation is not null)
        {
            return null;
        }

        _writing = true;
        try
        {
            await Task.Delay(StabilizationDelay, _session.Token);
            if (_session is null || _pending is not { } target)
            {
                return null;
            }

            _pending = null;
            _awaitingConfirmation = target;
            _writeStartedAt = DateTimeOffset.UtcNow;
            var result = await write(target, _session.Token);
            if (!result.Accepted)
            {
                _awaitingConfirmation = null;
            }

            return result.Status;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception)
        {
            _awaitingConfirmation = null;
            return "Sync: falha ao gravar no radio.";
        }
        finally
        {
            _writing = false;
        }
    }

    // Confirms the pending request only after the normal CAT polling reports the requested state.
    public string? Confirm(RadioSyncState state)
    {
        if (_awaitingConfirmation is not { } expected)
        {
            return null;
        }

        if (state == expected)
        {
            _awaitingConfirmation = null;
            return "Sync -> radio: confirmado pelo CAT.";
        }

        if (DateTimeOffset.UtcNow - _writeStartedAt < ConfirmationTimeout)
        {
            return null;
        }

        _awaitingConfirmation = null;
        return "Sync: sintonia do radio nao confirmada.";
    }

    public void Dispose() => Stop();
}
