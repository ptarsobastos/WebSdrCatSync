using System.Diagnostics;
using System.Text.Json;

namespace WebSdrCatSync;

internal sealed class WebSdrMonitor : IDisposable
{
    private const int PollIntervalMilliseconds = 200;
    private const int RetryIntervalMilliseconds = 2000;
    private static readonly TimeSpan ApiDetectionTimeout = TimeSpan.FromSeconds(5);
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private readonly BrowserEngine _browserEngine;
    private readonly System.Windows.Forms.Timer _timer;
    private IWebSdrAdapter? _adapter;
    private Uri? _pageAddress;
    private string? _readScript;
    private long _sessionId;
    private long _lastApiResponse;
    private bool _isReading;
    private bool _isDisposed;

    public WebSdrMonitor(BrowserEngine browserEngine)
    {
        _browserEngine = browserEngine;
        _timer = new System.Windows.Forms.Timer { Interval = PollIntervalMilliseconds };
        _timer.Tick += OnTimerTick;
        CurrentState = CreateState(WebSdrMonitorStatus.Inactive, string.Empty);
    }

    public event EventHandler<WebSdrState>? StateChanged;

    public WebSdrState CurrentState { get; private set; }

    // Starts a read-only probe for the newly loaded HTTP or HTTPS document.
    public void MonitorPage(Uri address)
    {
        if (_isDisposed)
        {
            return;
        }

        StopPolling();
        if (address.Scheme is not ("http" or "https"))
        {
            Publish(CreateState(WebSdrMonitorStatus.Inactive, string.Empty));
            return;
        }

        _pageAddress = address;
        _adapter = WebSdrAdapterResolver.Find(address);
        _readScript = _adapter.CreateReadScript(address);
        _lastApiResponse = Stopwatch.GetTimestamp();
        _timer.Interval = PollIntervalMilliseconds;
        _timer.Start();
        Publish(CreateState(WebSdrMonitorStatus.WaitingForPage, "Verificando compatibilidade..."));
        _ = ReadPageStateAsync();
    }

    // Clears the old page and its data before a navigation or after a load failure.
    public void Reset()
    {
        StopPolling();
        Publish(CreateState(WebSdrMonitorStatus.Inactive, string.Empty));
    }

    // Releases the UI timer when the application is closed.
    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        StopPolling();
        _timer.Dispose();
    }

    // Runs the next poll on the UI thread.
    private void OnTimerTick(object? sender, EventArgs e)
    {
        _ = ReadPageStateAsync();
    }

    // Avoids overlapping WebView2 script requests while polling at a fixed interval.
    private async Task ReadPageStateAsync()
    {
        if (_isDisposed || _isReading || !_timer.Enabled || _adapter is not { } adapter ||
            _pageAddress is not Uri address || _readScript is not string script)
        {
            return;
        }

        var sessionId = _sessionId;
        _isReading = true;
        try
        {
            var response = await _browserEngine.ExecuteReadOnlyScriptAsync(address, script);
            if (!IsCurrentSession(sessionId))
            {
                return;
            }

            var snapshot = response is null ? null : JsonSerializer.Deserialize<JavaScriptSnapshot>(response, JsonOptions);
            if (snapshot?.FrequencyHz is not double frequency || !double.IsFinite(frequency) ||
                frequency <= 0 || string.IsNullOrWhiteSpace(snapshot.Mode) || snapshot.Mode.Length > 32)
            {
                ReportMissingApi();
                return;
            }

            _lastApiResponse = Stopwatch.GetTimestamp();
            if (_timer.Interval != PollIntervalMilliseconds)
            {
                _timer.Interval = PollIntervalMilliseconds;
            }

            Publish(new WebSdrState(
                WebSdrMonitorStatus.Monitoring,
                adapter.DisplayName,
                frequency,
                snapshot.Mode,
                snapshot.BandwidthHz,
                snapshot.LowCutHz,
                snapshot.HighCutHz,
                snapshot.Band,
                DateTimeOffset.Now,
                "Leitura atualizada."));
        }
        catch (JsonException)
        {
            ReportReadError(sessionId, "Resposta JavaScript inválida.");
        }
        catch (Exception)
        {
            ReportReadError(sessionId, "Falha ao consultar a página.");
        }
        finally
        {
            _isReading = false;
        }
    }

    // Reports an unrecognized API and slows probing so a late-initializing receiver can recover.
    private void ReportMissingApi()
    {
        if (Stopwatch.GetElapsedTime(_lastApiResponse) >= ApiDetectionTimeout)
        {
            ReportReadIssue(WebSdrMonitorStatus.Unsupported, "API WebSDR não reconhecida.");
            return;
        }

        if (CurrentState.Status != WebSdrMonitorStatus.WaitingForPage)
        {
            Publish(CreateState(WebSdrMonitorStatus.WaitingForPage, "Verificando compatibilidade..."));
        }
    }

    // Reports a failure only if the probe still belongs to the running session.
    private void ReportReadError(long sessionId, string detail)
    {
        if (IsCurrentSession(sessionId))
        {
            ReportReadIssue(WebSdrMonitorStatus.Error, detail);
        }
    }

    // Backs off on failures without duplicating the same diagnostic on every retry.
    private void ReportReadIssue(WebSdrMonitorStatus status, string detail)
    {
        if (_timer.Interval != RetryIntervalMilliseconds)
        {
            _timer.Interval = RetryIntervalMilliseconds;
        }

        if (CurrentState.Status != status || CurrentState.Detail != detail)
        {
            Publish(CreateState(status, detail));
        }
    }

    // Invalidates an in-flight result before navigation or shutdown.
    private void StopPolling()
    {
        _timer.Stop();
        _readScript = null;
        _pageAddress = null;
        _adapter = null;
        _sessionId++;
    }

    // Checks whether an asynchronous read still belongs to the current monitoring session.
    private bool IsCurrentSession(long sessionId) => !_isDisposed && _timer.Enabled && sessionId == _sessionId;

    // Updates observers with a diagnostic state generated by this monitor only.
    private void Publish(WebSdrState state)
    {
        CurrentState = state;
        StateChanged?.Invoke(this, state);
    }

    // Creates a status without reusing data from the previous receiver.
    private WebSdrState CreateState(WebSdrMonitorStatus status, string detail)
    {
        return new WebSdrState(status, _adapter?.DisplayName ?? "WebSDR", null, null, null, null, null, null, DateTimeOffset.Now, detail);
    }

    private sealed class JavaScriptSnapshot
    {
        public double? FrequencyHz { get; init; }

        public string? Mode { get; init; }

        public double? BandwidthHz { get; init; }

        public double? LowCutHz { get; init; }

        public double? HighCutHz { get; init; }

        public int? Band { get; init; }
    }
}
