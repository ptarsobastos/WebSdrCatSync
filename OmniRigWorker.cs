namespace WebSdrCatSync;

internal sealed class OmniRigWorker : IDisposable
{
    private readonly TaskCompletionSource<Session> _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly SemaphoreSlim _commands = new(1, 1);
    private int _stopping;
    private OmniRigSlot? _lastLoggedSlot;
    private string? _lastLoggedState;

    public OmniRigWorker()
    {
        var thread = new Thread(Run) { Name = "OmniRig STA", IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    // Reads a snapshot on the COM apartment without passing a proxy to the UI.
    public Task<OmniRigReading> ReadAsync(OmniRigSlot slot) => InvokeAsync(rig => Read(rig, slot));

    // Writes a validated state on the same COM apartment used for polling.
    public Task<OmniRigWriteResult> WriteAsync(OmniRigSlot slot, RadioSyncState state) =>
        InvokeAsync(rig => rig.WriteState(slot, state));

    // Opens settings on the same apartment and server instance used for reads.
    public Task OpenSettingsAsync() => InvokeAsync(rig =>
    {
        rig.OpenSettings();
        return true;
    });

    // Schedules cleanup after an in-flight COM call, without blocking the closing form.
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _stopping, 1) == 0)
        {
            _ = StopAsync();
        }
    }

    // Runs the message pump and owns the server proxies for their entire lifetime.
    private void Run()
    {
        try
        {
            using var context = new ApplicationContext();
            using var dispatcher = new WindowsFormsSynchronizationContext();
            using var rig = new OmniRigInterface();
            _ready.SetResult(new Session(context, dispatcher, rig));
            Application.Run(context);
        }
        catch (Exception exception)
        {
            _ready.TrySetException(exception);
        }
        finally
        {
            _stopped.TrySetResult();
        }
    }

    // Serializes COM operations even while COM dispatches nested window messages.
    private async Task<T> InvokeAsync<T>(Func<OmniRigInterface, T> operation)
    {
        await _commands.WaitAsync().ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref _stopping) != 0, this);
            var session = await _ready.Task.ConfigureAwait(false);
            var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            session.Dispatcher.Post(_ =>
            {
                try
                {
                    ObjectDisposedException.ThrowIf(Volatile.Read(ref _stopping) != 0, this);
                    completion.SetResult(operation(session.Rig));
                }
                catch (Exception exception)
                {
                    completion.SetException(exception);
                }
            }, null);
            await Task.WhenAny(completion.Task, _stopped.Task).ConfigureAwait(false);
            if (!completion.Task.IsCompleted)
            {
                throw new InvalidOperationException("A thread de comunicação com o OmniRig encerrou.");
            }

            return await completion.Task.ConfigureAwait(false);
        }
        finally
        {
            _commands.Release();
        }
    }

    // Exits the worker's message loop once no operation owns the COM apartment.
    private async Task StopAsync()
    {
        await _commands.WaitAsync().ConfigureAwait(false);
        try
        {
            var session = await _ready.Task.ConfigureAwait(false);
            session.Dispatcher.Post(_ => session.Context.ExitThread(), null);
        }
        catch (Exception)
        {
            // The message loop could already be unavailable during shutdown.
        }
        finally
        {
            _commands.Release();
        }
    }

    // Reads hardware state and recreates the COM connection after a failed call.
    private OmniRigReading Read(OmniRigInterface rig, OmniRigSlot slot)
    {
        var log = new OmniRigDiagnosticLog(slot);
        try
        {
            var snapshot = log.Measure("Leitura automática do slot", () => rig.ReadRig(slot, log));
            if (ShouldLog(slot, $"status:{snapshot.StatusCode}"))
            {
                log.Record(snapshot.ToDiagnosticText());
                rig.RecordReferenceDetails(log, snapshot.IsOnline);
                log.TrySave();
            }

            return new OmniRigReading(snapshot, null);
        }
        catch (OmniRigNotInstalledException exception)
        {
            LogFailure(slot, log, "OmniRig ausente", exception);
            return new OmniRigReading(null, new OmniRigReadFailure("OmniRig ausente", exception.Message));
        }
        catch (Exception exception)
        {
            LogFailure(slot, log, "Erro COM", exception);
            rig.Disconnect();
            return new OmniRigReading(null, new OmniRigReadFailure("Erro COM", "Falha ao consultar o OmniRig. Consulte o log CAT."));
        }
    }

    // Saves the first sample of a state and each transition instead of logging every tick.
    private bool ShouldLog(OmniRigSlot slot, string state)
    {
        if (_lastLoggedSlot == slot && _lastLoggedState == state)
        {
            return false;
        }

        _lastLoggedSlot = slot;
        _lastLoggedState = state;
        return true;
    }

    // Saves exception details at the beginning of a failure episode.
    private void LogFailure(OmniRigSlot slot, OmniRigDiagnosticLog log, string status, Exception exception)
    {
        if (ShouldLog(slot, status))
        {
            log.RecordException(status, exception);
            log.TrySave();
        }
    }

    private sealed record Session(ApplicationContext Context, WindowsFormsSynchronizationContext Dispatcher, OmniRigInterface Rig);
}

internal sealed record OmniRigReading(OmniRigSnapshot? Snapshot, OmniRigReadFailure? Failure);

internal sealed record OmniRigWriteResult(bool Accepted, string Status);

internal sealed record OmniRigReadFailure(string Status, string Message);
