using System.Text.Json;

namespace WebSdrCatSync;

internal sealed class ClassicWebSdrTuner(BrowserEngine browser)
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public bool IsAvailable => browser.ActiveDocument is not null;

    // Applies the normalized state through the native classic WebSDR functions and verifies its readback.
    public async Task<string> TuneAsync(RadioSyncState state, CancellationToken cancellationToken)
    {
        var document = browser.ActiveDocument;
        if (document is null) return "Sync: pagina WebSDR indisponivel.";

        var before = await ReadAsync(document);
        cancellationToken.ThrowIfCancellationRequested();
        if (before is null) return "Sync: leitura WebSDR indisponivel.";

        if (Math.Abs(before.FrequencyHz - state.FrequencyHz) <= 1 && ModeMatches(before.Mode, state.Mode))
        {
            return $"Sync -> WebSDR: {before.FrequencyHz:N0} Hz · {state.Mode}";
        }

        var response = await browser.ExecuteDocumentScriptAsync(document, CreateSetStateScript(before.TimeOrigin, state));
        cancellationToken.ThrowIfCancellationRequested();
        var result = response is null ? null : JsonSerializer.Deserialize<string>(response);
        if (result is not ("aplicado" or "igual"))
        {
            return result switch
            {
                "api" => "Sync: esta pagina nao oferece controle WebSDR compativel.",
                _ => "Sync: pagina alterada ou sintonia indisponivel.",
            };
        }

        var after = await ReadAsync(document);
        cancellationToken.ThrowIfCancellationRequested();
        if (after is null || after.TimeOrigin != before.TimeOrigin) return "Sync: sintonia sem confirmacao.";
        if (Math.Abs(after.FrequencyHz - state.FrequencyHz) > 1 || !ModeMatches(after.Mode, state.Mode))
        {
            return $"Sync: WebSDR {after.FrequencyHz:N0} Hz · {after.Mode}; RX {state.FrequencyHz:N0} Hz · {state.Mode}";
        }

        return $"Sync -> WebSDR: {after.FrequencyHz:N0} Hz · {state.Mode}";
    }

    // Reads the effective receive frequency so classic WebSDR CW offsets are normalized before comparison.
    private async Task<ReceiverReading?> ReadAsync(BrowserDocument document)
    {
        var response = await browser.ExecuteDocumentScriptAsync(document, CreateReadScript());
        var reading = response is null ? null : JsonSerializer.Deserialize<ReceiverReading>(response, JsonOptions);
        return reading is not null && reading.FrequencyHz > 0 &&
            double.IsFinite(reading.TimeOrigin) && reading.TimeOrigin > 0 ? reading : null;
    }

    // Uses the public classic WebSDR API without deriving a command from pointer input.
    private static string CreateReadScript() => """
        (() => {
            if (typeof window.nominalfreq !== 'function' || typeof window.mode !== 'string') return null;
            const frequencyKHz = window.nominalfreq();
            const mode = window.mode.trim();
            return Number.isFinite(frequencyKHz) && frequencyKHz > 0 && mode
                ? { frequencyHz: Math.round(frequencyKHz * 1000), mode, timeOrigin: performance.timeOrigin }
                : null;
        })()
        """;

    // Uses set_mode and setfreqb so the receiver selects its own band and CW frequency correction.
    private static string CreateSetStateScript(double timeOrigin, RadioSyncState state)
    {
        var pageStamp = JsonSerializer.Serialize(timeOrigin);
        var frequencyKHz = JsonSerializer.Serialize(state.FrequencyHz / 1000d);
        var requestedMode = JsonSerializer.Serialize(state.Mode);
        return $$"""
            (() => {
                if (performance.timeOrigin !== {{pageStamp}} ||
                    typeof window.nominalfreq !== 'function' || typeof window.setfreqb !== 'function' ||
                    typeof window.set_mode !== 'function' || typeof window.mode !== 'string') return 'api';

                const targetKHz = {{frequencyKHz}};
                const targetMode = {{requestedMode}};
                const frequencyMatches = Math.abs(window.nominalfreq() - targetKHz) <= 0.001;
                const modeMatches = window.mode.trim().toUpperCase() === targetMode.toUpperCase();
                if (frequencyMatches && modeMatches) return 'igual';
                if (!modeMatches) window.set_mode(targetMode);
                if (!frequencyMatches) window.setfreqb(targetKHz);
                return 'aplicado';
            })()
            """;
    }

    // Compares the five initial synchronization modes without page-specific casing.
    private static bool ModeMatches(string? pageMode, string requestedMode) =>
        string.Equals(pageMode, requestedMode, StringComparison.OrdinalIgnoreCase);

    private sealed record ReceiverReading(int FrequencyHz, string? Mode, double TimeOrigin);
}
