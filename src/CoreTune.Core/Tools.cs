namespace CoreTune.Core;

public sealed record StartupApp(string Name, string Command, string Source, bool Enabled, string ApprovedKey);

/// <summary>Startup apps, switched on and off the way Task Manager does it, so nothing is deleted.</summary>
public sealed class StartupApps(IHost host)
{
    const string Cv = @"SOFTWARE\Microsoft\Windows\CurrentVersion";
    const string Approved = Cv + @"\Explorer\StartupApproved";

    public List<StartupApp> List()
    {
        var apps = new List<StartupApp>();
        AddRun($@"HKCU\{Cv}\Run", $@"HKCU\{Approved}\Run", "This user");
        AddRun($@"HKLM\{Cv}\Run", $@"HKLM\{Approved}\Run", "All users");
        AddRun(@"HKLM\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run", $@"HKLM\{Approved}\Run32", "All users (32-bit)");
        AddFolder(Environment.SpecialFolder.Startup, $@"HKCU\{Approved}\StartupFolder", "Startup folder");
        AddFolder(Environment.SpecialFolder.CommonStartup, $@"HKLM\{Approved}\StartupFolder", "Startup folder (all users)");
        return apps.OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase).ToList();

        void AddRun(string key, string approved, string source)
        {
            foreach (var name in host.Registry.ValueNames(key).Where(n => n.Length > 0))
                apps.Add(new(name, host.Registry.Get(key, name)?.Data ?? "", source, IsEnabled(approved, name), approved));
        }
        void AddFolder(Environment.SpecialFolder folder, string approved, string source)
        {
            var dir = Environment.GetFolderPath(folder);
            if (dir.Length == 0 || !Directory.Exists(dir)) return;
            foreach (var file in Directory.EnumerateFiles(dir).Where(f => !f.EndsWith("desktop.ini", StringComparison.OrdinalIgnoreCase)))
                apps.Add(new(Path.GetFileName(file), file, source, IsEnabled(approved, Path.GetFileName(file)), approved));
        }
    }

    // An odd first byte means disabled. No value at all means enabled.
    bool IsEnabled(string approved, string name) =>
        host.Registry.Get(approved, name)?.ToObject() is not byte[] { Length: > 0 } b || (b[0] & 1) == 0;

    public void SetEnabled(StartupApp app, bool enabled)
    {
        var data = new byte[12];
        data[0] = (byte)(enabled ? 2 : 3);
        if (!enabled) BitConverter.TryWriteBytes(data.AsSpan(4), DateTime.UtcNow.ToFileTimeUtc());
        host.Registry.Set(app.ApprovedKey, app.Name, RegValue.Binary(data));
    }
}

public sealed record StoreApp(string Package, string Name, string Description);

public sealed class StoreApps(IHost host)
{
    public static IReadOnlyList<StoreApp> Known { get; } =
    [
        new("Microsoft.Copilot", "Copilot", "AI assistant app"),
        new("Microsoft.549981C3F5F10", "Cortana", "Discontinued voice assistant"),
        new("Microsoft.BingNews", "News", "News feed"),
        new("Microsoft.BingWeather", "Weather", "Weather forecast"),
        new("Microsoft.GetHelp", "Get Help", "Microsoft support app. Some Windows troubleshooters need it"),
        new("Microsoft.Getstarted", "Tips", "Windows tips"),
        new("Microsoft.WindowsFeedbackHub", "Feedback Hub", "Sends feedback to Microsoft"),
        new("Microsoft.MicrosoftOfficeHub", "Microsoft 365 hub", "Promotes Office. Does not remove Office itself"),
        new("Microsoft.OutlookForWindows", "New Outlook", "Mail app. Keep it if you read mail here"),
        new("microsoft.windowscommunicationsapps", "Mail and Calendar", "Old mail app"),
        new("MSTeams", "Teams", "Chat and meetings"),
        new("MicrosoftTeams", "Teams (old)", "Consumer Teams from early Windows 11"),
        new("Microsoft.SkypeApp", "Skype", "Discontinued"),
        new("Microsoft.People", "People", "Contacts"),
        new("Microsoft.YourPhone", "Phone Link", "Connects your phone to the PC"),
        new("Microsoft.Todos", "To Do", "Task lists"),
        new("Microsoft.PowerAutomateDesktop", "Power Automate", "Desktop automation"),
        new("Microsoft.Windows.DevHome", "Dev Home", "Discontinued developer dashboard"),
        new("Microsoft.WindowsMaps", "Maps", "Discontinued"),
        new("Microsoft.ZuneVideo", "Movies & TV", "Video player and store"),
        new("Microsoft.ZuneMusic", "Media Player", "Plays music and video. Keep it unless you use VLC or similar"),
        new("Clipchamp.Clipchamp", "Clipchamp", "Video editor"),
        new("Microsoft.MicrosoftSolitaireCollection", "Solitaire", "Card games with ads"),
        new("Microsoft.Microsoft3DViewer", "3D Viewer", "Views 3D models"),
        new("Microsoft.3DBuilder", "3D Builder", "Discontinued"),
        new("Microsoft.MSPaint", "Paint 3D", "Discontinued. Does not remove normal Paint"),
        new("Microsoft.Office.OneNote", "OneNote for Windows 10", "Discontinued. Does not remove desktop OneNote"),
        new("Microsoft.MicrosoftStickyNotes", "Sticky Notes", "Check that you have no notes in it first"),
        new("Microsoft.WindowsAlarms", "Clock", "Alarms, timers and world clock"),
        new("Microsoft.WindowsCamera", "Camera", "Keep it if you use a webcam without other software"),
        new("Microsoft.Windows.Photos", "Photos", "Opens your pictures. Keep it unless you have another viewer"),
        new("Microsoft.GamingApp", "Xbox", "Needed for Game Pass"),
        new("Microsoft.XboxApp", "Xbox Console Companion", "Discontinued"),
        new("Microsoft.XboxGamingOverlay", "Game Bar", "Win+G overlay. Without it, Windows can ask for an app when a game starts"),
        new("Microsoft.MixedReality.Portal", "Mixed Reality Portal", "Discontinued VR support"),
        new("7EE7776C.LinkedInforWindows", "LinkedIn", "Often preinstalled"),
        new("BytedancePte.Ltd.TikTok", "TikTok", "Often preinstalled"),
        new("Disney.37853FC22B2CE", "Disney+", "Often preinstalled"),
        new("king.com.CandyCrushSaga", "Candy Crush Saga", "Often preinstalled"),
        new("king.com.CandyCrushSodaSaga", "Candy Crush Soda", "Often preinstalled"),
    ];

    static readonly string[] Shell = ["-NoProfile", "-NonInteractive", "-Command"];

    public List<StoreApp> Installed()
    {
        var r = host.Run("powershell", [.. Shell, "Get-AppxPackage | ForEach-Object { $_.Name }"]);
        if (r.ExitCode != 0) throw new InvalidOperationException(r.Output.Trim());
        var names = r.Output.Split('\n', StringSplitOptions.TrimEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return Known.Where(a => names.Contains(a.Package)).ToList();
    }

    public void Remove(StoreApp app) => host.RunOrThrow("powershell",
        [.. Shell, $"$ErrorActionPreference='Stop'; Get-AppxPackage -Name '{app.Package}' | Remove-AppxPackage"]);
}

public sealed record CleanTarget(string Name, string Description, string[] Folders, string Pattern = "*");
public sealed record CleanResult(long Bytes, int Skipped);

/// <summary>Deletes leftover files. Files touched in the last day are kept, because installers may still need them.</summary>
public static class Cleaner
{
    public static IReadOnlyList<CleanTarget> Targets { get; } = Create();

    static CleanTarget[] Create()
    {
        var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var data = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        return
        [
            new("Temporary files", "Leftovers from apps and installers", [Path.Combine(local, "Temp"), Path.Combine(win, "Temp")]),
            new("Windows Update downloads", "Installers for updates. Windows downloads again what it still needs", [Path.Combine(win, @"SoftwareDistribution\Download")]),
            new("Crash dumps and error reports", "Only useful if you are debugging a crash",
                [Path.Combine(local, "CrashDumps"), Path.Combine(win, "Minidump"), Path.Combine(data, @"Microsoft\Windows\WER\ReportArchive"), Path.Combine(data, @"Microsoft\Windows\WER\ReportQueue")]),
            new("Thumbnail cache", "Explorer rebuilds it as you browse", [Path.Combine(local, @"Microsoft\Windows\Explorer")], "thumbcache_*.db"),
        ];
    }

    public static long Measure(CleanTarget t) => Files(t).Sum(f => { try { return f.Length; } catch (IOException) { return 0; } });

    public static CleanResult Clean(CleanTarget t)
    {
        long bytes = 0; var skipped = 0;
        foreach (var file in Files(t).ToList())
        {
            try { var size = file.Length; file.IsReadOnly = false; file.Delete(); bytes += size; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { skipped++; }
        }
        if (t.Pattern == "*") foreach (var root in t.Folders) RemoveEmptyFolders(root);
        return new(bytes, skipped);
    }

    // Links are skipped. This process is elevated, and a link in a temp folder can point anywhere on the disk.
    static EnumerationOptions Options(bool recurse) => new()
    {
        RecurseSubdirectories = recurse, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint
    };

    static bool IsRealFolder(string path) =>
        new DirectoryInfo(path) is { Exists: true } d && !d.Attributes.HasFlag(FileAttributes.ReparsePoint);

    static IEnumerable<FileInfo> Files(CleanTarget t)
    {
        var cutoff = DateTime.UtcNow.AddDays(-1);
        return t.Folders.Where(IsRealFolder)
            .SelectMany(f => new DirectoryInfo(f).EnumerateFiles(t.Pattern, Options(t.Pattern == "*")))
            .Where(f => t.Pattern != "*" || (f.LastWriteTimeUtc < cutoff && f.CreationTimeUtc < cutoff));
    }

    static void RemoveEmptyFolders(string root)
    {
        if (!IsRealFolder(root)) return;
        var cutoff = DateTime.UtcNow.AddDays(-1);
        foreach (var dir in new DirectoryInfo(root).EnumerateDirectories("*", Options(true)).OrderByDescending(d => d.FullName.Length).ToList())
        {
            // Not recursive, so it fails on any folder that still holds something.
            try { if (dir.CreationTimeUtc < cutoff) dir.Delete(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }
}
