using System.Diagnostics;
using System.Globalization;
using Microsoft.Web.WebView2.Core;

namespace WebSdrCatSync;

internal sealed class MainForm : Form
{
    private const string DefaultAddress = "https://appr.org.br/index.html";
    private const int RigPollIntervalMilliseconds = 200;
    private const int RigRetryIntervalMilliseconds = 2000;
    private static readonly TimeSpan RigConnectionGrace = TimeSpan.FromSeconds(10);
    private static readonly BrowserPanelText BrowserText = BrowserPanelText.From(CultureInfo.CurrentUICulture);
    private static readonly string DisplayVersion = GetDisplayVersion();
    private readonly BrowserEngine _browserEngine = new();
    private readonly AppSettingsStore _settingsStore = new();
    private readonly AppSettings _settings;
    private readonly WebSdrMonitor _webSdrMonitor;
    private readonly PardinhoTuner _pardinhoTuner;
    private readonly ClassicWebSdrTuner _classicWebSdrTuner;
    private readonly RadioToWebSync _frequencySync;
    private readonly WebToRadioSync _webToRadioSync;
    private readonly OmniRigWorker _omniRig = new();
    private readonly System.Windows.Forms.Timer _rigTimer = new() { Interval = RigPollIntervalMilliseconds };
    private readonly ToolTip _rigAlerts = new() { IsBalloon = true, ToolTipTitle = "OmniRig CAT Control" };
    private readonly TextBox _addressBox = new() { Dock = DockStyle.Fill };
    private readonly Button _backButton = new() { Text = "◀", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(6, 2, 6, 2), TextAlign = ContentAlignment.MiddleCenter };
    private readonly Button _forwardButton = new() { Text = "▶", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(6, 2, 6, 2), TextAlign = ContentAlignment.MiddleCenter };
    private readonly Button _reloadButton = new() { Text = BrowserText.Reload, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
    private readonly Button _favoritesButton = new() { Text = BrowserText.Favorites, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
    private readonly Button _fullScreenButton = new() { Text = BrowserText.FullScreen, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
    private readonly Button _loadButton = new() { Text = BrowserText.LoadSdr, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
    private readonly Button _settingsButton = new() { Text = "Settings", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
    private readonly CheckBox _syncButton = new() { Text = "Sync", AutoSize = true };
    private readonly CheckBox _muteOnTxButton = new() { Text = "Mute on TX", AutoSize = true };
    private readonly Label _syncStatus = new() { AutoEllipsis = true, Dock = DockStyle.Fill, Height = 18 };
    private readonly RadioButton _rig1Button = new() { Text = "RIG1", Checked = true, AutoSize = true };
    private readonly RadioButton _rig2Button = new() { Text = "RIG2", AutoSize = true };
    private readonly Label _rxVfoValue = ValueLabel();
    private readonly Label _txVfoValue = ValueLabel();
    private readonly Label _modeValue = ValueLabel();
    private readonly Label _rigStatusValue = ValueLabel("Status: Aguardando");
    private readonly Label _sdrStatusValue = ValueLabel();
    private readonly Label _monitorStatusValue = ValueLabel();
    private readonly ToolStripStatusLabel _statusLabel = new(BrowserText.Initializing);
    private readonly ToolStripStatusLabel _runtimeLabel = new();
    private readonly ToolStripStatusLabel _rigLabel = new("CAT: não conectado");
    private readonly ContextMenuStrip _favoritesMenu = new();
    private readonly List<string> _sessionFavorites = [];
    private FormBorderStyle _previousBorderStyle;
    private FormWindowState _previousWindowState;
    private bool _isFullScreen;
    private bool _closing;
    private bool _rigReadPending;
    private bool _rigFailureNotified;
    private int _rigSelectionVersion;
    private long? _rigFailureSince;
    private int? _latestRxFrequencyHz;
    private string? _latestPardinhoMode;
    private bool? _latestIsTransmitting;
    private bool _mutedByTx;
    private bool _syncSessionActive;
    private bool _syncInitializationPending;
    private int _syncSessionVersion;

    public MainForm()
    {
        _settings = _settingsStore.Load();
        _webSdrMonitor = new WebSdrMonitor(_browserEngine);
        _pardinhoTuner = new PardinhoTuner(_browserEngine);
        _classicWebSdrTuner = new ClassicWebSdrTuner(_browserEngine);
        _frequencySync = new RadioToWebSync(TuneWebSdrAsync);
        _webToRadioSync = new WebToRadioSync(WriteRadioAsync);
        ApplyApplicationIcon();
        Text = $"WebSdrCatSync V{DisplayVersion}";
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(900, 600);
        Width = 1280;
        Height = 800;
        ApplySavedWindowSettings();
        _rig2Button.Checked = _settings.UseRig2;
        _rig1Button.Checked = !_settings.UseRig2;
        _muteOnTxButton.Checked = _settings.MuteOnTx;
        LoadSavedFavorites();
        _syncButton.Checked = _settings.SyncEnabled;
        KeyPreview = true;
        Controls.Add(_browserEngine.Browser);
        Controls.Add(CreateControlPanel());
        ConfigureEventHandlers();
        Shown += OnShown;
        FormClosed += OnFormClosed;
    }

    // Creates the CAT, browser, and options groups.
    private Control CreateControlPanel()
    {
        var panel = new TableLayoutPanel
        {
            ColumnCount = 3,
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(6),
            RowCount = 1,
        };
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 420));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 210));
        panel.Controls.Add(CreateCatGroup(), 0, 0);
        panel.Controls.Add(CreateWebGroup(), 1, 0);
        panel.Controls.Add(CreateOptionsGroup(), 2, 0);
        return panel;
    }

    // Creates the read-only OmniRig status and slot selection controls.
    private GroupBox CreateCatGroup()
    {
        var group = new GroupBox { Text = "OmniRig CAT Control", Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        var layout = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 4, RowCount = 4, Padding = new Padding(5) };
        for (var index = 0; index < 4; index++) layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        for (var index = 0; index < 4; index++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(_rigStatusValue, 0, 0);
        layout.SetColumnSpan(_rigStatusValue, 4);
        layout.Controls.Add(Caption("RX VFO"), 0, 1);
        layout.Controls.Add(Caption("TX VFO"), 1, 1);
        layout.Controls.Add(Caption("Mode"), 2, 1);
        layout.Controls.Add(_rxVfoValue, 0, 2);
        layout.Controls.Add(_txVfoValue, 1, 2);
        layout.Controls.Add(_modeValue, 2, 2);
        layout.Controls.Add(_rig1Button, 0, 3);
        layout.Controls.Add(_rig2Button, 1, 3);
        layout.Controls.Add(_settingsButton, 2, 3);
        layout.Controls.Add(_syncButton, 3, 3);
        group.Controls.Add(layout);
        return group;
    }

    // Creates the address and navigation controls for the embedded WebSDR.
    private GroupBox CreateWebGroup()
    {
        var group = new GroupBox { Text = BrowserText.GroupTitle, Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        var layout = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 3, RowCount = 2, Padding = new Padding(5) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(Caption("URL:"), 0, 0);
        layout.Controls.Add(_addressBox, 1, 0);
        layout.Controls.Add(_loadButton, 2, 0);

        var commands = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Top,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            Margin = new Padding(0),
            Padding = new Padding(0, 2, 0, 0),
        };
        commands.Controls.AddRange([_backButton, _forwardButton, _reloadButton, _favoritesButton, _fullScreenButton]);
        layout.Controls.Add(commands, 0, 1);
        layout.SetColumnSpan(commands, 3);
        group.Controls.Add(layout);
        return group;
    }

    // Creates optional audio behavior that is independent of frequency synchronization.
    private GroupBox CreateOptionsGroup()
    {
        var group = new GroupBox { Text = "Options", Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        var layout = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(7) };
        layout.Controls.Add(_muteOnTxButton);
        group.Controls.Add(layout);
        return group;
    }

    // Creates the shared status bar for browser, runtime, and CAT diagnostics.
    private StatusStrip CreateStatusBar()
    {
        var statusBar = new StatusStrip { Dock = DockStyle.Bottom };
        statusBar.Items.Add(_statusLabel); statusBar.Items.Add(new ToolStripStatusLabel { Spring = true }); statusBar.Items.Add(_runtimeLabel); statusBar.Items.Add(new ToolStripStatusLabel { Text = " | " }); statusBar.Items.Add(_rigLabel);
        return statusBar;
    }

    // Wires visual controls to browser and read-only CAT commands.
    private void ConfigureEventHandlers()
    {
        _backButton.Click += (_, _) => _browserEngine.Browser.CoreWebView2?.GoBack(); _forwardButton.Click += (_, _) => _browserEngine.Browser.CoreWebView2?.GoForward(); _reloadButton.Click += (_, _) => _browserEngine.Browser.CoreWebView2?.Reload();
        _loadButton.Click += (_, _) => NavigateFromAddressBar(); _addressBox.KeyDown += OnAddressBoxKeyDown; _favoritesButton.Click += (_, _) => ShowFavoritesMenu(); _fullScreenButton.Click += (_, _) => ToggleFullScreen(); KeyDown += OnMainFormKeyDown;
        _settingsButton.Click += async (_, _) => await OpenOmniRigSettingsAsync();
        _syncButton.CheckedChanged += OnSyncChanged;
        _muteOnTxButton.CheckedChanged += OnMuteOnTxChanged;
        _rig1Button.CheckedChanged += OnRigSelectionChanged;
        _rig2Button.CheckedChanged += OnRigSelectionChanged;
        _rigTimer.Tick += async (_, _) => await PollRigAsync();
        _browserEngine.NavigationStarting += OnNavigationStarting;
        _browserEngine.NavigationCompleted += OnNavigationCompleted;
        _webSdrMonitor.StateChanged += OnWebSdrMonitorStateChanged;
    }

    // Initializes WebView2 after the form receives a window handle.
    private async void OnShown(object? sender, EventArgs e)
    {
        StartRigMonitoring();
        try
        {
            await _browserEngine.InitializeAsync();
            if (_settings.ZoomFactor is double zoomFactor) _browserEngine.ZoomFactor = zoomFactor;
            ApplyMuteOnTx();
            Navigate(_settings.LastAddress ?? DefaultAddress);
        }
        catch (Exception exception) { _statusLabel.Text = BrowserText.InitializationFailed; MessageBox.Show(this, exception.Message, "WebView2", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    // Opens OmniRig settings only after an explicit user click.
    private async Task OpenOmniRigSettingsAsync()
    {
        _settingsButton.Enabled = false;
        UpdateSyncAvailability();
        try
        {
            await _omniRig.OpenSettingsAsync();
        }
        catch (Exception exception)
        {
            if (!_closing)
            {
                _rigAlerts.Show($"Falha ao abrir Settings. {exception.GetBaseException().Message}", _settingsButton, 7000);
            }
        }
        finally
        {
            if (!_closing)
            {
                _settingsButton.Enabled = true;
                UpdateSyncAvailability();
            }
        }
    }

    // Navigates when the user confirms an address in the command bar.
    private void NavigateFromAddressBar() => Navigate(_addressBox.Text);

    // Validates an address before sending it to WebView2.
    private void Navigate(string address)
    {
        if (_browserEngine.Navigate(address)) return;
        _statusLabel.Text = BrowserText.InvalidAddress;
    }

    // Clears the previous receiver state before loading a new document.
    private void OnNavigationStarting(object? sender, NavigationStartingEventArgs e)
    {
        _addressBox.Text = e.Uri;
        _webSdrMonitor.Reset();
        _sdrStatusValue.Text = BrowserText.LoadingSdr;
        _statusLabel.Text = BrowserText.Loading;
        UpdateNavigationButtons();
    }

    // Starts monitoring automatically after a document loads and reports navigation failures separately.
    private void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (e.IsSuccess)
        {
            _sdrStatusValue.Text = BrowserText.SdrLoaded;
            _statusLabel.Text = BrowserText.Ready;
            if (_browserEngine.Browser.Source is Uri address)
            {
                _webSdrMonitor.MonitorPage(address);
            }
        }
        else
        {
            _webSdrMonitor.Reset();
            _sdrStatusValue.Text = BrowserText.PageLoadFailed;
            _statusLabel.Text = string.Format(CultureInfo.CurrentUICulture, BrowserText.NavigationFailedFormat, e.WebErrorStatus);
        }

        UpdateNavigationButtons();
    }

    // Reads native page changes and forwards only supported states after Sync is armed.
    private void OnWebSdrMonitorStateChanged(object? sender, WebSdrState state)
    {
        var text = state.ToDisplayText();
        _monitorStatusValue.Text = string.IsNullOrEmpty(text) ? string.Empty : $"· {text}";
        UpdateSyncAvailability();
        if (_syncButton.Checked && _syncSessionActive && !_syncInitializationPending && _latestIsTransmitting != true && TryGetWebState(state, out var webState) &&
            !_frequencySync.IsExpectedState(webState))
        {
            _ = FollowWebAsync(webState);
        }
    }

    // Starts or pauses the sync session without changing the operator's Sync selection.
    private void UpdateSyncAvailability()
    {
        var available = !_closing && _settingsButton.Enabled && _latestRxFrequencyHz is > 0 &&
            _webSdrMonitor.CurrentState.Status == WebSdrMonitorStatus.Monitoring &&
            (_pardinhoTuner.IsAvailable || _classicWebSdrTuner.IsAvailable);
        if (!available && _syncSessionActive)
        {
            StopSyncSession();
        }

        if (available && _syncButton.Checked && !_syncSessionActive)
        {
            StartSyncSession();
        }
    }

    // Applies the operator's audio preference without coupling it to Sync.
    private void OnMuteOnTxChanged(object? sender, EventArgs e) => ApplyMuteOnTx();

    // Mutes only audio previously muted by this feature, preserving unrelated browser state.
    private void ApplyMuteOnTx()
    {
        var shouldMute = _muteOnTxButton.Checked && _latestIsTransmitting == true;
        if (shouldMute == _mutedByTx || !_browserEngine.IsReady)
        {
            return;
        }

        _browserEngine.SetMuted(shouldMute);
        _mutedByTx = shouldMute;
    }

    // Applies the operator's saved or explicit Sync selection without disabling the control.
    private void OnSyncChanged(object? sender, EventArgs e)
    {
        if (!_syncButton.Checked)
        {
            StopSyncSession();
            return;
        }

        if (!_syncSessionActive && _latestRxFrequencyHz is > 0 &&
            _webSdrMonitor.CurrentState.Status == WebSdrMonitorStatus.Monitoring &&
            (_pardinhoTuner.IsAvailable || _classicWebSdrTuner.IsAvailable))
        {
            StartSyncSession();
        }
    }

    // Starts a new synchronization session only while both the rig and a supported WebSDR are ready.
    private void StartSyncSession()
    {
        if (_syncSessionActive || _latestRxFrequencyHz is not int frequencyHz)
        {
            return;
        }

        _syncSessionActive = true;
        _syncInitializationPending = true;
        var sessionVersion = ++_syncSessionVersion;
        _frequencySync.Start();
        SetSyncStatus("Sync: rádio → Pardinho");
        _ = CompleteSyncInitializationAsync(sessionVersion);
    }

    // Pauses synchronization without changing the persisted Sync preference.
    private void StopSyncSession()
    {
        _syncSessionActive = false;
        _syncInitializationPending = false;
        _syncSessionVersion++;
        _frequencySync.Stop();
        _webToRadioSync.Stop();
        SetSyncStatus(string.Empty);
    }

    // Lets the radio establish the initial page state before page changes may write back through CAT.
    private async Task CompleteSyncInitializationAsync(int sessionVersion)
    {
        while (IsCurrentSyncSession(sessionVersion) && _latestRxFrequencyHz is int frequencyHz)
        {
            var radioState = new RadioSyncState(frequencyHz, _latestPardinhoMode ?? "LSB");
            await FollowRadioAsync(radioState.FrequencyHz, radioState.Mode);

            if (!IsCurrentSyncSession(sessionVersion))
            {
                return;
            }

            if (_latestRxFrequencyHz != radioState.FrequencyHz || _latestPardinhoMode != radioState.Mode)
            {
                continue;
            }

            if (TryGetWebState(_webSdrMonitor.CurrentState, out var webState))
            {
                _webToRadioSync.Start(webState);
                _syncInitializationPending = false;
            }

            return;
        }
    }

    private bool IsCurrentSyncSession(int sessionVersion) =>
        !_closing && _syncButton.Checked && _syncSessionActive && sessionVersion == _syncSessionVersion;

    // Applies the latest radio value without blocking the browser or the CAT polling loop.
    private async Task FollowRadioAsync(int frequencyHz, string? mode)
    {
        if (string.IsNullOrWhiteSpace(mode))
        {
            SetSyncStatus("Sync: modo CAT ainda nao e suportado pelo Pardinho.");
            return;
        }

        var status = await _frequencySync.FollowAsync(new RadioSyncState(frequencyHz, mode));
        if (!_closing && _syncButton.Checked && status is not null)
        {
            SetSyncStatus(status);
        }
    }

    // Selects the active receiver adapter while preserving the same normalized sync state.
    private Task<string> TuneWebSdrAsync(RadioSyncState state, CancellationToken cancellationToken) =>
        _pardinhoTuner.IsAvailable
            ? _pardinhoTuner.TuneAsync(state, cancellationToken)
            : _classicWebSdrTuner.TuneAsync(state, cancellationToken);

    // Sends a coalesced WebSDR state through the OmniRig worker and never exposes COM to the page.
    private async Task<OmniRigWriteResult> WriteRadioAsync(RadioSyncState state, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = await _omniRig.WriteAsync(SelectedRig, state);
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    // Lets native page controls drive the selected Rig only after a state change following the baseline.
    private async Task FollowWebAsync(RadioSyncState state)
    {
        var status = await _webToRadioSync.ObserveAsync(state);
        if (!_closing && _syncButton.Checked && status is not null)
        {
            SetSyncStatus(status);
        }
    }

    // Converts the monitor state into the intentionally small common mode set.
    private static bool TryGetWebState(WebSdrState state, out RadioSyncState syncState)
    {
        var mode = state.Mode?.Trim().ToUpperInvariant();
        if (state.Status == WebSdrMonitorStatus.Monitoring && state.FrequencyHz is double frequency &&
            frequency is > 0 and <= int.MaxValue && mode is "LSB" or "USB" or "AM" or "CW" or "FM")
        {
            syncState = new RadioSyncState((int)Math.Round(frequency), mode);
            return true;
        }

        syncState = default!;
        return false;
    }

    // Shows readback details without replacing the connection status.
    private void SetSyncStatus(string status)
    {
        _syncStatus.Text = status;
        _rigAlerts.SetToolTip(_syncStatus, status);
    }

    // Enables browser history commands only when they are available.
    private void UpdateNavigationButtons()
    {
        _backButton.Enabled = _browserEngine.Browser.CoreWebView2?.CanGoBack == true; _forwardButton.Enabled = _browserEngine.Browser.CoreWebView2?.CanGoForward == true;
    }

    // Starts monitoring the newly selected slot and clears any readings from the previous slot.
    private void StartRigMonitoring()
    {
        _rigSelectionVersion++;
        _rigFailureSince = Stopwatch.GetTimestamp();
        _rigFailureNotified = false;
        _rigAlerts.Hide(_rigStatusValue);
        _rigTimer.Interval = RigPollIntervalMilliseconds;
        _rigTimer.Start();
        DisplayRigState("Conectando...", $"CAT {SelectedRig.DisplayName}: conectando...");
        _ = PollRigAsync();
    }

    // Restarts monitoring once for the radio button that becomes checked.
    private void OnRigSelectionChanged(object? sender, EventArgs e)
    {
        if (!_closing && sender is RadioButton { Checked: true })
        {
            StartRigMonitoring();
        }
    }

    private OmniRigSlot SelectedRig => _rig2Button.Checked ? OmniRigSlot.Rig2 : OmniRigSlot.Rig1;

    // Queues one read at a time and ignores results for a slot that is no longer selected.
    private async Task PollRigAsync()
    {
        if (_closing || _rigReadPending || !_settingsButton.Enabled)
        {
            return;
        }

        var slot = SelectedRig;
        var selectionVersion = _rigSelectionVersion;
        _rigReadPending = true;
        try
        {
            var reading = await _omniRig.ReadAsync(slot);
            if (!_closing && selectionVersion == _rigSelectionVersion)
            {
                ApplyRigReading(slot, reading);
            }
        }
        catch (Exception exception)
        {
            if (!_closing && selectionVersion == _rigSelectionVersion)
            {
                var failure = new OmniRigReadFailure("Erro COM", exception.GetBaseException().Message);
                ApplyRigReading(slot, new OmniRigReading(null, failure));
            }
        }
        finally
        {
            _rigReadPending = false;
        }
    }

    // Presents a valid snapshot immediately and allows time for temporary failures to recover.
    private void ApplyRigReading(OmniRigSlot slot, OmniRigReading reading)
    {
        var snapshot = reading.Snapshot;
        if (snapshot is { IsOnline: true })
        {
            _rigFailureSince = null;
            if (_rigFailureNotified)
            {
                _rigAlerts.Hide(_rigStatusValue);
                _rigFailureNotified = false;
            }

            SetRigPollInterval(RigPollIntervalMilliseconds);
            DisplayRigState("On-line", snapshot.ToDiagnosticText(), snapshot);
            return;
        }

        _rigFailureSince ??= Stopwatch.GetTimestamp();
        if (Stopwatch.GetElapsedTime(_rigFailureSince.Value) < RigConnectionGrace)
        {
            DisplayRigState("Conectando...", $"CAT {slot.DisplayName}: aguardando resposta...");
            return;
        }

        SetRigPollInterval(RigRetryIntervalMilliseconds);
        var status = reading.Failure?.Status ?? snapshot?.StatusCode switch
        {
            0 => "Rig não configurado",
            1 => "Rig desabilitado",
            2 => "Porta ocupada",
            _ => "Off-line",
        };
        var message = reading.Failure?.Message ?? snapshot?.GetOfflineMessage() ?? "Leitura CAT indisponível.";
        DisplayRigState(status, snapshot?.ToDiagnosticText() ?? $"CAT {slot.DisplayName}: {status}");
        if (!_rigFailureNotified)
        {
            _rigFailureNotified = true;
            _rigAlerts.Show(message, _rigStatusValue, 7000);
        }
    }

    // Updates all CAT values together so an offline slot never shows stale frequencies.
    private void DisplayRigState(string status, string diagnostic, OmniRigSnapshot? snapshot = null)
    {
        _latestRxFrequencyHz = snapshot?.RxFrequencyHz;
        _latestPardinhoMode = snapshot?.PardinhoMode;
        _latestIsTransmitting = snapshot?.IsTransmitting;
        if (snapshot is { RxFrequencyHz: int rxFrequency, PardinhoMode: { } mode })
        {
            var confirmation = _webToRadioSync.Confirm(new RadioSyncState(rxFrequency, mode));
            if (confirmation is not null)
            {
                SetSyncStatus(confirmation);
            }
        }
        _rigStatusValue.Text = $"Status: {status}";
        _rigLabel.Text = diagnostic;
        _rxVfoValue.Text = snapshot?.RxFrequencyHz?.ToString("N0") ?? "—";
        _txVfoValue.Text = snapshot?.TxFrequencyHz?.ToString("N0") ?? "—";
        _modeValue.Text = snapshot?.ModeText ?? "—";
        UpdateSyncAvailability();
        ApplyMuteOnTx();
        if (_syncButton.Checked && _syncSessionActive && _latestRxFrequencyHz is int frequencyHz)
        {
            _ = FollowRadioAsync(frequencyHz, _latestPardinhoMode);
        }
    }

    // Changes the polling cadence only when the connection state calls for it.
    private void SetRigPollInterval(int milliseconds)
    {
        if (_rigTimer.Interval != milliseconds)
        {
            _rigTimer.Interval = milliseconds;
        }
    }

    // Displays saved favorites and opens the editor without exposing browser internals to the page.
    private void ShowFavoritesMenu()
    {
        _favoritesMenu.Items.Clear(); var currentAddress = _browserEngine.Browser.Source?.ToString();
        _favoritesMenu.Items.Add(new ToolStripMenuItem(BrowserText.AddCurrentPage, null, (_, _) => AddFavorite(currentAddress)) { Enabled = !string.IsNullOrWhiteSpace(currentAddress) });
        _favoritesMenu.Items.Add(new ToolStripMenuItem(BrowserText.EditFavorites, null, (_, _) => EditFavorites()));
        _favoritesMenu.Items.Add(new ToolStripSeparator());
        foreach (var address in _sessionFavorites) _favoritesMenu.Items.Add(new ToolStripMenuItem(address, null, (_, _) => Navigate(address)));
        _favoritesMenu.Show(_favoritesButton, new Point(0, _favoritesButton.Height));
    }

    // Adds the active HTTP or HTTPS page to the saved favorites list.
    private void AddFavorite(string? address)
    {
        if (string.IsNullOrWhiteSpace(address) || _sessionFavorites.Contains(address)) return;
        _sessionFavorites.Add(address); _statusLabel.Text = BrowserText.FavoriteAdded;
    }

    // Applies additions, removals, and ordering only after the user confirms the editor.
    private void EditFavorites()
    {
        using var editor = new FavoriteEditorForm(_sessionFavorites, BrowserText);
        if (editor.ShowDialog(this) != DialogResult.OK) return;
        _sessionFavorites.Clear();
        _sessionFavorites.AddRange(editor.Favorites);
        _statusLabel.Text = BrowserText.FavoritesUpdated;
    }

    // Loads saved user entries without inserting a fixed favorite.
    private void LoadSavedFavorites()
    {
        foreach (var address in _settings.Favorites)
        {
            if (Uri.TryCreate(address, UriKind.Absolute, out var uri) &&
                uri.Scheme is "http" or "https" && !_sessionFavorites.Contains(address))
            {
                _sessionFavorites.Add(address);
            }
        }
    }

    // Restores valid saved bounds while keeping the form visible on an available screen.
    private void ApplySavedWindowSettings()
    {
        if (_settings.WindowBounds is not Rectangle bounds || bounds.Width < MinimumSize.Width || bounds.Height < MinimumSize.Height ||
            !Screen.AllScreens.Any(screen => screen.WorkingArea.IntersectsWith(bounds)))
        {
            return;
        }

        StartPosition = FormStartPosition.Manual;
        Bounds = bounds;
        if (_settings.IsMaximized) WindowState = FormWindowState.Maximized;
    }

    // Captures the current user-facing preferences before native controls are disposed.
    private void SaveSettings()
    {
        var bounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
        _settings.Favorites = _sessionFavorites.ToList();
        _settings.LastAddress = _browserEngine.Browser.Source?.ToString();
        _settings.ZoomFactor = _browserEngine.ZoomFactor;
        _settings.UseRig2 = _rig2Button.Checked;
        _settings.MuteOnTx = _muteOnTxButton.Checked;
        _settings.SyncEnabled = _syncButton.Checked;
        _settings.WindowBounds = bounds;
        _settings.IsMaximized = WindowState == FormWindowState.Maximized;
        _settingsStore.Save(_settings);
    }

    // Handles keyboard shortcuts that are local to the application window.
    private void OnMainFormKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.F11) { ToggleFullScreen(); e.Handled = true; }
        else if (e.Control && e.KeyCode == Keys.L) { _addressBox.Focus(); _addressBox.SelectAll(); e.Handled = true; }
    }

    // Navigates when Enter is pressed in the address field.
    private void OnAddressBoxKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Enter) return;
        NavigateFromAddressBar(); e.SuppressKeyPress = true;
    }

    // Toggles a standard windowed full-screen view without changing browser security.
    private void ToggleFullScreen()
    {
        if (!_isFullScreen) { _previousBorderStyle = FormBorderStyle; _previousWindowState = WindowState; FormBorderStyle = FormBorderStyle.None; WindowState = FormWindowState.Maximized; _isFullScreen = true; return; }
        FormBorderStyle = _previousBorderStyle; WindowState = _previousWindowState; _isFullScreen = false;
    }

    // Disposes browser and COM proxy resources when the application closes.
    private void OnFormClosed(object? sender, FormClosedEventArgs e)
    {
        SaveSettings();
        _closing = true;
        _rigTimer.Dispose();
        _frequencySync.Dispose();
        _webToRadioSync.Dispose();
        if (_mutedByTx)
        {
            _browserEngine.SetMuted(false);
        }
        _rigAlerts.Dispose();
        _omniRig.Dispose();
        _webSdrMonitor.Dispose();
        _browserEngine.Dispose();
    }

    private static Label Caption(string text) => new() { Text = text, AutoSize = true, Anchor = AnchorStyles.Left };
    private static Label ValueLabel(string text = "—") => new() { Text = text, AutoSize = true, Anchor = AnchorStyles.Left };

    // Formats the assembly version without the build metadata appended by publish tooling.
    private static string GetDisplayVersion()
    {
        var version = typeof(MainForm).Assembly.GetName().Version;
        return version is null ? "0.0.0" : $"{version.Major}.{version.Minor}.{version.Build}";
    }

    // Applies the executable icon to the form title bar and taskbar entry.
    private void ApplyApplicationIcon()
    {
        try
        {
            var iconPath = Path.Combine(AppContext.BaseDirectory, "assets", "WebSdrCatSync.ico");
            if (File.Exists(iconPath))
            {
                Icon = new System.Drawing.Icon(iconPath);
            }
        }
        catch (ArgumentException)
        {
            // A missing or invalid optional icon must not prevent startup.
        }
    }

    // Provides browser-panel strings from the Windows UI culture with English fallback.
    internal sealed record BrowserPanelText(
        string GroupTitle,
        string LoadSdr,
        string Reload,
        string Favorites,
        string FullScreen,
        string Initializing,
        string InitializationFailed,
        string InvalidAddress,
        string LoadingSdr,
        string Loading,
        string SdrLoaded,
        string Ready,
        string PageLoadFailed,
        string NavigationFailedFormat,
        string AddCurrentPage,
        string FavoriteAdded,
        string EditFavorites,
        string FavoritesUpdated,
        string FavoriteEditorTitle,
        string FavoriteAddress,
        string AddFavorite,
        string RemoveFavorite,
        string MoveFavoriteUp,
        string MoveFavoriteDown,
        string Confirm,
        string Cancel)
    {
        // Selects Portuguese only for Portuguese Windows UI cultures.
        public static BrowserPanelText From(CultureInfo culture) =>
            culture.TwoLetterISOLanguageName.Equals("pt", StringComparison.OrdinalIgnoreCase)
                ? new BrowserPanelText(
                    "Controle Web SDR", "Carregar SDR", "Atualizar", "Favoritos", "Tela cheia",
                    "Inicializando WebView2...", "Falha ao inicializar o WebView2", "Use um endereço HTTP ou HTTPS válido.",
                    "Carregando SDR...", "Carregando...", "SDR carregado", "Pronto", "Falha ao carregar a página.",
                    "Falha na navegação: {0}", "Adicionar página atual", "Favorito adicionado.",
                    "Editar favoritos...", "Favoritos atualizados.", "Editar favoritos", "Endereço HTTP/HTTPS:",
                    "Adicionar", "Remover", "Subir", "Descer", "OK", "Cancelar")
                : new BrowserPanelText(
                    "Web SDR Control", "Load SDR", "Refresh", "Favorites", "Full screen",
                    "Initializing WebView2...", "Failed to initialize WebView2", "Use a valid HTTP or HTTPS address.",
                    "Loading SDR...", "Loading...", "SDR loaded", "Ready", "Failed to load the page.",
                    "Navigation failed: {0}", "Add current page", "Favorite added.",
                    "Edit favorites...", "Favorites updated.", "Edit favorites", "HTTP/HTTPS address:",
                    "Add", "Remove", "Move up", "Move down", "OK", "Cancel");
    }
}
