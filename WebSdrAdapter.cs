using System.Text.Json;

namespace WebSdrCatSync;

internal interface IWebSdrAdapter
{
    string DisplayName { get; }

    bool MatchesSite(Uri address);

    string CreateReadScript(Uri address);
}

internal static class WebSdrAdapterResolver
{
    private static readonly IWebSdrAdapter[] Adapters =
    [
        new PardinhoAdapter(),
        new K1RaAdapter(),
    ];

    private static readonly IWebSdrAdapter ClassicAdapter = new ClassicWebSdrAdapter();

    // Uses a site-specific profile when available and tries the classic API everywhere else.
    public static IWebSdrAdapter Find(Uri address) =>
        Adapters.FirstOrDefault(adapter => adapter.MatchesSite(address)) ?? ClassicAdapter;
}

internal abstract class WebSdrAdapterBase : IWebSdrAdapter
{
    public abstract string DisplayName { get; }

    protected abstract Uri? SiteOrigin { get; }

    // Matches an optional site profile without restricting which addresses can be probed.
    public bool MatchesSite(Uri address)
    {
        return SiteOrigin is Uri origin
            && string.Equals(address.Scheme, origin.Scheme, StringComparison.OrdinalIgnoreCase)
            && string.Equals(address.IdnHost, origin.IdnHost, StringComparison.OrdinalIgnoreCase)
            && address.Port == origin.Port;
    }

    // Detects and reads classic WebSDR state without calling page controls or modifying it.
    public string CreateReadScript(Uri address)
    {
        var origin = JsonSerializer.Serialize(address.GetComponents(UriComponents.SchemeAndServer, UriFormat.UriEscaped));
        return $$"""
            (() => {
                if (location.origin !== new URL({{origin}}).origin) return null;

                const asNumber = value => typeof value === 'number' && Number.isFinite(value) ? value : null;
                const rawMode = window.mode;
                const mode = typeof rawMode === 'string' && rawMode.length <= 32 ? rawMode.trim() : '';
                const frequencyKHz = typeof window.nominalfreq === 'function'
                    ? asNumber(window.nominalfreq())
                    : asNumber(window.freq);
                if (frequencyKHz === null || frequencyKHz <= 0 || frequencyKHz * 1000 > Number.MAX_SAFE_INTEGER || !mode) {
                    return null;
                }

                const lowCutKHz = asNumber(window.lo);
                const highCutKHz = asNumber(window.hi);
                const band = Number.isInteger(window.band) && window.band >= 0 && window.band <= 2147483647 ? window.band : null;
                const hasFilter = lowCutKHz !== null && highCutKHz !== null && highCutKHz >= lowCutKHz;
                if (typeof window.setfreq !== 'function' && !(hasFilter && band !== null)) return null;

                return {
                    frequencyHz: frequencyKHz * 1000,
                    mode,
                    bandwidthHz: hasFilter ? asNumber((highCutKHz - lowCutKHz) * 1000) : null,
                    lowCutHz: lowCutKHz === null ? null : asNumber(lowCutKHz * 1000),
                    highCutHz: highCutKHz === null ? null : asNumber(highCutKHz * 1000),
                    band
                };
            })()
            """;
    }
}

internal sealed class ClassicWebSdrAdapter : WebSdrAdapterBase
{
    public override string DisplayName => "WebSDR";

    protected override Uri? SiteOrigin => null;
}
