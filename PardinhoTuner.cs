using System.Text.Json;

namespace WebSdrCatSync;

internal sealed class PardinhoTuner(BrowserEngine browser)
{
    private const int MaximumFrequencyHz = 1_000_000_000;
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private readonly PardinhoAdapter _adapter = new();

    public bool IsAvailable => browser.ActiveDocument is { } document && _adapter.SupportsControl(document.Address);

    // Matches the effective radio state to the active Pardinho page and reads the result back.
    public async Task<string> TuneAsync(RadioSyncState state, CancellationToken cancellationToken)
    {
        var document = browser.ActiveDocument;
        if (document is null || !_adapter.SupportsControl(document.Address)) return "Sync: abra o receptor do Pardinho.";
        if (state.FrequencyHz is < 1 or > MaximumFrequencyHz) return "Sync: frequencia RX invalida.";
        if (!IsSupportedMode(state.Mode)) return "Sync: modo CAT ainda nao e suportado pelo Pardinho.";

        var before = await ReadAsync(document);
        cancellationToken.ThrowIfCancellationRequested();
        if (before is null) return "Sync: leitura do Pardinho indisponivel.";

        if (Math.Abs(before.FrequencyHz - state.FrequencyHz) <= 1 && ModeMatches(before.Mode, state.Mode))
        {
            return $"Sync -> Pardinho: {before.FrequencyHz:N0} Hz · {state.Mode}";
        }

        var script = _adapter.CreateSetStateScript(before.TimeOrigin, state.FrequencyHz, state.Mode);
        var response = await browser.ExecuteDocumentScriptAsync(document, script);
        cancellationToken.ThrowIfCancellationRequested();
        var result = response is null ? null : JsonSerializer.Deserialize<string>(response);
        if (result is not ("aplicado" or "igual"))
        {
            return result switch
            {
                "cobertura" => "Sync: frequencia fora da cobertura do Pardinho.",
                "api" => "Sync: controle do Pardinho indisponivel.",
                _ => "Sync: pagina alterada ou sintonia indisponivel.",
            };
        }

        var after = await ReadAsync(document);
        cancellationToken.ThrowIfCancellationRequested();
        if (after is null || after.TimeOrigin != before.TimeOrigin) return "Sync: sintonia sem confirmacao.";
        if (Math.Abs(after.FrequencyHz - state.FrequencyHz) > 1 || !ModeMatches(after.Mode, state.Mode))
        {
            return $"Sync: Pardinho {after.FrequencyHz:N0} Hz · {after.Mode}; RX {state.FrequencyHz:N0} Hz · {state.Mode}";
        }

        return $"Sync -> Pardinho: {after.FrequencyHz:N0} Hz · {state.Mode}";
    }

    // Accepts only a positive, bounded receiver state and a valid document stamp.
    private async Task<ReceiverReading?> ReadAsync(BrowserDocument document)
    {
        var response = await browser.ExecuteDocumentScriptAsync(document, _adapter.CreateFrequencyProbeScript());
        var reading = response is null ? null : JsonSerializer.Deserialize<ReceiverReading>(response, JsonOptions);
        return reading is not null && reading.FrequencyHz is >= 1 and <= MaximumFrequencyHz &&
            double.IsFinite(reading.TimeOrigin) && reading.TimeOrigin > 0 ? reading : null;
    }

    // Normalizes the five modes intentionally supported by the first mode-sync milestone.
    private static bool IsSupportedMode(string mode) => mode is "LSB" or "USB" or "AM" or "CW" or "FM";

    private static bool ModeMatches(string? pageMode, string requestedMode) =>
        string.Equals(pageMode, requestedMode, StringComparison.OrdinalIgnoreCase);

    private sealed record ReceiverReading(int FrequencyHz, string? Mode, double TimeOrigin);
}
