using Microsoft.Win32;
using CoreTune.Core;

namespace CoreTune.Tests;

public sealed class MemoryRegistry : IRegistry
{
    public readonly Dictionary<string, Dictionary<string, RegValue>> Keys = new(StringComparer.OrdinalIgnoreCase);
    public RegValue? Get(string path, string name) => Keys.GetValueOrDefault(path)?.GetValueOrDefault(name);
    public bool KeyExists(string path) => Keys.ContainsKey(path);
    public IReadOnlyList<string> ValueNames(string path) => Keys.TryGetValue(path, out var k) ? [.. k.Keys] : [];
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

/// <summary>
/// Uses the real registry on Windows (under a throwaway HKCU key) and an in-memory one elsewhere.
/// The command line tools are always simulated, so tests never change the machine.
/// </summary>
public sealed class FakeHost : IHost, IDisposable
{
    readonly string _root = $@"Software\CoreTuneTests\{Guid.NewGuid():N}";
    public IRegistry Registry { get; }
    public int Build { get; set; } = 26100;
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
        foreach (var (s, start, delayed) in new[] { ("DiagTrack", 2, 0), ("WSearch", 2, 1), ("SysMain", 2, 0), ("Spooler", 2, 0), ("MapsBroker", 2, 1) })
        {
            Registry.Set(ServiceKey(s), "Start", RegValue.Dword(start));
            if (delayed == 1) Registry.Set(ServiceKey(s), "DelayedAutostart", RegValue.Dword(1));
        }
        Registry.Set(Schemes, "ActivePowerScheme", RegValue.Text("381b4222-f694-41f0-9685-ff5bb260df2e"));
        Registry.Set(PowerKey, "HibernateEnabled", RegValue.Dword(1));
        foreach (var t in Catalog.All.SelectMany(t => t.Ops).OfType<ScheduledTaskOp>()) Tasks[t.Target["task:".Length..]] = true;
    }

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
