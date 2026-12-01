using System.Text.Json;

namespace WebSdrCatSync;

internal sealed class AppSettings
{
    public List<string> Favorites { get; set; } = [];
    public string? LastAddress { get; set; }
    public double? ZoomFactor { get; set; }
    public bool UseRig2 { get; set; }
    public bool MuteOnTx { get; set; }
    public bool SyncEnabled { get; set; }
    public Rectangle? WindowBounds { get; set; }
    public bool IsMaximized { get; set; }
}

internal sealed class AppSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _path = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WebSdrCatSync", "settings.json");

    // Loads optional preferences without preventing the application from starting after a file error.
    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(_path)) return new AppSettings();
            return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_path), JsonOptions) ?? new AppSettings();
        }
        catch (Exception)
        {
            return new AppSettings();
        }
    }

    // Saves only user-facing application preferences, never OmniRig configuration or browser credentials.
    public void Save(AppSettings settings)
    {
        try
        {
            var directory = Path.GetDirectoryName(_path)!;
            Directory.CreateDirectory(directory);
            File.WriteAllText(_path, JsonSerializer.Serialize(settings, JsonOptions));
        }
        catch (Exception)
        {
            // A local preference failure must not block application shutdown.
        }
    }
}
