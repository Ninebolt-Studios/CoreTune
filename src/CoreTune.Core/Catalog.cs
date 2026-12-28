using static CoreTune.Core.Category;

namespace CoreTune.Core;

/// <summary>
/// Every tweak. Only settings with a real, explainable effect belong here: no "RAM optimisers",
/// no network registry folklore, nothing that disables updates, Defender or CPU security mitigations.
/// </summary>
public static class Catalog
{
    const string Cv = @"HKCU\Software\Microsoft\Windows\CurrentVersion";
    const string Advanced = Cv + @"\Explorer\Advanced";
    const string Policy = @"HKLM\SOFTWARE\Policies\Microsoft";
    const string Control = @"HKLM\SYSTEM\CurrentControlSet\Control";

    static RegistryOp D(string path, string name, int value, int? def = null) =>
        new(path, name, RegValue.Dword(value), def is { } d ? RegValue.Dword(d) : null);
    static RegistryOp S(string path, string name, string value, string? def = null) =>
        new(path, name, RegValue.Text(value), def is null ? null : RegValue.Text(def));

    public static IReadOnlyList<Tweak> All { get; } =
    [
        // Gaming
        new("ultimate-power", Gaming, "Ultimate Performance power plan",
            "Keeps the CPU at high clocks and stops it parking cores, which cuts latency spikes.", [new PowerPlanOp()])
            { Preset = Preset.Recommended, Tradeoff = "More power and heat. Drains laptop batteries." },
        new("game-mode", Gaming, "Game Mode",
            "Gives the game priority and holds back Windows Update while you play.",
            [D(@"HKCU\Software\Microsoft\GameBar", "AutoGameModeEnabled", 1), D(@"HKCU\Software\Microsoft\GameBar", "AllowAutoGameMode", 1)])
            { Preset = Preset.Recommended },
        new("game-dvr", Gaming, "Turn off background recording",
            "Stops Game Bar from constantly recording your gameplay, which costs GPU time.",
            [D(@"HKCU\System\GameConfigStore", "GameDVR_Enabled", 0, 1), D(Cv + @"\GameDVR", "AppCaptureEnabled", 0, 1),
             D(Policy + @"\Windows\GameDVR", "AllowGameDVR", 0)])
            { Preset = Preset.Recommended, Needs = Needs.SignOut, Tradeoff = "Game Bar clips stop working. OBS and GPU recorders are not affected." },
        new("hags", Gaming, "Hardware-accelerated GPU scheduling",
            "Lets the GPU manage its own queue. Needed for DLSS Frame Generation.",
            [D(Control + @"\GraphicsDrivers", "HwSchMode", 2)])
            { Preset = Preset.Recommended, Needs = Needs.Reboot },
        new("windowed-opt", Gaming, "Optimizations for windowed games",
            "Gives older DirectX 10 and 11 games in a window the same low latency as fullscreen.",
            [new RegistryListOp(@"HKCU\Software\Microsoft\DirectX\UserGpuPreferences", "DirectXUserGlobalSettings", "SwapEffectUpgradeEnable", "1")])
            { Preset = Preset.Recommended, MinBuild = 22000 },
        new("mouse-accel", Gaming, "Turn off mouse acceleration",
            "Makes the pointer move the same distance for the same hand movement.",
            [S(@"HKCU\Control Panel\Mouse", "MouseSpeed", "0", "1"), S(@"HKCU\Control Panel\Mouse", "MouseThreshold1", "0", "6"),
             S(@"HKCU\Control Panel\Mouse", "MouseThreshold2", "0", "10")])
            { Preset = Preset.Recommended, Needs = Needs.SignOut },
        new("sticky-keys", Gaming, "Turn off the Sticky Keys shortcut",
            "Pressing Shift five times no longer pulls you out of the game.",
            [S(@"HKCU\Control Panel\Accessibility\StickyKeys", "Flags", "506", "510")])
            { Preset = Preset.Recommended, Needs = Needs.SignOut },
        new("power-throttling", Gaming, "Turn off power throttling",
            "Stops Windows from slowing down programs it considers to be in the background.",
            [D(Control + @"\Power\PowerThrottling", "PowerThrottlingOff", 1)])
            { Preset = Preset.Max, Needs = Needs.Reboot, Tradeoff = "Shorter battery life on laptops." },
        new("memory-integrity", Gaming, "Turn off Memory Integrity",
            "Removes virtualization overhead. Often the biggest gain here for CPU-limited games.",
            [D(Control + @"\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity", "Enabled", 0, 1)])
            { Preset = Preset.Max, Needs = Needs.Reboot, Tradeoff = "Less protection against malicious drivers. Some anti-cheats require it on." },
        new("vrr-windowed", Gaming, "Variable refresh rate for windowed games",
            "Lets G-Sync and FreeSync screens match the frame rate in games that lack support for it.",
            [new RegistryListOp(@"HKCU\Software\Microsoft\DirectX\UserGpuPreferences", "DirectXUserGlobalSettings", "VRROptimizeEnable", "1")])
            { Preset = Preset.Recommended },
        new("key-shortcuts", Gaming, "Turn off Filter Keys and Toggle Keys shortcuts",
            "Holding Shift or Num Lock no longer opens a pop-up during a game.",
            [S(@"HKCU\Control Panel\Accessibility\Keyboard Response", "Flags", "122", "126"),
             S(@"HKCU\Control Panel\Accessibility\ToggleKeys", "Flags", "58", "62")])
            { Preset = Preset.Recommended, Needs = Needs.SignOut },
        new("controller-guide", Gaming, "Stop controllers opening Game Bar",
            "The Xbox button no longer pops up Game Bar. Handy with Steam.",
            [D(@"HKCU\Software\Microsoft\GameBar", "UseNexusForGameBarEnabled", 0, 1)]),
        new("fullscreen-opt", Gaming, "Turn off fullscreen optimizations",
            "Older fullscreen games take full control of the screen. Try it if one stutters.",
            [D(@"HKCU\System\GameConfigStore", "GameDVR_FSEBehaviorMode", 2, 0), D(@"HKCU\System\GameConfigStore", "GameDVR_HonorUserFSEBehaviorMode", 1, 0),
             D(@"HKCU\System\GameConfigStore", "GameDVR_DXGIHonorFSEWindowsCompatible", 1, 0)])
            { Tradeoff = "Slower Alt+Tab. Many games run just as well with it on." },
        new("mpo", Gaming, "Turn off multiplane overlay",
            "A fix for flickering, black flashes or stutter on some GPUs, mostly with several screens.",
            [D(@"HKLM\SOFTWARE\Microsoft\Windows\Dwm", "OverlayTestMode", 5), D(Control + @"\GraphicsDrivers", "DisableOverlays", 1)])
            { Needs = Needs.Reboot, Tradeoff = "Can add latency in windowed games. Use it only if you have the problem. Not every Windows build obeys it." },
        new("global-timer", Gaming, "System-wide timer resolution",
            "One program's precise timer applies to all programs again, like before Windows 10 2004.",
            [D(Control + @"\Session Manager\kernel", "GlobalTimerResolutionRequests", 1)])
            { MinBuild = 22000, Needs = Needs.Reboot, Tradeoff = "Uses more power. Most games see no difference." },

        // Privacy
        new("telemetry", Privacy, "Minimum diagnostic data",
            "Sets diagnostic data to the lowest level your edition allows and turns off the service that sends it.",
            [D(Policy + @"\Windows\DataCollection", "AllowTelemetry", 0), new ServiceOp("DiagTrack", "auto")])
            { Preset = Preset.Recommended },
        new("telemetry-tasks", Privacy, "Turn off telemetry tasks",
            "Stops the compatibility scan and usage reports, which are known for sudden CPU and disk load.",
            [new ScheduledTaskOp(@"\Microsoft\Windows\Application Experience\Microsoft Compatibility Appraiser"),
             new ScheduledTaskOp(@"\Microsoft\Windows\Customer Experience Improvement Program\Consolidator"),
             new ScheduledTaskOp(@"\Microsoft\Windows\Customer Experience Improvement Program\UsbCeip")])
            { Preset = Preset.Recommended },
        new("ads", Privacy, "Turn off ads and suggestions",
            "No suggested apps, tips, lock screen ads or silently installed games.",
            [D(Cv + @"\AdvertisingInfo", "Enabled", 0, 1),
             D(Cv + @"\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", 0, 1),
             .. new[] { "SilentInstalledAppsEnabled", "SystemPaneSuggestionsEnabled", "SoftLandingEnabled",
                        "SubscribedContent-310093Enabled", "SubscribedContent-338387Enabled", "SubscribedContent-338388Enabled",
                        "SubscribedContent-338389Enabled", "SubscribedContent-338393Enabled", "SubscribedContent-353694Enabled",
                        "SubscribedContent-353696Enabled" }
                .Select(n => D(Cv + @"\ContentDeliveryManager", n, 0, 1))])
            { Preset = Preset.Recommended },
        new("web-search", Privacy, "Turn off web results in Start",
            "Start search shows only your apps, files and settings, and responds faster.",
            [D(@"HKCU\Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions", 1)])
            { Preset = Preset.Recommended, Needs = Needs.Explorer },
        new("activity", Privacy, "Turn off activity history",
            "Windows stops collecting which apps and files you open.",
            [D(Policy + @"\Windows\System", "PublishUserActivities", 0), D(Policy + @"\Windows\System", "UploadUserActivities", 0)])
            { Preset = Preset.Recommended },
        new("recall", Privacy, "Turn off Recall snapshots",
            "Blocks the Windows AI feature that saves pictures of your screen.",
            [D(Policy + @"\Windows\WindowsAI", "DisableAIDataAnalysis", 1)])
            { Preset = Preset.Recommended, MinBuild = 26100, Needs = Needs.Reboot },
        new("start-ads", Privacy, "Turn off Start and Explorer promotions",
            "No recommended apps in Start, OneDrive ads in Explorer or Microsoft account nags.",
            [D(Advanced, "Start_IrisRecommendations", 0, 1), D(Advanced, "Start_AccountNotifications", 0, 1),
             D(Advanced, "ShowSyncProviderNotifications", 0, 1),
             D(Cv + @"\SystemSettings\AccountNotifications", "EnableAccountNotifications", 0, 1),
             D(Cv + @"\UserProfileEngagement", "ScoobeSystemSettingEnabled", 0, 1)])
            { Preset = Preset.Recommended },
        new("search-highlights", Privacy, "Turn off search highlights",
            "Removes the daily pictures and trending topics from Windows search.",
            [D(Cv + @"\SearchSettings", "IsDynamicSearchBoxEnabled", 0, 1)])
            { Preset = Preset.Recommended },
        new("typing-data", Privacy, "Don't collect typing and handwriting",
            "Windows stops building a personal dictionary from what you type and sending samples.",
            [D(@"HKCU\Software\Microsoft\Input\TIPC", "Enabled", 0, 1),
             D(@"HKCU\Software\Microsoft\InputPersonalization", "RestrictImplicitTextCollection", 1, 0),
             D(@"HKCU\Software\Microsoft\InputPersonalization", "RestrictImplicitInkCollection", 1, 0),
             D(@"HKCU\Software\Microsoft\InputPersonalization\TrainedDataStore", "HarvestContacts", 0, 1),
             D(@"HKCU\Software\Microsoft\Personalization\Settings", "AcceptedPrivacyPolicy", 0, 1)])
            { Preset = Preset.Recommended },
        new("feedback", Privacy, "No feedback requests", "Windows stops asking what you think of it.",
            [D(@"HKCU\Software\Microsoft\Siuf\Rules", "NumberOfSIUFInPeriod", 0)])
            { Preset = Preset.Recommended },
        new("language-list", Privacy, "Hide your language list from websites",
            "One less detail that sites can use to recognize you.",
            [D(@"HKCU\Control Panel\International\User Profile", "HttpAcceptLanguageOptOut", 1)])
            { Preset = Preset.Recommended },
        new("remote-assistance", Privacy, "Turn off Remote Assistance",
            "Blocks the old remote help feature. Remote Desktop and Quick Assist are separate.",
            [D(Control + @"\Remote Assistance", "fAllowToGetHelp", 0, 1)])
            { Preset = Preset.Recommended },
        new("speech", Privacy, "Turn off online speech recognition", "Your voice is no longer sent to Microsoft for recognition.",
            [D(@"HKCU\Software\Microsoft\Speech_OneCore\Settings\OnlineSpeechPrivacy", "HasAccepted", 0)])
            { Tradeoff = "Voice typing with Win+H stops working." },
        new("app-tracking", Privacy, "Don't track app launches", "Windows stops counting which apps you start.",
            [D(Advanced, "Start_TrackProgs", 0, 1)])
            { Tradeoff = "Start can no longer show your most used apps." },
        new("location", Privacy, "Turn off location", "No app or website can ask Windows where you are.",
            [S(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\location", "Value", "Deny", "Allow")])
            { Tradeoff = "Breaks Find my device, automatic time zone and local weather." },
        new("error-reporting", Privacy, "Turn off error reporting", "Crash details stay on your PC.",
            [D(@"HKLM\SOFTWARE\Microsoft\Windows\Windows Error Reporting", "Disabled", 1)])
            { Tradeoff = "Crashes leave less information to troubleshoot with." },
        new("edge-extras", Privacy, "Quieter Edge",
            "Turns off the sidebar, shopping pop-ups, tips and ad personalization in Edge.",
            [D(Policy + @"\Edge", "HubsSidebarEnabled", 0), D(Policy + @"\Edge", "EdgeShoppingAssistantEnabled", 0),
             D(Policy + @"\Edge", "ShowRecommendationsEnabled", 0), D(Policy + @"\Edge", "PersonalizationReportingEnabled", 0)])
            { Tradeoff = "Edge says it is managed by your organization." },
        new("click-to-do", Privacy, "Turn off Click to Do", "Removes the AI actions that read what is on your screen.",
            [D(Policy + @"\Windows\WindowsAI", "DisableClickToDo", 1)])
            { MinBuild = 26100, Needs = Needs.SignOut },
        new("app-ai", Privacy, "Turn off AI in Notepad and Paint", "Removes the writing and image generation buttons.",
            [D(@"HKLM\SOFTWARE\Policies\WindowsNotepad", "DisableAIFeatures", 1),
             .. new[] { "DisableCocreator", "DisableGenerativeFill", "DisableImageCreator" }
                .Select(n => D(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint", n, 1))])
            { MinBuild = 22621 },

        // Background
        new("widgets", Background, "Turn off Widgets",
            "Removes the news and weather board along with the browser processes behind it.",
            [D(Policy + @"\Dsh", "AllowNewsAndInterests", 0)])
            { Preset = Preset.Recommended, MinBuild = 22000, Needs = Needs.Reboot },
        new("edge-background", Background, "Stop Edge running in the background",
            "Edge no longer preloads at sign-in or stays in memory after you close it.",
            [D(Policy + @"\Edge", "StartupBoostEnabled", 0), D(Policy + @"\Edge", "BackgroundModeEnabled", 0)])
            { Preset = Preset.Recommended, Tradeoff = "Edge says it is managed by your organization." },
        new("delivery-opt", Background, "Don't share updates with other PCs",
            "Stops Windows from using your upload bandwidth to send updates to strangers.",
            [D(Policy + @"\Windows\DeliveryOptimization", "DODownloadMode", 0)])
            { Preset = Preset.Recommended },
        new("startup-delay", Background, "No startup app delay",
            "Startup apps launch right after sign-in instead of being held back.",
            [D(Cv + @"\Explorer\Serialize", "StartupDelayInMSec", 0)])
            { Preset = Preset.Max },
        new("background-apps", Background, "Block Store apps in the background",
            "Store apps run only while they are open.",
            [D(Policy + @"\Windows\AppPrivacy", "LetAppsRunInBackground", 2)])
            { Preset = Preset.Max, Tradeoff = "Notifications from closed Store apps stop, including alarms and mail." },
        new("fast-startup", Background, "Turn off Fast Startup",
            "Shutting down becomes a real shutdown, which fixes many odd driver problems.",
            [D(Control + @"\Session Manager\Power", "HiberbootEnabled", 0, 1)])
            { Tradeoff = "Slightly slower cold boot." },
        new("search-index", Background, "Turn off search indexing",
            "Ends background indexing. Worth it on slow disks or weak CPUs.",
            [new ServiceOp("WSearch", "delayed-auto")])
            { Tradeoff = "File search gets much slower, and so does Outlook search." },
        new("sysmain", Background, "Turn off SysMain",
            "Stops preloading apps into memory. Can help with constant disk use on hard drives.",
            [new ServiceOp("SysMain", "auto")])
            { Tradeoff = "Apps may open slower. Rarely helps on an SSD." },
        new("print-spooler", Background, "Turn off the print spooler",
            "One less service if you never print.", [new ServiceOp("Spooler", "auto")])
            { Tradeoff = "Printing stops working, including Print to PDF." },
        new("offline-maps", Background, "Turn off the offline maps service",
            "Stops update checks for maps that hardly anyone downloads.", [new ServiceOp("MapsBroker", "delayed-auto")])
            { Preset = Preset.Recommended },
        new("fast-shutdown", Background, "Faster shutdown",
            "Closes hung apps and services after 2 seconds instead of 5 or more.",
            [S(@"HKCU\Control Panel\Desktop", "AutoEndTasks", "1"), S(@"HKCU\Control Panel\Desktop", "WaitToKillAppTimeout", "2000"),
             S(@"HKCU\Control Panel\Desktop", "HungAppTimeout", "2000"), S(Control, "WaitToKillServiceTimeout", "2000", "5000")])
            { Needs = Needs.Reboot, Tradeoff = "Apps close without asking, so unsaved work is lost if you forget to save." },
        new("hibernation", Background, "Turn off hibernation",
            "Deletes the hibernation file, which frees several gigabytes on the system drive.", [new HibernationOp()])
            { Tradeoff = "No hibernate or Fast Startup. A laptop that runs empty while asleep loses open work." },
        new("driver-updates", Background, "No drivers from Windows Update",
            "Stops Windows from replacing the GPU driver you installed.",
            [D(Policy + @"\Windows\WindowsUpdate", "ExcludeWUDriversInQualityUpdate", 1)])
            { Tradeoff = "You have to update all drivers yourself." },

        // Look
        new("transparency", Look, "Turn off transparency",
            "Solid taskbar and menus. Saves some GPU work.",
            [D(Cv + @"\Themes\Personalize", "EnableTransparency", 0, 1)])
            { Preset = Preset.Max },
        new("animations", Look, "Turn off window animations",
            "Windows and menus appear at once instead of sliding in.",
            [S(@"HKCU\Control Panel\Desktop\WindowMetrics", "MinAnimate", "0", "1"), D(Advanced, "TaskbarAnimations", 0, 1),
             S(@"HKCU\Control Panel\Desktop", "MenuShowDelay", "0", "400")])
            { Preset = Preset.Max, Needs = Needs.SignOut },
        new("dark-mode", Look, "Dark mode", "Dark theme for Windows and apps.",
            [D(Cv + @"\Themes\Personalize", "AppsUseLightTheme", 0, 1), D(Cv + @"\Themes\Personalize", "SystemUsesLightTheme", 0, 1)])
            { Needs = Needs.Explorer },
        new("classic-menu", Look, "Classic right-click menu",
            "The full Windows 10 menu, without \"Show more options\".",
            [S(@"HKCU\Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32", "", ""),
             // Also needed by many PCs since the November 2026 update (KB5132061).
             S(@"HKCU\Software\Classes\CLSID\{51668040-5e31-4023-bbe3-149163bd80f1}\InprocServer32", "", "")])
            { MinBuild = 22000, Needs = Needs.Explorer, Tradeoff = "Not supported by Microsoft, so an update can break it." },
        new("taskbar-left", Look, "Start button on the left", "Aligns the taskbar to the left, like Windows 10.",
            [D(Advanced, "TaskbarAl", 0, 1)]) { MinBuild = 22000 },
        new("task-view", Look, "Hide the Task View button", "Win+Tab still works.",
            [D(Advanced, "ShowTaskViewButton", 0, 1)]) { Needs = Needs.Explorer },
        new("search-box", Look, "Hide the taskbar search box", "Open Start and type to search instead.",
            [D(Cv + @"\Search", "SearchboxTaskbarMode", 0, 1)]) { Needs = Needs.Explorer },
        new("end-task", Look, "End Task in the taskbar menu", "Right-click a frozen app on the taskbar to kill it.",
            [D(Advanced + @"\TaskbarDeveloperSettings", "TaskbarEndTask", 1)]) { MinBuild = 22631 },
        new("file-extensions", Look, "Show file extensions", "See the difference between photo.jpg and photo.jpg.exe.",
            [D(Advanced, "HideFileExt", 0, 1)]) { Needs = Needs.Explorer },
        new("hidden-files", Look, "Show hidden files", "Shows hidden files and folders in Explorer.",
            [D(Advanced, "Hidden", 1, 2)]) { Needs = Needs.Explorer },
        new("this-pc", Look, "Open Explorer to This PC", "Start at your drives instead of Home.",
            [D(Advanced, "LaunchTo", 1)]),
        new("clock-seconds", Look, "Show seconds in the clock", "Adds seconds to the taskbar clock.",
            [D(Advanced, "ShowSecondsInSystemClock", 1)]) { Needs = Needs.Explorer, Tradeoff = "Uses slightly more power." },
        new("never-combine", Look, "Don't combine taskbar buttons", "Every window gets its own labeled button.",
            [D(Advanced, "TaskbarGlomLevel", 2, 0)]) { Needs = Needs.Explorer },
        new("snap-flyout", Look, "Turn off the snap layout pop-up", "No layout menu when you point at the maximize button. Dragging to an edge still works.",
            [D(Advanced, "EnableSnapAssistFlyout", 0, 1)]) { MinBuild = 22000, Needs = Needs.Explorer },
        new("snap-suggest", Look, "No suggestions when you snap a window", "Snapping one window no longer offers others for the free space.",
            [D(Advanced, "SnapAssist", 0, 1)]) { Needs = Needs.Explorer },
        new("compact-view", Look, "Compact view in Explorer", "Less space between files, like Windows 10.",
            [D(Advanced, "UseCompactMode", 1, 0)]) { MinBuild = 22000 },
        new("full-path", Look, "Full path in the Explorer title", "Shows the whole folder path in the title.",
            [D(Cv + @"\Explorer\CabinetState", "FullPath", 1, 0)]) { Needs = Needs.Explorer },
        new("recent-files", Look, "Hide recent files and folders", "Explorer stops listing what you opened lately.",
            [D(Cv + @"\Explorer", "ShowRecent", 0, 1), D(Cv + @"\Explorer", "ShowFrequent", 0, 1)]),
        new("gallery", Look, "Remove Gallery from Explorer", "Takes Gallery out of the sidebar. Your photos stay where they are.",
            [D(@"HKCU\Software\Classes\CLSID\{e88865ea-0e1c-4e20-9aa6-edcd0212c87c}", "System.IsPinnedToNameSpaceTree", 0)])
            { MinBuild = 22631, Needs = Needs.Explorer },
        new("shortcut-suffix", Look, "No \"- Shortcut\" in new shortcut names", "New shortcuts keep the original name.",
            [S(Cv + @"\Explorer\NamingTemplates", "ShortcutNameTemplate", "%s.lnk")]) { Needs = Needs.Explorer },
        new("wallpaper-quality", Look, "Full quality wallpaper", "Windows no longer compresses JPEG wallpapers. Set your wallpaper again afterwards.",
            [D(@"HKCU\Control Panel\Desktop", "JPEGImportQuality", 100)]),
        new("login-blur", Look, "No blur on the sign-in screen", "Keeps the background picture sharp.",
            [D(Policy + @"\Windows\System", "DisableAcrylicBackgroundOnLogon", 1)]),
        new("startup-sound", Look, "No startup sound", "Your PC starts silently.",
            [D(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Authentication\LogonUI\BootAnimation", "DisableStartupSound", 1, 0),
             D(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\EditionOverrides", "UserSetting_DisableStartupSound", 1)])
            { MinBuild = 22000 },
        new("verbose-status", Look, "Detailed startup and shutdown messages", "Shows what Windows is waiting for instead of only \"Please wait\".",
            [D(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "VerboseStatus", 1)]),
        new("crash-details", Look, "Technical details on crash screens", "Shows the error parameters, which help when you look up a crash.",
            [D(Control + @"\CrashControl", "DisplayParameters", 1)]) { Needs = Needs.Reboot },
    ];
}
