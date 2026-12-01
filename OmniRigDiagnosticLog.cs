using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace WebSdrCatSync;

internal sealed class OmniRigDiagnosticLog
{
    private const int MaxLogBytes = 256 * 1024;
    private static readonly string FileName = $"omnirig-{DateTimeOffset.Now:yyyyMMdd-HHmmss-fff}-{Environment.ProcessId}.log";
    private readonly StringBuilder _entries = new();

    public OmniRigDiagnosticLog(OmniRigSlot slot)
    {
        var version = typeof(OmniRigDiagnosticLog).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        Record($"WebSdrCatSync={version} | Processo={(Environment.Is64BitProcess ? "x64" : "x86")} | Apartment={Thread.CurrentThread.GetApartmentState()} | ProgID={OmniRigInterface.OmniRigProgId} | Slot={slot.ComPropertyName}");
    }

    // Records a timestamped observation from the current diagnostic run.
    public void Record(string message) =>
        _entries.Append(DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss.fff zzz", CultureInfo.InvariantCulture))
            .Append(" | ").AppendLine(message);

    // Measures a required read and lets its caller handle any failure.
    public T Measure<T>(string operation, Func<T> read)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            return read();
        }
        finally
        {
            Record($"{operation}: {Stopwatch.GetElapsedTime(started).TotalMilliseconds:0.0} ms");
        }
    }

    // Records an additional COM value without letting an unsupported member invalidate the snapshot.
    public int? Probe(string memberName, Func<int> read, bool isMask = false)
    {
        try
        {
            var value = Measure(memberName, read);
            Record($"{memberName}={(isMask ? $"0x{value:X8}" : value.ToString(CultureInfo.InvariantCulture))}");
            return value;
        }
        catch (Exception exception)
        {
            RecordException(memberName, exception);
            return null;
        }
    }

    // Includes wrapped COM exceptions and their HRESULT values.
    public void RecordException(string operation, Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            Record($"{operation} | HRESULT=0x{current.HResult:X8} | {current.GetType().Name}: {current.Message}");
        }

        Record(exception.ToString());
    }

    // Appends a bounded diagnostic report under the current Windows user's profile.
    public bool TrySave()
    {
        try
        {
            var folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WebSdrCatSync", "diagnostics");
            Directory.CreateDirectory(folder);
            var data = Encoding.UTF8.GetBytes(_entries.AppendLine().ToString());
            using var file = new FileStream(Path.Combine(folder, FileName), FileMode.Append, FileAccess.Write, FileShare.Read);
            if (file.Length + data.Length > MaxLogBytes)
            {
                return false;
            }

            file.Write(data);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
