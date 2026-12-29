using System.Runtime.InteropServices;

namespace CoreTune.Core;

public interface INvidiaSettings
{
    bool Available { get; }
    /// <summary>The value a person or program chose for all games, or null when it is on the driver's default.</summary>
    uint? Get(uint setting);
    /// <summary>Null goes back to the driver's default.</summary>
    void Set(uint setting, uint? value);
}

/// <summary>
/// Global driver settings through NVAPI, which every NVIDIA driver installs.
/// Function and setting numbers are from NVIDIA's public headers: https://github.com/NVIDIA/nvapi
/// </summary>
public sealed unsafe class NvidiaSettings : INvidiaSettings
{
    const int Ok = 0, SettingNotFound = -160;

    // NVDRS_SETTING_V1: version, 4096 bytes of name, five numbers, then two unions of 4100 bytes each.
    const int Size = 12320, IdAt = 4100, TypeAt = 4104, LocationAt = 4108, IsDefaultAt = 4112, ValueAt = 8220;
    const uint Version = Size | 1 << 16;
    const int DwordType = 0, CurrentProfile = 0;

    static readonly nint Entry = Load();
    public bool Available => Entry != 0;

    static nint Load()
    {
        if (!OperatingSystem.IsWindows()) return 0;
        // A full path, because this process is elevated.
        if (!NativeLibrary.TryLoad(Path.Combine(Environment.SystemDirectory, "nvapi64.dll"), out var library)) return 0;
        if (!NativeLibrary.TryGetExport(library, "nvapi_QueryInterface", out var entry)) return 0;
        var initialize = (delegate* unmanaged[Cdecl]<int>)((delegate* unmanaged[Cdecl]<uint, nint>)entry)(0x0150e828);
        return initialize != null && initialize() == Ok ? entry : 0;
    }

    static nint Function(uint id)
    {
        var f = ((delegate* unmanaged[Cdecl]<uint, nint>)Entry)(id);
        return f != 0 ? f : throw new InvalidOperationException("This NVIDIA driver does not support changing settings.");
    }

    static void Check(int status, string what)
    {
        if (status != Ok) throw new InvalidOperationException($"The NVIDIA driver refused to {what} (code {status}).");
    }

    /// <summary>Opens the settings, runs the work on the profile that applies to all games, and closes them.</summary>
    static T WithProfile<T>(Func<nint, nint, T> work)
    {
        nint session, profile;
        Check(((delegate* unmanaged[Cdecl]<nint*, int>)Function(0x0694d52e))(&session), "open its settings");
        try
        {
            Check(((delegate* unmanaged[Cdecl]<nint, int>)Function(0x375dbd6b))(session), "load its settings");
            Check(((delegate* unmanaged[Cdecl]<nint, nint*, int>)Function(0xda8466a0))(session, &profile), "open the global profile");
            return work(session, profile);
        }
        finally { ((delegate* unmanaged[Cdecl]<nint, int>)Function(0xdad9cff8))(session); }
    }

    public uint? Get(uint setting) => !Available ? null : WithProfile<uint?>((session, profile) =>
    {
        var buffer = (byte*)NativeMemory.AllocZeroed(Size);
        try
        {
            *(uint*)buffer = Version;
            var status = ((delegate* unmanaged[Cdecl]<nint, nint, uint, byte*, int>)Function(0x73bf8338))(session, profile, setting, buffer);
            if (status == SettingNotFound) return null;
            Check(status, "read a setting");
            var chosen = *(int*)(buffer + LocationAt) == CurrentProfile && *(int*)(buffer + IsDefaultAt) == 0;
            return chosen && *(int*)(buffer + TypeAt) == DwordType ? *(uint*)(buffer + ValueAt) : null;
        }
        finally { NativeMemory.Free(buffer); }
    });

    public void Set(uint setting, uint? value) => WithProfile((session, profile) =>
    {
        if (value is { } v)
        {
            var buffer = (byte*)NativeMemory.AllocZeroed(Size);
            try
            {
                *(uint*)buffer = Version;
                *(uint*)(buffer + IdAt) = setting;
                *(int*)(buffer + TypeAt) = DwordType;
                *(uint*)(buffer + ValueAt) = v;
                Check(((delegate* unmanaged[Cdecl]<nint, nint, byte*, int>)Function(0x577dd202))(session, profile, buffer), "change a setting");
            }
            finally { NativeMemory.Free(buffer); }
        }
        else
        {
            var status = ((delegate* unmanaged[Cdecl]<nint, nint, uint, int>)Function(0x53f0381e))(session, profile, setting);
            if (status != SettingNotFound) Check(status, "reset a setting");
        }
        Check(((delegate* unmanaged[Cdecl]<nint, int>)Function(0xfcbc7e14))(session), "save its settings");
        return true;
    });
}
