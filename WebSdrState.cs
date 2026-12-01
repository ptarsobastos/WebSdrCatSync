namespace WebSdrCatSync;

internal enum WebSdrMonitorStatus
{
    Inactive,
    Monitoring,
    WaitingForPage,
    Unsupported,
    Error,
}

internal sealed record WebSdrState(
    WebSdrMonitorStatus Status,
    string AdapterName,
    double? FrequencyHz,
    string? Mode,
    double? BandwidthHz,
    double? LowCutHz,
    double? HighCutHz,
    int? Band,
    DateTimeOffset CapturedAt,
    string Detail)
{
    // Formats the diagnostic state for the compact monitor line in the main window.
    public string ToDisplayText()
    {
        if (Status is WebSdrMonitorStatus.Unsupported or WebSdrMonitorStatus.Inactive)
        {
            return Detail;
        }

        if (Status is WebSdrMonitorStatus.WaitingForPage or WebSdrMonitorStatus.Error)
        {
            return $"{AdapterName}: {Detail}";
        }

        var frequency = FrequencyHz is double frequencyHz ? $"{frequencyHz / 1_000_000d:0.000000} MHz" : "frequência indisponível";
        var mode = string.IsNullOrWhiteSpace(Mode) ? "modo indisponível" : Mode;
        var bandwidth = BandwidthHz is double bandwidthHz ? $"BW {bandwidthHz:0} Hz" : "BW indisponível";
        return $"{AdapterName}: {frequency} | {mode} | {bandwidth}";
    }
}
