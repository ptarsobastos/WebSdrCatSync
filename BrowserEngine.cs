using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace WebSdrCatSync;

internal sealed class BrowserEngine : IDisposable
{
    private bool _isDisposed;
    private ulong? _navigationId;
    private bool _documentReady;

    public BrowserEngine()
    {
        Browser = new WebView2
        {
            Dock = DockStyle.Fill,
        };
    }

    public WebView2 Browser { get; }

    public event EventHandler<NavigationStartingEventArgs>? NavigationStarting;
    public event EventHandler<CoreWebView2NavigationCompletedEventArgs>? NavigationCompleted;

    public string? RuntimeVersion => Browser.CoreWebView2?.Environment.BrowserVersionString;

    public bool IsReady => !_isDisposed && Browser.CoreWebView2 is not null;

    public double ZoomFactor
    {
        get => Browser.ZoomFactor;
        set
        {
            if (!_isDisposed && double.IsFinite(value) && value is >= 0.25 and <= 5)
            {
                Browser.ZoomFactor = value;
            }
        }
    }

    // Mutes browser audio without running code in the loaded page.
    public void SetMuted(bool muted)
    {
        if (!_isDisposed && Browser.CoreWebView2 is { } webView)
        {
            webView.IsMuted = muted;
        }
    }

    public BrowserDocument? ActiveDocument =>
        !_isDisposed && _documentReady && _navigationId is ulong id &&
        Uri.TryCreate(Browser.CoreWebView2?.Source, UriKind.Absolute, out Uri? address)
            ? new BrowserDocument(id, address)
            : null;

    // Initializes WebView2 with the installed Evergreen Runtime and keeps browser security defaults.
    public async Task InitializeAsync()
    {
        await Browser.EnsureCoreWebView2Async();

        Browser.CoreWebView2.Settings.AreDevToolsEnabled = false;
        Browser.CoreWebView2.NavigationStarting += OnNavigationStarting;
        Browser.CoreWebView2.NavigationCompleted += OnNavigationCompleted;
    }

    // Navigates to an HTTP or HTTPS address and completes a host entered without a scheme.
    public bool Navigate(string address)
    {
        var candidate = address.Trim();
        if (!candidate.Contains("://", StringComparison.Ordinal))
        {
            candidate = $"https://{candidate}";
        }

        if (!Uri.TryCreate(candidate, UriKind.Absolute, out Uri? uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return false;
        }

        Browser.CoreWebView2?.Navigate(uri.AbsoluteUri);
        return Browser.CoreWebView2 is not null;
    }

    // Reads only the current top-level document and discards results from replaced documents.
    public Task<string?> ExecuteReadOnlyScriptAsync(Uri expectedOrigin, string script) =>
        ExecuteForCurrentOriginAsync(expectedOrigin, script);

    // Dispatches an adapter operation only for the same completed top-level navigation.
    public Task<string?> ExecuteDocumentScriptAsync(BrowserDocument expectedDocument, string script) =>
        ActiveDocument == expectedDocument
            ? ExecuteForCurrentOriginAsync(expectedDocument.Address, script)
            : Task.FromResult<string?>(null);

    // Rejects results that arrive after a navigation replaces the original document.
    private async Task<string?> ExecuteForCurrentOriginAsync(Uri expectedOrigin, string script)
    {
        if (_isDisposed || !_documentReady || Browser.CoreWebView2 is not { } webView ||
            !IsCurrentDocumentFromOrigin(webView.Source, expectedOrigin))
        {
            return null;
        }

        var navigationId = _navigationId;
        var result = await webView.ExecuteScriptAsync(script);
        return !_isDisposed && _documentReady && navigationId == _navigationId ? result : null;
    }

    // Releases the browser control and its native resources.
    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        Browser.Dispose();
    }

    // Invalidates the previous document as soon as a top-level navigation starts.
    private void OnNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        _documentReady = false;
        _navigationId = e.NavigationId;
        NavigationStarting?.Invoke(this, new NavigationStartingEventArgs(e.Uri));
    }

    // Ignores completion events from navigations that have already been superseded.
    private void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (e.NavigationId != _navigationId)
        {
            return;
        }

        _documentReady = e.IsSuccess;
        NavigationCompleted?.Invoke(this, e);
    }

    // Compares scheme, host, and port so a monitor cannot run on another origin.
    private static bool IsCurrentDocumentFromOrigin(string? address, Uri expectedOrigin)
    {
        return Uri.TryCreate(address, UriKind.Absolute, out Uri? current)
            && string.Equals(current.Scheme, expectedOrigin.Scheme, StringComparison.OrdinalIgnoreCase)
            && string.Equals(current.Host, expectedOrigin.Host, StringComparison.OrdinalIgnoreCase)
            && current.Port == expectedOrigin.Port;
    }
}

internal sealed record BrowserDocument(ulong NavigationId, Uri Address);

internal sealed class NavigationStartingEventArgs : EventArgs
{
    public NavigationStartingEventArgs(string uri)
    {
        Uri = uri;
    }

    public string Uri { get; }
}
