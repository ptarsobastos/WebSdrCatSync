using System.Reflection;
using System.Runtime.InteropServices;

namespace WebSdrCatSync;

internal sealed class OmniRigInterface : IDisposable
{
    internal const string OmniRigProgId = "OmniRig.OmniRigX";
    private const int StatusOnline = 4;
    // OmniRig's PM_FREQ, PM_FREQA, and PM_FREQB capabilities.
    private const int FrequencyReadableMask = 0x02 | 0x04 | 0x08;
    private const int TransmitReadableMask = 0x00200000 | 0x00400000;
    private const int TransmitMask = 0x00400000;
    private const int FrequencyWriteMask = 0x02;
    private object? _omniRig;
    private object? _rig;
    private OmniRigSlot? _selectedSlot;

    // Connects to OmniRig through its registered COM class without sending any CAT command.
    private void Connect()
    {
        if (_omniRig is not null)
        {
            return;
        }

        var omniRigType = Type.GetTypeFromProgID(OmniRigProgId, throwOnError: false);
        if (omniRigType is null)
        {
            throw new OmniRigNotInstalledException();
        }

        _omniRig = Activator.CreateInstance(omniRigType!)
            ?? throw new InvalidOperationException("Não foi possível criar o componente COM OmniRig.");
    }

    // Reads only the diagnostic properties exposed by the selected OmniRig slot.
    public OmniRigSnapshot ReadRig(OmniRigSlot slot, OmniRigDiagnosticLog log)
    {
        Connect();
        var rig = SelectRig(slot);
        var statusCode = ReadInteger(rig, "Status");
        var status = ReadString(rig, "StatusStr");

        if (statusCode != StatusOnline)
        {
            return new OmniRigSnapshot(
                slot.DisplayName,
                ReadString(rig, "RigType"),
                status,
                statusCode,
                RxFrequencyHz: null,
                TxFrequencyHz: null,
                ModeMask: null,
                IsTransmitting: null,
                Environment.Is64BitProcess ? "x64" : "x86");
        }

        var (rxFrequencyHz, txFrequencyHz) = ReadFrequencies(rig, log);
        return new OmniRigSnapshot(
            slot.DisplayName,
            ReadString(rig, "RigType"),
            status,
            statusCode,
            rxFrequencyHz,
            txFrequencyHz,
            ReadInteger(rig, "Mode"),
            ReadTransmitState(rig),
            Environment.Is64BitProcess ? "x64" : "x86");
    }

    // Queues only the supported simplex frequency and mode changes through OmniRig.
    public OmniRigWriteResult WriteState(OmniRigSlot slot, RadioSyncState target)
    {
        Connect();
        var rig = SelectRig(slot);
        if (ReadInteger(rig, "Status") != StatusOnline) return new(false, "Sync: radio offline.");
        if (ReadTransmitState(rig) == true) return new(false, "Sync: escrita bloqueada durante TX.");

        var writeable = ReadInteger(rig, "WriteableParams");
        if ((writeable & FrequencyWriteMask) == 0) return new(false, "Sync: OmniRig nao permite gravar frequencia neste Rig.");

        var currentMode = ReadInteger(rig, "Mode");
        var targetMode = ToModeMask(target.Mode, currentMode, writeable);
        if (targetMode is null || (writeable & targetMode.Value) == 0) return new(false, "Sync: OmniRig nao permite gravar este modo neste Rig.");

        var currentFrequency = InvokeIntegerMethod(rig, "GetRxFrequency");
        var frequencyChanged = currentFrequency != target.FrequencyHz;
        var modeChanged = currentMode != targetMode.Value;
        if (!frequencyChanged && !modeChanged) return new(true, "Sync: radio ja esta atualizado.");

        if (frequencyChanged) SetIntegerProperty(rig, "Freq", target.FrequencyHz);
        if (modeChanged) SetIntegerProperty(rig, "Mode", targetMode.Value);
        return new(true, "Sync -> radio: aguardando confirmacao CAT.");
    }

    // Retains the selected rig proxy until the slot changes or the connection is reset.
    private object SelectRig(OmniRigSlot slot)
    {
        if (_selectedSlot == slot && _rig is not null)
        {
            return _rig;
        }

        var rig = ReadProperty(_omniRig!, slot.ComPropertyName)
            ?? throw new InvalidOperationException($"O OmniRig não disponibilizou o {slot.DisplayName}.");
        ReleaseComObject(ref _rig);
        _rig = rig;
        _selectedSlot = slot;
        return rig;
    }

    // Collects the raw COM properties needed to compare the selected VFO with the effective readings.
    public void RecordReferenceDetails(OmniRigDiagnosticLog log, bool isOnline)
    {
        if (_omniRig is { } server)
        {
            log.Probe("SoftwareVersion", () => ReadInteger(server, "SoftwareVersion"));
            log.Probe("InterfaceVersion", () => ReadInteger(server, "InterfaceVersion"));
        }

        if (!isOnline || _rig is not { } rig)
        {
            return;
        }

        log.Probe("WriteableParams", () => ReadInteger(rig, "WriteableParams"), isMask: true);
        log.Probe("Vfo", () => ReadInteger(rig, "Vfo"), isMask: true);
        log.Probe("Freq", () => ReadInteger(rig, "Freq"));
        log.Probe("FreqA", () => ReadInteger(rig, "FreqA"));
        log.Probe("FreqB", () => ReadInteger(rig, "FreqB"));
    }

    // Uses OmniRig's effective frequencies so split and active VFO selection are handled by the server.
    private static (int? RxHz, int? TxHz) ReadFrequencies(object rig, OmniRigDiagnosticLog log)
    {
        var readable = log.Probe("ReadableParams", () => ReadInteger(rig, "ReadableParams"), isMask: true);
        if (readable is not int capabilities || (capabilities & FrequencyReadableMask) == 0)
        {
            log.Record("Frequências RX/TX indisponíveis pelas capacidades informadas.");
            return (null, null);
        }

        var rx = log.Probe("GetRxFrequency", () => InvokeIntegerMethod(rig, "GetRxFrequency"));
        var tx = log.Probe("GetTxFrequency", () => InvokeIntegerMethod(rig, "GetTxFrequency"));
        return (rx is > 0 ? rx : null, tx is > 0 ? tx : null);
    }

    // Reads the OmniRig RX/TX state only when the driver advertises both state values.
    private static bool? ReadTransmitState(object rig)
    {
        var readable = ReadInteger(rig, "ReadableParams");
        if ((readable & TransmitReadableMask) != TransmitReadableMask)
        {
            return null;
        }

        return (ReadInteger(rig, "Tx") & TransmitMask) != 0;
    }

    // Opens the settings of the same OmniRig server used for polling.
    public void OpenSettings()
    {
        Connect();
        _omniRig!.GetType().InvokeMember(
            "DialogVisible", BindingFlags.SetProperty, binder: null, target: _omniRig, args: [true]);
    }

    // Releases the owned proxies so the next request can activate the server again.
    public void Disconnect()
    {
        _selectedSlot = null;
        ReleaseComObject(ref _rig);
        ReleaseComObject(ref _omniRig);
    }

    // Releases COM proxies on their owning apartment.
    public void Dispose() => Disconnect();

    private static object? ReadProperty(object instance, string propertyName)
    {
        return instance.GetType().InvokeMember(
            propertyName,
            BindingFlags.GetProperty,
            binder: null,
            target: instance,
            args: null);
    }

    private static string ReadString(object instance, string propertyName)
    {
        return Convert.ToString(ReadProperty(instance, propertyName)) ?? "Indisponível";
    }

    private static int ReadInteger(object instance, string propertyName)
    {
        return Convert.ToInt32(ReadProperty(instance, propertyName));
    }

    // Calls a parameterless COM method whose result is an integer.
    private static int InvokeIntegerMethod(object instance, string methodName)
    {
        var result = instance.GetType().InvokeMember(
            methodName, BindingFlags.InvokeMethod, binder: null, target: instance, args: null);
        return result is null
            ? throw new InvalidOperationException($"O OmniRig não retornou valor em {methodName}.")
            : Convert.ToInt32(result);
    }

    // Sets an integer COM property without exposing the COM object outside its STA owner.
    private static void SetIntegerProperty(object instance, string propertyName, int value)
    {
        instance.GetType().InvokeMember(propertyName, BindingFlags.SetProperty, null, instance, [value]);
    }

    // Maps the supported WebSDR modes to OmniRig's public parameter masks.
    private static int? ToModeMask(string mode, int currentMode, int writeable) => mode switch
    {
        "LSB" => 0x04000000,
        "USB" => 0x02000000,
        "AM" => 0x20000000,
        "FM" => 0x40000000,
        "CW" when currentMode is 0x00800000 or 0x01000000 => currentMode,
        "CW" when (writeable & 0x00800000) != 0 => 0x00800000,
        "CW" when (writeable & 0x01000000) != 0 => 0x01000000,
        _ => null,
    };

    // Releases this owner's reference without forcing all other references to zero.
    private static void ReleaseComObject(ref object? instance)
    {
        var previous = instance;
        instance = null;
        if (previous is not null && Marshal.IsComObject(previous))
        {
            Marshal.ReleaseComObject(previous);
        }
    }
}

internal sealed record OmniRigSnapshot(
    string RigName,
    string RigType,
    string Status,
    int StatusCode,
    int? RxFrequencyHz,
    int? TxFrequencyHz,
    int? ModeMask,
    bool? IsTransmitting,
    string ProcessArchitecture)
{
    public bool IsOnline => StatusCode == 4;

    public string ModeText => ModeMask is null ? "—" : DescribeMode(ModeMask);

    // Maps OmniRig values to the five modes supported by the Pardinho milestone.
    public string? PardinhoMode => ModeMask switch
    {
        0x00800000 or 0x01000000 => "CW",
        0x02000000 => "USB",
        0x04000000 => "LSB",
        0x20000000 => "AM",
        0x40000000 => "FM",
        _ => null,
    };

    // Formats a concise diagnostic line from values read by OmniRig.
    public string ToDiagnosticText()
    {
        if (!IsOnline)
        {
            return $"CAT {RigName}: {RigType}; {Status} ({StatusCode}); processo {ProcessArchitecture}";
        }

        var rx = RxFrequencyHz is int rxFrequency ? $"{rxFrequency:N0} Hz" : "indisponível";
        var tx = TxFrequencyHz is int txFrequency ? $"{txFrequency:N0} Hz" : "indisponível";
        return $"CAT {RigName}: {RigType}; {Status} ({StatusCode}); RX {rx}; TX {tx}; modo {ModeText}; processo {ProcessArchitecture}";
    }

    // Returns a user-facing explanation without asserting an unsupported root cause.
    public string GetOfflineMessage()
    {
        return StatusCode switch
        {
            0 => $"Rádio offline: o {RigName} não está configurado no OmniRig.",
            1 => $"Rádio offline: o {RigName} está desabilitado no OmniRig.",
            2 => "Rádio offline: a porta serial está ocupada por outro programa.",
            3 => "Rádio offline ou comunicação serial com erro. Verifique se o rádio está ligado, a porta COM e os parâmetros CAT.",
            _ => $"Rádio offline: {Status}.",
        };
    }

    private static string DescribeMode(int? modeMask)
    {
        return modeMask switch
        {
            0x00800000 => "CW-U",
            0x01000000 => "CW-L",
            0x02000000 => "USB",
            0x04000000 => "LSB",
            0x08000000 => "DIG-U",
            0x10000000 => "DIG-L",
            0x20000000 => "AM",
            0x40000000 => "FM",
            _ => $"máscara 0x{modeMask.GetValueOrDefault():X8}",
        };
    }
}

internal sealed class OmniRigNotInstalledException : InvalidOperationException
{
    public OmniRigNotInstalledException()
        : base("O OmniRig não está instalado ou não foi registrado para aplicativos de 32 bits.")
    {
    }
}

internal sealed record OmniRigSlot(string DisplayName, string ComPropertyName)
{
    public static readonly OmniRigSlot Rig1 = new("Rig 1", "Rig1");
    public static readonly OmniRigSlot Rig2 = new("Rig 2", "Rig2");
}
