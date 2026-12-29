namespace CoreTune.Core;

public enum Gpu { Nvidia, Amd, Intel }

/// <summary>Finds the registry keys of installed drivers and network connections.</summary>
public static class Devices
{
    const string Class = @"HKLM\SYSTEM\CurrentControlSet\Control\Class";
    public const string Displays = Class + @"\{4d36e968-e325-11ce-bfc1-08002be10318}";
    public const string Adapters = Class + @"\{4d36e972-e325-11ce-bfc1-08002be10318}";
    public const string TcpInterfaces = @"HKLM\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces";

    static IEnumerable<string> Drivers(IHost host, string group) =>
        host.Registry.SubKeys(group).Where(k => k.Length == 4 && k.All(char.IsAsciiDigit)).Select(k => $@"{group}\{k}");

    public static IEnumerable<string> GpuKeys(IHost host, Gpu gpu)
    {
        var vendor = gpu switch { Gpu.Nvidia => "ven_10de", Gpu.Amd => "ven_1002", _ => "ven_8086" };
        return Drivers(host, Displays).Where(k =>
            host.Registry.Get(k, "MatchingDeviceId")?.Data.Contains(vendor, StringComparison.OrdinalIgnoreCase) == true);
    }

    /// <summary>Radeon user settings live one level deeper.</summary>
    public static IEnumerable<string> RadeonSettingKeys(IHost host) =>
        GpuKeys(host, Gpu.Amd).Select(k => k + @"\UMD").Where(host.Registry.KeyExists);

    public static IEnumerable<(Gpu Gpu, string Name)> InstalledGpus(IHost host) =>
        Enum.GetValues<Gpu>().SelectMany(g => GpuKeys(host, g).Select(k => (g, host.Registry.Get(k, "DriverDesc")?.Data ?? g.ToString()))).Distinct();

    /// <summary>Real network adapters, without VPNs and virtual switches.</summary>
    public static IEnumerable<string> NetworkAdapters(IHost host) => Drivers(host, Adapters).Where(k =>
        int.TryParse(host.Registry.Get(k, "Characteristics")?.Data, out var flags) && (flags & 0x4) != 0);

    /// <summary>Network connections that have an address.</summary>
    public static IEnumerable<string> Connections(IHost host) => host.Registry.SubKeys(TcpInterfaces).Select(k => $@"{TcpInterfaces}\{k}")
        .Where(k => new[] { "DhcpIPAddress", "IPAddress" }.Any(n => host.Registry.Get(k, n)?.Data is { } a && a.Trim('\0') is not ("" or "0.0.0.0")));
}
