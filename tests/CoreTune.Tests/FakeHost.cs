using Microsoft.Win32;
using CoreTune.Core;

namespace CoreTune.Tests;

public sealed class MemoryRegistry : IRegistry
{
    public readonly Dictionary<string, Dictionary<string, RegValue>> Keys = new(StringComparer.OrdinalIgnoreCase);
    public RegValue? Get(string path, string name) => Keys.GetValueOrDefault(path)?.GetValueOrDefault(name);
    public bool KeyExists(string path) => Keys.ContainsKey(path);
    public IReadOnlyList<string> ValueNames(string path) => Keys.TryGetValue(path, out var k) ? [.. k.Keys] : [];
    public IReadOnlyList<string> SubKeys(string path) => Keys.Keys
        .Where(k => k.StartsWith(path + '\\', StringComparison.OrdinalIgnoreCase))
        .Select(k => k[(path.Length + 1)..].Split('\\')[0]).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    public void Set(string path, string name, RegValue value)
    {
        if (!Keys.TryGetValue(path, out var k)) Keys[path] = k = new(StringComparer.OrdinalIgnoreCase);
        k[name] = value;
    }
    public void Delete(string path, string name)
    {
        if (Keys.TryGetValue(path, out var k) && k.Remove(name) && k.Count == 0) Keys.Remove(path);
    }
}

public sealed class FakeNvidia : INvidiaSettings
{
    public Dictionary<uint, uint> Chosen { get; } = [];
    public bool Available { get; set; } = true;
    public uint? Get(uint setting) => Chosen.TryGetValue(setting, out var v) ? v : null;
    public void Set(uint setting, uint? value) { if (value is { } v) Chosen[setting] = v; else Chosen.Remove(setting); }
}

/// <summary>
/// Uses the real registry on Windows (under a throwaway HKCU key) and an in-memory one elsewhere.
/// The command line tools are always simulated, so tests never change the machine.
/// </summary>
public sealed class FakeHost : IHost, IDisposable
{
    readonly string _root = $@"Software\CoreTuneTests\{Guid.NewGuid():N}";
    public IRegistry Registry { get; }
    public int Build { get; set; } = 26100;
    public bool HasBattery { get; set; }
    public FakeNvidia Nvidia { get; } = new();
    INvidiaSettings IHost.Nvidia => Nvidia;
    /// <summary>Plan, then setting, then the mains and battery values.</summary>
    public Dictionary<(string Plan, string Setting), int[]> Power { get; } = [];
    public List<string> Commands { get; } = [];
    public HashSet<string> FailTools { get; } = [];
    public bool BlankTaskOutput { get; set; }
    public Dictionary<string, bool> Tasks { get; } = [];

    public const string Schemes = @"HKLM\SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes";
    const string PowerKey = @"HKLM\SYSTEM\CurrentControlSet\Control\Power";
    public static string ServiceKey(string s) => $@"HKLM\SYSTEM\CurrentControlSet\Services\{s}";

    public FakeHost()
    {
        Registry = OperatingSystem.IsWindows() ? new WindowsRegistry(_root) : new MemoryRegistry();
        foreach (var (s, start, delayed) in new[] { ("DiagTrack", 2, 0), ("WSearch", 2, 1), ("SysMain", 2, 0), ("Spooler", 2, 0), ("MapsBroker", 2, 1), ("dmwappushservice", 3, 0),
            ("NvTelemetryContainer", 2, 0), ("AUEPLauncher", 2, 0), ("ESRV_SVC_QUEENCREEK", 2, 0), ("USER_ESRV_SVC_QUEENCREEK", 3, 0),
            ("SystemUsageReportSvc_QUEENCREEK", 2, 0), ("Fax", 3, 0), ("RetailDemo", 3, 0), ("wisvc", 3, 0), ("WalletService", 3, 0), ("TrkWks", 2, 0),
            ("XblAuthManager", 3, 0), ("XblGameSave", 3, 0), ("XboxNetApiSvc", 3, 0), ("XboxGipSvc", 3, 0), ("bthserv", 3, 0), ("BTAGService", 3, 0),
            ("BthAvctpSvc", 3, 0), ("SCardSvr", 3, 0), ("ScDeviceEnum", 3, 0), ("SCPolicySvc", 3, 0), ("SensrSvc", 3, 0), ("SensorService", 3, 0), ("SensorDataService", 3, 0) })
        {
            Registry.Set(ServiceKey(s), "Start", RegValue.Dword(start));
            if (delayed == 1) Registry.Set(ServiceKey(s), "DelayedAutostart", RegValue.Dword(1));
        }
        Registry.Set(Schemes, "ActivePowerScheme", RegValue.Text(Balanced));
        Registry.Set($@"{Schemes}\{Balanced}", "FriendlyName", RegValue.Text("Balanced"));
        AddGpu("0000", "ven_10de", "NVIDIA GeForce RTX 4070");
        AddGpu("0001", "ven_1002", "AMD Radeon RX 7800 XT");
        AddGpu("0002", "ven_8086", "Intel(R) Iris(R) Xe Graphics");
        Registry.Set(Devices.Displays + @"\0001", "EnableUlps", RegValue.Dword(1));
        Registry.Set(Devices.Displays + @"\0001\UMD", "TFQ", RegValue.Binary([0x31, 0]));
        Registry.Set(Devices.Displays + @"\0002", "FeatureTestControl", RegValue.Dword(0x200));
        foreach (var (key, names) in new[] {
            (WiFi, new[] { "MIMOPowerSaveMode", "uAPSDSupport", "*PacketCoalescing", "RoamAggressiveness", "*SelectiveSuspend", "*DeviceSleepOnDisconnect" }),
            (Ethernet, ["*EEE", "EnableGreenEthernet", "EEELinkAdvertisement", "*InterruptModeration", "*LsoV2IPv4", "*LsoV2IPv6", "*RscIPv4", "*RscIPv6"]) })
        {
            Registry.Set(key, "Characteristics", RegValue.Dword(0x84));
            foreach (var n in names)
            {
                Registry.Set(key, n, RegValue.Text("2"));
                Registry.Set($@"{key}\Ndi\Params\{n}", "default", RegValue.Text("1"));
                foreach (var choice in new[] { "0", "1", "2", "3" }) Registry.Set($@"{key}\Ndi\Params\{n}\enum", choice, RegValue.Text("x"));
            }
        }
        Registry.Set(Devices.TcpInterfaces + @"\{one}", "DhcpIPAddress", RegValue.Text("192.168.1.20"));
        Registry.Set(Devices.TcpInterfaces + @"\{two}", "DhcpIPAddress", RegValue.Text("0.0.0.0"));
        Registry.Set(PowerKey, "HibernateEnabled", RegValue.Dword(1));
        foreach (var t in Catalog.All.SelectMany(t => t.Ops).OfType<ScheduledTaskOp>()) Tasks[t.Target["task:".Length..]] = true;
    }

    public const string WiFi = Devices.Adapters + @"\0001", Ethernet = Devices.Adapters + @"\0002";
    public const string Balanced = "381b4222-f694-41f0-9685-ff5bb260df2e";

    void AddGpu(string key, string vendor, string name)
    {
        Registry.Set($@"{Devices.Displays}\{key}", "MatchingDeviceId", RegValue.Text($@"PCI\{vendor.ToUpperInvariant()}&DEV_1234"));
        Registry.Set($@"{Devices.Displays}\{key}", "DriverDesc", RegValue.Text(name));
    }

    int[] PowerValues(string plan, string setting) =>
        Power.TryGetValue((plan, setting), out var v) ? v : Power[(plan, setting)] = [1, 2];

    public CommandResult Run(string tool, params string[] a)
    {
        Commands.Add($"{tool} {string.Join(' ', a)}");
        if (FailTools.Contains(tool)) return new(1, "simulated failure");
        switch (tool)
        {
            case "sc" when a[0] == "config":
                var (start, delayed) = a[3] switch { "auto" => (2, 0), "delayed-auto" => (2, 1), "demand" => (3, 0), "disabled" => (4, 0), _ => throw new ArgumentException(a[3]) };
                Registry.Set(ServiceKey(a[1]), "Start", RegValue.Dword(start));
                Registry.Set(ServiceKey(a[1]), "DelayedAutostart", RegValue.Dword(delayed));
                break;
            case "schtasks" when BlankTaskOutput: return new(0, "");
            case "schtasks" when !Tasks.ContainsKey(a[2]): return new(1, "not found");
            case "schtasks" when a[0] == "/Query":
                return new(0, $"""
                    <?xml version="1.0" encoding="UTF-16"?>
                    <Task xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
                      <Triggers><TimeTrigger><Enabled>false</Enabled></TimeTrigger></Triggers>
                      <Settings>{(Tasks[a[2]] ? "" : "<Enabled>false</Enabled>")}</Settings>
                    </Task>
                    """);
            case "schtasks": Tasks[a[2]] = a[3] == "/Enable"; break;
            case "powercfg" when a[0] == "/qh":
                var now = PowerValues(a[1], a[3]);
                return new(0, $"Mögliche Einstellung: 0x00000000\n  Netz: 0x{now[0]:x8}\n  Akku: 0x{now[1]:x8}\n");
            case "powercfg" when a[0] is "/setacvalueindex" or "/setdcvalueindex":
                PowerValues(a[1], a[3])[a[0] == "/setacvalueindex" ? 0 : 1] = int.Parse(a[4]);
                break;
            case "powercfg" when a[0] == "/duplicatescheme": Registry.Set($@"{Schemes}\{a[2]}", "FriendlyName", RegValue.Text("x")); break;
            case "powercfg" when a[0] == "/setactive": Registry.Set(Schemes, "ActivePowerScheme", RegValue.Text(a[1])); break;
            case "powercfg" when a[0] == "/hibernate": Registry.Set(PowerKey, "HibernateEnabled", RegValue.Dword(a[1] == "on" ? 1 : 0)); break;
            case "powercfg" when a[0] == "/delete": Registry.Delete($@"{Schemes}\{a[1]}", "FriendlyName"); break;
        }
        return new(0, "");
    }

    public void Dispose()
    {
        if (OperatingSystem.IsWindows()) Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(_root, throwOnMissingSubKey: false);
    }
}
