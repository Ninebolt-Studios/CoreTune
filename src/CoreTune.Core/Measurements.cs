using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace CoreTune.Core;

/// <param name="MinutesSinceStart">How long Windows had been running. Shortly after a start it is still busy.</param>
public sealed record Measurement(DateTime TakenUtc, int Processes, int ServiceGroups, long MemoryMb, double CpuPercent, int MinutesSinceStart)
{
    /// <summary>Looks at the PC for the given time. Takes that long.</summary>
    public static Measurement Take(TimeSpan duration)
    {
        GetSystemTimes(out var idle1, out var kernel1, out var user1);
        Thread.Sleep(duration);
        GetSystemTimes(out var idle2, out var kernel2, out var user2);
        double total = kernel2 - kernel1 + (user2 - user1); // Kernel time includes idle time.
        var cpu = total <= 0 ? 0 : Math.Clamp(100 * (1 - (idle2 - idle1) / total), 0, 100);

        var memory = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        GlobalMemoryStatusEx(ref memory);

        var all = Process.GetProcesses();
        var groups = all.Count(p => p.ProcessName.Equals("svchost", StringComparison.OrdinalIgnoreCase));
        foreach (var p in all) p.Dispose();
        return new(DateTime.UtcNow, all.Length, groups, (long)((memory.Total - memory.Available) >> 20), Math.Round(cpu, 1),
            (int)(Environment.TickCount64 / 60000));
    }

    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

    [StructLayout(LayoutKind.Sequential)]
    struct MemoryStatus
    {
        public uint Length, Load;
        public ulong Total, Available, TotalPageFile, AvailablePageFile, TotalVirtual, AvailableVirtual, AvailableExtended;
    }
}

public sealed record ComparisonLine(string Name, string Description, string Change);

/// <summary>Keeps one measurement from before tweaking and the latest one after it.</summary>
public sealed class Measurements(string file)
{
    sealed record Saved(Measurement? Before, Measurement? After);
    Saved _saved = JsonFile.Load<Saved>(file) ?? new(null, null);

    public Measurement? Before => _saved.Before;
    public Measurement? After => _saved.After;

    /// <summary>The first one is the "before". Every later one replaces the "after".</summary>
    public void Add(Measurement m) => Save(Before is null ? new(m, null) : _saved with { After = m });
    public void Clear() => Save(new(null, null));
    void Save(Saved s) { JsonFile.Save(file, s); _saved = s; }

    public IReadOnlyList<ComparisonLine> Compare()
    {
        if (Before is not { } b) return [];
        var a = After;
        return
        [
            Line("Processes", b.Processes, a?.Processes, v => $"{v:0}", "fewer", "more"),
            Line("Windows service groups", b.ServiceGroups, a?.ServiceGroups, v => $"{v:0}", "fewer", "more"),
            Line("Memory in use", b.MemoryMb, a?.MemoryMb, v => string.Create(CultureInfo.InvariantCulture, $"{v / 1024:0.0} GB"), "less", "more"),
            Line("CPU used in the background", b.CpuPercent, a?.CpuPercent, v => string.Create(CultureInfo.InvariantCulture, $"{v:0.0}%"), "less", "more"),
        ];
    }

    static ComparisonLine Line(string name, double before, double? after, Func<double, string> show, string less, string more)
    {
        if (after is not { } now) return new(name, $"Before: {show(before)}", "");
        var (was, isNow) = (show(before), show(now));
        // Compare what is shown, so that it never says "0.0 GB less".
        var change = was == isNow ? "Same" : $"{show(Math.Abs(now - before))} {(now < before ? less : more)}";
        return new(name, $"Before: {was}. Now: {isNow}", change);
    }

    /// <summary>Why the two can't be compared well, or null when they can.</summary>
    public string? Caution => new[] { Before, After }.Any(m => m is { MinutesSinceStart: < 2 or > 30 })
        ? "For a fair result, restart, wait two minutes and close your apps before each measurement." : null;
}
