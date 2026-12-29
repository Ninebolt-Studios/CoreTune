using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace CoreTune.Core;

public sealed record CommandResult(int ExitCode, string Output);

/// <summary>Everything the tweaks touch outside this process.</summary>
public interface IHost
{
    IRegistry Registry { get; }
    int Build { get; }
    /// <summary>True on laptops and tablets.</summary>
    bool HasBattery { get; }
    INvidiaSettings Nvidia { get; }
    CommandResult Run(string tool, params string[] args);
}

public static class HostExtensions
{
    public static void RunOrThrow(this IHost host, string tool, params string[] args)
    {
        var r = host.Run(tool, args);
        if (r.ExitCode != 0)
            throw new InvalidOperationException($"{tool} failed (code {r.ExitCode}): {r.Output.Trim()}");
    }
}

public sealed class WindowsHost : IHost
{
    public IRegistry Registry { get; } = new WindowsRegistry();
    public int Build { get; } = Environment.OSVersion.Version.Build;
    public bool HasBattery { get; } = GetSystemPowerStatus(out var power) && power.Battery is not (NoBattery or UnknownBattery);
    public INvidiaSettings Nvidia { get; } = new NvidiaSettings();

    const byte NoBattery = 128, UnknownBattery = 255;

    [StructLayout(LayoutKind.Sequential)]
    struct PowerStatus { public byte Mains, Battery, Percent, Saver; public int Seconds, FullSeconds; }

    [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out PowerStatus status);

    public CommandResult Run(string tool, params string[] args)
    {
        // Full paths only: this process is elevated, so never let the search path choose the program.
        var exe = tool == "powershell"
            ? Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe")
            : Path.Combine(Environment.SystemDirectory, tool + ".exe");
        var info = new ProcessStartInfo(exe)
        {
            CreateNoWindow = true, UseShellExecute = false,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var a in args) info.ArgumentList.Add(a);
        Process? started;
        try { started = Process.Start(info); }
        catch (Win32Exception e) { throw new InvalidOperationException($"Could not start {tool}.", e); }
        using var p = started ?? throw new InvalidOperationException($"Could not start {tool}.");
        var stdout = p.StandardOutput.ReadToEndAsync();
        var stderr = p.StandardError.ReadToEndAsync();
        if (!p.WaitForExit(TimeSpan.FromMinutes(5)))
        {
            p.Kill(entireProcessTree: true);
            throw new TimeoutException($"{tool} took longer than 5 minutes and was stopped.");
        }
        var error = stderr.Result;
        return new(p.ExitCode, p.ExitCode == 0 || error.Length == 0 ? stdout.Result : error);
    }
}
