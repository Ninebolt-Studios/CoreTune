using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Win32;

namespace CoreTune.Core;

/// <summary>One reversible change. A tweak is made of one or more of these.</summary>
public abstract class Op
{
    /// <summary>Names what is changed. Used as the key in the undo file, so keep it stable.</summary>
    public abstract string Target { get; }
    /// <summary>What turning it on does, in one line. Shown on the website.</summary>
    public abstract string Change { get; }
    public virtual bool Applicable(IHost host) => true;
    public abstract bool IsApplied(IHost host);
    /// <summary>The current state, in a form that <see cref="Restore"/> understands.</summary>
    public abstract string Capture(IHost host);
    public abstract void Apply(IHost host);
    /// <param name="captured">What Capture returned, or null to go back to the Windows default.</param>
    public abstract void Restore(IHost host, string? captured);
}

public sealed class RegistryOp(string path, string name, RegValue value, RegValue? windowsDefault = null) : Op
{
    public string Path => path;
    public override string Target => $@"{path}\{name}";
    public override string Change =>
        $@"{path}\{(name.Length == 0 ? "(Default)" : name)} = {(value.Kind == RegistryValueKind.String ? $"\"{value.Data}\"" : value.Data)}";
    public override bool IsApplied(IHost host) => host.Registry.Get(path, name) == value;
    public override string Capture(IHost host) => JsonSerializer.Serialize(host.Registry.Get(path, name));
    public override void Apply(IHost host) => host.Registry.Set(path, name, value);

    public override void Restore(IHost host, string? captured)
    {
        var old = captured is null ? windowsDefault : JsonSerializer.Deserialize<RegValue?>(captured);
        if (old is null) host.Registry.Delete(path, name);
        else host.Registry.Set(path, name, old);
    }
}

/// <summary>Changes one entry of a "Name=1;Other=0;" string and leaves the other entries alone.</summary>
public sealed class RegistryListOp(string path, string name, string entry, string value) : Op
{
    public override string Target => $@"{path}\{name}#{entry}";
    public override string Change => $@"{path}\{name}: {entry}={value}";

    List<KeyValuePair<string, string>> Read(IHost host) =>
        (host.Registry.Get(path, name)?.Data ?? "")
            .Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Split('=', 2))
            .Select(p => KeyValuePair.Create(p[0], p.Length > 1 ? p[1] : ""))
            .ToList();

    string? Current(IHost host) => Read(host).Where(p => p.Key == entry).Select(p => p.Value).FirstOrDefault();

    void Write(IHost host, string? newValue)
    {
        var items = Read(host);
        items.RemoveAll(p => p.Key == entry);
        if (newValue is not null) items.Add(KeyValuePair.Create(entry, newValue));
        if (items.Count == 0) host.Registry.Delete(path, name);
        else host.Registry.Set(path, name, RegValue.Text(string.Concat(items.Select(p => $"{p.Key}={p.Value};"))));
    }

    public override bool IsApplied(IHost host) => Current(host) == value;
    public override string Capture(IHost host) => JsonSerializer.Serialize(Current(host));
    public override void Apply(IHost host) => Write(host, value);
    public override void Restore(IHost host, string? captured) =>
        Write(host, captured is null ? null : JsonSerializer.Deserialize<string?>(captured));
}

/// <summary>Disables a service and stops it.</summary>
public sealed class ServiceOp(string service, string windowsDefault) : Op
{
    string Key => $@"HKLM\SYSTEM\CurrentControlSet\Services\{service}";
    public override string Target => $"service:{service}";
    public override string Change => $"Service {service}: disabled";
    public override bool Applicable(IHost host) => host.Registry.Get(Key, "Start") is not null;
    public override bool IsApplied(IHost host) => Capture(host) == "disabled";

    public override string Capture(IHost host) => host.Registry.Get(Key, "Start")?.Data switch
    {
        "2" => host.Registry.Get(Key, "DelayedAutostart")?.Data == "1" ? "delayed-auto" : "auto",
        "4" => "disabled",
        _ => "demand"
    };

    public override void Apply(IHost host)
    {
        host.RunOrThrow("sc", "config", service, "start=", "disabled");
        host.Run("sc", "stop", service); // Fails when it is not running, which is fine.
    }

    public override void Restore(IHost host, string? captured)
    {
        var mode = captured is "auto" or "delayed-auto" or "demand" or "disabled" ? captured : windowsDefault;
        host.RunOrThrow("sc", "config", service, "start=", mode);
        if (mode is "auto" or "delayed-auto") host.Run("sc", "start", service);
    }
}

public sealed class ScheduledTaskOp(string task) : Op
{
    public override string Target => $"task:{task}";
    public override string Change => $"Scheduled task {task}: disabled";

    bool? Enabled(IHost host)
    {
        var r = host.Run("schtasks", "/Query", "/TN", task, "/XML");
        if (r.ExitCode != 0) return null;
        XElement? settings;
        try { settings = XDocument.Parse(r.Output.Trim()).Root!.Elements().FirstOrDefault(e => e.Name.LocalName == "Settings"); }
        catch (XmlException) { return null; }
        // Triggers have their own <Enabled>, so look only at the one directly under <Settings>.
        return settings?.Elements().FirstOrDefault(e => e.Name.LocalName == "Enabled")?.Value.Trim() != "false";
    }

    public override bool Applicable(IHost host) => Enabled(host) is not null;
    public override bool IsApplied(IHost host) => Enabled(host) == false;
    public override string Capture(IHost host) => Enabled(host) == false ? "disabled" : "enabled";
    public override void Apply(IHost host) => host.RunOrThrow("schtasks", "/Change", "/TN", task, "/Disable");
    public override void Restore(IHost host, string? captured) =>
        host.RunOrThrow("schtasks", "/Change", "/TN", task, captured == "disabled" ? "/Disable" : "/Enable");
}

/// <summary>Adds a copy of the hidden Ultimate Performance plan and switches to it.</summary>
public sealed class PowerPlanOp : Op
{
    const string Ultimate = "e9a42b02-d5df-448d-aa00-03f14749eb61";
    const string Balanced = "381b4222-f694-41f0-9685-ff5bb260df2e";
    public const string Ours = "7ed11e00-5c1a-4b6e-9d0f-0a6c1f3b2e71";
    const string Schemes = @"HKLM\SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes";

    public override string Target => "powerplan";
    public override string Change => "Power plan: a copy of Ultimate Performance";
    public override string Capture(IHost host) => host.Registry.Get(Schemes, "ActivePowerScheme")?.Data ?? Balanced;

    public override bool IsApplied(IHost host) =>
        Capture(host).ToLowerInvariant() is Ours or Ultimate;

    public override void Apply(IHost host)
    {
        if (!host.Registry.KeyExists($@"{Schemes}\{Ours}"))
        {
            host.RunOrThrow("powercfg", "/duplicatescheme", Ultimate, Ours);
            host.Run("powercfg", "/changename", Ours, "CoreTune Ultimate Performance");
        }
        host.RunOrThrow("powercfg", "/setactive", Ours);
    }

    public override void Restore(IHost host, string? captured)
    {
        var old = Guid.TryParse(captured, out var g) ? g.ToString() : Balanced;
        // The earlier plan may have been deleted since.
        if (host.Run("powercfg", "/setactive", old).ExitCode != 0)
            host.RunOrThrow("powercfg", "/setactive", Balanced);
        host.Run("powercfg", "/delete", Ours);
    }
}

/// <summary>Turns off hibernation, which also deletes hiberfil.sys.</summary>
public sealed class HibernationOp : Op
{
    const string Power = @"HKLM\SYSTEM\CurrentControlSet\Control\Power";

    static string? State(IHost host) =>
        (host.Registry.Get(Power, "HibernateEnabled") ?? host.Registry.Get(Power, "HibernateEnabledDefault"))?.Data;

    public override string Target => "hibernation";
    public override string Change => "powercfg /hibernate off";
    public override bool Applicable(IHost host) => State(host) is not null;
    public override bool IsApplied(IHost host) => State(host) == "0";
    public override string Capture(IHost host) => IsApplied(host) ? "off" : "on";
    public override void Apply(IHost host) => host.RunOrThrow("powercfg", "/hibernate", "off");
    public override void Restore(IHost host, string? captured) =>
        host.RunOrThrow("powercfg", "/hibernate", captured == "off" ? "off" : "on");
}
