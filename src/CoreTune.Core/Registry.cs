using System.Globalization;
using Microsoft.Win32;

namespace CoreTune.Core;

/// <summary>A registry value in a canonical string form, so it can be compared and saved to JSON as is.</summary>
public sealed record RegValue(RegistryValueKind Kind, string Data)
{
    public static RegValue Dword(int v) => new(RegistryValueKind.DWord, v.ToString(CultureInfo.InvariantCulture));
    public static RegValue Text(string v) => new(RegistryValueKind.String, v);
    public static RegValue Binary(byte[] v) => new(RegistryValueKind.Binary, Convert.ToBase64String(v));

    public static RegValue From(object value, RegistryValueKind kind) => new(kind, value switch
    {
        byte[] b => Convert.ToBase64String(b),
        string[] a => string.Join('\0', a),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? ""
    });

    public object ToObject() => Kind switch
    {
        RegistryValueKind.DWord => int.Parse(Data, CultureInfo.InvariantCulture),
        RegistryValueKind.QWord => long.Parse(Data, CultureInfo.InvariantCulture),
        RegistryValueKind.MultiString => Data.Length == 0 ? Array.Empty<string>() : Data.Split('\0'),
        RegistryValueKind.String or RegistryValueKind.ExpandString => Data,
        _ => Convert.FromBase64String(Data)
    };
}

public interface IRegistry
{
    RegValue? Get(string path, string name);
    void Set(string path, string name, RegValue value);
    /// <summary>Deletes a value, then its key and that key's parent if they are left empty. Keys directly under a hive stay.</summary>
    void Delete(string path, string name);
    bool KeyExists(string path);
    IReadOnlyList<string> ValueNames(string path);
    /// <summary>The names of the keys directly under a key.</summary>
    IReadOnlyList<string> SubKeys(string path);
}

/// <param name="root">Optional HKCU subkey that every path is redirected under. Used by the tests.</param>
public sealed class WindowsRegistry(string? root = null) : IRegistry
{
    (RegistryKey Hive, string Sub) Resolve(string path)
    {
        if (root is not null) return (RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64), $@"{root}\{path}");
        var cut = path.IndexOf('\\');
        var hive = path[..cut] switch
        {
            "HKCU" => RegistryHive.CurrentUser,
            "HKLM" => RegistryHive.LocalMachine,
            var h => throw new ArgumentException($"Unknown registry hive: {h}")
        };
        return (RegistryKey.OpenBaseKey(hive, RegistryView.Registry64), path[(cut + 1)..]);
    }

    T Read<T>(string path, T missing, Func<RegistryKey, T> read)
    {
        var (hive, sub) = Resolve(path);
        using (hive)
        using (var key = hive.OpenSubKey(sub))
            return key is null ? missing : read(key);
    }

    public RegValue? Get(string path, string name) => Read<RegValue?>(path, null, key =>
        key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames) is { } v
            ? RegValue.From(v, key.GetValueKind(name)) : null);

    public bool KeyExists(string path) => Read(path, false, _ => true);

    public IReadOnlyList<string> ValueNames(string path) => Read<IReadOnlyList<string>>(path, [], k => k.GetValueNames());

    public IReadOnlyList<string> SubKeys(string path) => Read<IReadOnlyList<string>>(path, [], k => k.GetSubKeyNames());

    public void Set(string path, string name, RegValue value)
    {
        var (hive, sub) = Resolve(path);
        using (hive)
        using (var key = hive.CreateSubKey(sub, writable: true))
            key.SetValue(name, value.ToObject(), value.Kind);
    }

    public void Delete(string path, string name)
    {
        var (hive, sub) = Resolve(path);
        using (hive)
        {
            using (var key = hive.OpenSubKey(sub, writable: true))
            {
                if (key is null) return;
                key.DeleteValue(name, throwOnMissingValue: false);
            }
            for (var level = 0; level < 2 && sub.Contains('\\'); level++)
            {
                using (var key = hive.OpenSubKey(sub))
                    if (key is null || key.ValueCount > 0 || key.SubKeyCount > 0) return;
                hive.DeleteSubKey(sub, throwOnMissingSubKey: false);
                sub = sub[..sub.LastIndexOf('\\')];
            }
        }
    }
}
