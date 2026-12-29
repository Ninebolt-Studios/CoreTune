using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace CoreTune.Core;

/// <summary>Sets the same value in every key that belongs to a kind of device, such as all NVIDIA cards.</summary>
/// <param name="device">What the keys belong to, for people and for the undo file.</param>
public sealed class DeviceOp(string device, Func<IHost, IEnumerable<string>> keys, string name, RegValue value) : Op
{
    /// <summary>Only change drivers that already have the setting, because others ignore it.</summary>
    public bool MustExist { get; init; }
    /// <summary>Turn on only these bits and keep the others.</summary>
    public int Bits { get; init; }
    /// <summary>What Windows or the driver uses when nothing is recorded. Null removes the value.</summary>
    public RegValue? Default { get; init; }

    public override string Target => $@"{device}\{name}";
    public override string Change => Bits != 0
        ? $"{device}, driver key: {name}, bit 0x{Bits:x} on"
        : $"{device}, driver key: {name} = {(value.Kind == RegistryValueKind.Binary ? Convert.ToHexString(Convert.FromBase64String(value.Data)) : value.Data)}";

    // Network drivers list the choices they accept. A value that is not on the list could mean something else to them.
    static string Choices(string key, string name) => $@"{key}\Ndi\Params\{name}";
    bool Accepts(IHost host, string key)
    {
        var choices = Choices(key, name) + @"\enum";
        return !host.Registry.KeyExists(choices) || host.Registry.ValueNames(choices).Contains(value.Data);
    }

    IEnumerable<string> Keys(IHost host) => keys(host)
        .Where(k => (!MustExist || host.Registry.Get(k, name) is not null) && Accepts(host, k));

    RegValue Wanted(RegValue? current) =>
        Bits != 0 ? RegValue.Dword((current is null ? 0 : int.Parse(current.Data, CultureInfo.InvariantCulture)) | Bits)
        : current is null || !MustExist ? value
        : value with { Kind = current.Kind }; // Drivers differ in whether they store text or a number.

    public override bool Applicable(IHost host) => Keys(host).Any();
    public override bool IsApplied(IHost host) => Keys(host).All(k => host.Registry.Get(k, name) is { } v && v == Wanted(v));
    public override string Capture(IHost host) => JsonSerializer.Serialize(Keys(host).ToDictionary(k => k, k => host.Registry.Get(k, name)));

    public override void Apply(IHost host)
    {
        foreach (var k in Keys(host).ToList()) host.Registry.Set(k, name, Wanted(host.Registry.Get(k, name)));
    }

    public override void Restore(IHost host, string? captured)
    {
        var saved = captured is null ? [] : JsonSerializer.Deserialize<Dictionary<string, RegValue?>>(captured) ?? [];
        // Only keys that still exist: reinstalling a driver can remove or renumber them.
        foreach (var k in Keys(host).Union(saved.Keys.Where(host.Registry.KeyExists)).ToList())
        {
            var old = saved.TryGetValue(k, out var s) ? s : DefaultFor(host, k);
            if (old is null) host.Registry.Delete(k, name);
            else host.Registry.Set(k, name, old);
        }
    }

    RegValue? DefaultFor(IHost host, string key)
    {
        var current = host.Registry.Get(key, name);
        if (Bits != 0 && current is not null) return RegValue.Dword(int.Parse(current.Data, CultureInfo.InvariantCulture) & ~Bits);
        var fromDriver = host.Registry.Get(Choices(key, name), "default");
        return fromDriver is not null && current is not null ? fromDriver with { Kind = current.Kind } : Default;
    }
}

/// <summary>Changes one setting inside the active power plan, for both mains and battery.</summary>
public sealed partial class PowerSettingOp(string label, string group, string setting, int value, int defaultPluggedIn, int defaultBattery) : Op
{
    const string Schemes = @"HKLM\SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes";
    sealed record State(string Plan, int PluggedIn, int Battery);

    [GeneratedRegex("0x([0-9a-fA-F]{8})")] private static partial Regex Hex();

    static string? Plan(IHost host) => Guid.TryParse(host.Registry.Get(Schemes, "ActivePowerScheme")?.Data, out var g) ? g.ToString() : null;

    State? Read(IHost host)
    {
        if (Plan(host) is not { } plan) return null;
        var r = host.Run("powercfg", "/qh", plan, group, setting);
        // The text is translated, but the last two numbers are always the mains and battery values.
        var numbers = Hex().Matches(r.Output);
        if (r.ExitCode != 0 || numbers.Count < 2) return null;
        int Number(Index i) => int.Parse(numbers[i.GetOffset(numbers.Count)].Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return new(plan, Number(^2), Number(^1));
    }

    static void Write(IHost host, string group, string setting, State s)
    {
        host.RunOrThrow("powercfg", "/setacvalueindex", s.Plan, group, setting, s.PluggedIn.ToString(CultureInfo.InvariantCulture));
        host.RunOrThrow("powercfg", "/setdcvalueindex", s.Plan, group, setting, s.Battery.ToString(CultureInfo.InvariantCulture));
        if (Plan(host) == s.Plan) host.RunOrThrow("powercfg", "/setactive", s.Plan); // Loads the new values.
    }

    public override string Target => $"power:{setting}";
    public override string Change => $"Active power plan: {label}";
    public override bool Applicable(IHost host) => Read(host) is not null;
    public override bool IsApplied(IHost host) => Read(host) is { } s && s.PluggedIn == value && s.Battery == value;
    public override string Capture(IHost host) => JsonSerializer.Serialize(Read(host));
    public override void Apply(IHost host) =>
        Write(host, group, setting, new(Plan(host) ?? throw new InvalidOperationException("No active power plan."), value, value));

    public override void Restore(IHost host, string? captured)
    {
        var old = captured is null ? null : JsonSerializer.Deserialize<State>(captured);
        old ??= Plan(host) is { } plan ? new(plan, defaultPluggedIn, defaultBattery) : null;
        // Without the plan, the setting that was changed in it is gone too.
        if (old is not null && host.Registry.KeyExists($@"{Schemes}\{old.Plan}")) Write(host, group, setting, old);
    }
}

/// <summary>Changes a global setting in the NVIDIA driver, the same ones as in the NVIDIA Control Panel.</summary>
public sealed class NvidiaOp(uint id, string setting, uint value, string choice) : Op
{
    public override string Target => $"nvidia:{id:x8}";
    public override string Change => $"NVIDIA Control Panel, global: {setting} = {choice}";
    public override bool Applicable(IHost host) => host.Nvidia.Available;
    public override bool IsApplied(IHost host) => host.Nvidia.Get(id) == value;
    public override string Capture(IHost host) => host.Nvidia.Get(id)?.ToString(CultureInfo.InvariantCulture) ?? "default";
    public override void Apply(IHost host) => host.Nvidia.Set(id, value);
    public override void Restore(IHost host, string? captured) =>
        host.Nvidia.Set(id, uint.TryParse(captured, NumberStyles.None, CultureInfo.InvariantCulture, out var old) ? old : null);
}
