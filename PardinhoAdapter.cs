using System.Text.Json;

namespace WebSdrCatSync;

internal sealed class PardinhoAdapter : WebSdrAdapterBase
{
    public override string DisplayName => "Pardinho";

    protected override Uri SiteOrigin { get; } = new("https://appr.org.br/");

    // Enables control only on the supported receiver document.
    public bool SupportsControl(Uri address) => MatchesSite(address) && address.AbsolutePath == "/index.html";

    // Captures the receiver state and the identity of its JavaScript document.
    public string CreateFrequencyProbeScript() => """
        (() => {
            if (location.origin !== 'https://appr.org.br' || location.pathname !== '/index.html') return null;
            if (typeof window.nominalfreq !== 'function' || typeof window.setfreqb !== 'function') return null;
            const frequencyHz = Math.round(window.nominalfreq() * 1000);
            const mode = typeof window.mode === 'string' ? window.mode.trim() : '';
            return mode ? { frequencyHz, mode, timeOrigin: performance.timeOrigin } : null;
        })()
        """;

    // Uses only Pardinho native controls and changes fields that differ from the requested radio state.
    public string CreateSetStateScript(double timeOrigin, int frequencyHz, string mode)
    {
        var pageStamp = JsonSerializer.Serialize(timeOrigin);
        var frequencyKHz = JsonSerializer.Serialize(frequencyHz / 1000d);
        var requestedMode = JsonSerializer.Serialize(mode);
        return $$"""
            (() => {
                if (location.origin !== 'https://appr.org.br' || location.pathname !== '/index.html' ||
                    performance.timeOrigin !== {{pageStamp}}) return 'documento';

                const targetKHz = {{frequencyKHz}};
                const targetMode = {{requestedMode}};
                if (typeof window.setfreqb !== 'function' || typeof window.setfreqm !== 'function' ||
                    typeof window.set_mode !== 'function' || typeof window.ModeID !== 'function' ||
                    typeof window.showhides !== 'function' || typeof window.setwaterfall !== 'function' ||
                    typeof window.nominalfreq !== 'function' || !Array.isArray(window.bi) ||
                    !Number.isInteger(window.nvbands) || !Number.isInteger(window.band) || !window.bi[window.band]) return 'api';

                const count = Math.min(window.nvbands, window.bi.length);
                const targetBand = window.bi.slice(0, count).findIndex(band =>
                    Number.isFinite(band?.centerfreq) && Number.isFinite(band?.samplerate) &&
                    band.samplerate > 0 && Math.abs(targetKHz - band.centerfreq) < band.samplerate / 2);
                if (targetBand < 0) return 'cobertura';

                const frequencyMatches = Math.abs(window.nominalfreq() - targetKHz) <= 0.001;
                const modeMatches = typeof window.mode === 'string' && window.mode.toUpperCase() === targetMode.toUpperCase();
                if (frequencyMatches && modeMatches) return 'igual';

                if (targetBand !== window.band) {
                    window.setfreqm(targetBand, targetKHz, targetMode);
                } else {
                    if (!modeMatches) window.set_mode(targetMode);
                    if (!frequencyMatches) window.setfreqb(targetKHz);
                }
                window.ModeID(window.mode);
                window.showhides();
                window.setwaterfall(window.band, window.freq);
                return 'aplicado';
            })()
            """;
    }
}
