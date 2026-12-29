using static CoreTune.Core.Category;

namespace CoreTune.Core;

/// <summary>
/// Every tweak. Only settings with a real, explainable effect belong here: no "RAM optimisers",
/// nothing that disables updates, Defender or CPU security mitigations. If something only helps some PCs, say so.
/// </summary>
public static class Catalog
{
    const string Cv = @"HKCU\Software\Microsoft\Windows\CurrentVersion";
    const string Advanced = Cv + @"\Explorer\Advanced";
    const string Policy = @"HKLM\SOFTWARE\Policies\Microsoft";
    const string Control = @"HKLM\SYSTEM\CurrentControlSet\Control";

    static RegistryOp D(string path, string name, int value, int? def = null) =>
        new(path, name, RegValue.Dword(value), def is { } d ? RegValue.Dword(d) : null);
    static ServiceOp[] Services(params string[] onDemand) => onDemand.Select(s => new ServiceOp(s, "demand")).ToArray();
    static DeviceOp Adapter(string name, string value) =>
        new("Network adapter", Devices.NetworkAdapters, name, RegValue.Text(value)) { MustExist = true };
    static Tweak ForGpu(Gpu gpu, string id, string name, string description, params Op[] ops) =>
        new(id, Graphics, name, description, ops) { Gpu = gpu, InPack = true };
    static RegistryOp S(string path, string name, string value, string? def = null) =>
        new(path, name, RegValue.Text(value), def is null ? null : RegValue.Text(def));

    public static IReadOnlyList<Tweak> All { get; } =
    [
        // Gaming
        new("ultimate-power", Gaming, "Ultimate Performance power plan",
            "Keeps the CPU at high clocks and stops it parking cores, which cuts latency spikes.", [new PowerPlanOp()])
            { Preset = Preset.Recommended, Cost = Cost.Battery, Tradeoff = "More power and heat. Drains laptop batteries." },
        new("game-mode", Gaming, "Game Mode",
            "Gives the game priority and holds back Windows Update while you play.",
            [D(@"HKCU\Software\Microsoft\GameBar", "AutoGameModeEnabled", 1), D(@"HKCU\Software\Microsoft\GameBar", "AllowAutoGameMode", 1)])
            { Preset = Preset.Recommended },
        new("game-dvr", Gaming, "Turn off background recording",
            "Stops Game Bar from constantly recording your gameplay, which costs GPU time.",
            [D(@"HKCU\System\GameConfigStore", "GameDVR_Enabled", 0, 1), D(Cv + @"\GameDVR", "AppCaptureEnabled", 0, 1),
             D(Policy + @"\Windows\GameDVR", "AllowGameDVR", 0)])
            { Preset = Preset.Recommended, Needs = Needs.SignOut, Cost = Cost.Feature, Tradeoff = "Game Bar clips stop working. OBS and GPU recorders are not affected." },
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
            { Preset = Preset.Max, Needs = Needs.Reboot, Cost = Cost.Battery, Tradeoff = "Shorter battery life on laptops." },
        new("memory-integrity", Gaming, "Turn off Memory Integrity",
            "Removes virtualization overhead, which can help games that are limited by the CPU. In no preset, because it turns off a Windows security feature.",
            [D(Control + @"\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity", "Enabled", 0, 1)])
            { Needs = Needs.Reboot, Cost = Cost.Security, Tradeoff = "Less protection against malicious drivers and malware that hides in Windows. Some anti-cheats require it on." },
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
            { Cost = Cost.Small, Tradeoff = "Slower Alt+Tab. Many games run just as well with it on." },
        new("mpo", Gaming, "Turn off multiplane overlay",
            "A fix for flickering, black flashes or stutter on some GPUs, mostly with several screens.",
            [D(@"HKLM\SOFTWARE\Microsoft\Windows\Dwm", "OverlayTestMode", 5), D(Control + @"\GraphicsDrivers", "DisableOverlays", 1)])
            { Needs = Needs.Reboot, Cost = Cost.Small, Tradeoff = "Can add latency in windowed games. Use it only if you have the problem. Not every Windows build obeys it." },
        new("global-timer", Gaming, "System-wide timer resolution",
            "One program's precise timer applies to all programs again, like before Windows 10 2004.",
            [D(Control + @"\Session Manager\kernel", "GlobalTimerResolutionRequests", 1)])
            { MinBuild = 22000, Needs = Needs.Reboot, Cost = Cost.Battery, Tradeoff = "Uses more power. Most games see no difference." },
        new("usb-suspend", Gaming, "USB devices stay awake",
            "Windows no longer puts idle USB devices to sleep, which can make a mouse, headset or controller cut out.",
            [new PowerSettingOp("USB selective suspend = Off", "2a737441-1930-4402-8d77-b2bebba308a3", "48e6b7a6-50f5-4782-a5d4-53bb8f07e226", 0, 1, 1)])
            { Preset = Preset.Max, Cost = Cost.Battery, Tradeoff = "Shorter battery life." },
        new("pcie-power", Gaming, "PCI Express power saving off",
            "The connection to the graphics card and SSD stays at full speed.",
            [new PowerSettingOp("PCI Express link power saving = Off", "501a4d13-42af-4429-9fd1-a8218c268e20", "ee12f906-d277-404b-b6da-e5fa1a576df5", 0, 1, 2)])
            { Preset = Preset.Max, Cost = Cost.Battery, Tradeoff = "Shorter battery life." },

        // Graphics
        ForGpu(Gpu.Nvidia, "nv-power", "Prefer maximum performance",
            "Holds the card at high clocks in games, so it doesn't slow down in light scenes and stutter back up.",
            new NvidiaOp(0x1057EB71, "Power management mode", 1, "Prefer maximum performance"))
            with { Cost = Cost.Battery, Tradeoff = "More power and heat while a game runs." },
        ForGpu(Gpu.Nvidia, "nv-latency", "Low latency mode",
            "Queues one frame instead of several, so what you see is closer to what you just did.",
            new NvidiaOp(0x007BA09E, "Maximum pre-rendered frames", 1, "1"))
            with { Cost = Cost.Small, Tradeoff = "Can cost a little FPS when the CPU is the limit. Games with Reflex already do this better." },
        ForGpu(Gpu.Nvidia, "nv-texture", "Texture filtering for speed",
            "The driver spends less work on smoothing textures.",
            new NvidiaOp(0x00CE2691, "Texture filtering quality", 20, "High performance"),
            new NvidiaOp(0x00E73211, "Anisotropic sample optimization", 1, "On"))
            with { Cost = Cost.Small, Tradeoff = "Slightly less sharp ground and walls in the distance." },
        ForGpu(Gpu.Nvidia, "nv-cache", "Unlimited shader cache",
            "Keeps compiled shaders instead of throwing old ones away, so games compile and stutter less often.",
            new NvidiaOp(0x00AC8497, "Shader cache size", 0xffffffff, "Unlimited"))
            with { Cost = Cost.Small, Tradeoff = "Can grow to many gigabytes on the system drive." },
        ForGpu(Gpu.Nvidia, "nv-telemetry", "Turn off NVIDIA telemetry",
            "Opts out of usage reports and stops the old telemetry service if your driver still has it.",
            D(@"HKLM\SOFTWARE\NVIDIA Corporation\NvControlPanel2\Client", "OptInOrOutPreference", 0),
            new ServiceOp("NvTelemetryContainer", "auto")),
        ForGpu(Gpu.Nvidia, "nv-pstate", "Lock the highest clocks all the time",
            "Never lets the card drop to a lower power state, not even on the desktop.",
            new DeviceOp("NVIDIA card", h => Devices.GpuKeys(h, Gpu.Nvidia), "DisableDynamicPstate", RegValue.Dword(1)))
            with { InPack = false, Needs = Needs.Reboot, Cost = Cost.Battery, Tradeoff = "Much higher idle power and heat. Not documented by NVIDIA, and some cards ignore it." },
        ForGpu(Gpu.Amd, "amd-ulps", "Turn off ultra low power state",
            "Stops the card from going into deep sleep. Fixes slow wake-ups, black screens and unstable overclocks.",
            new DeviceOp("AMD card", h => Devices.GpuKeys(h, Gpu.Amd), "EnableUlps", RegValue.Dword(0)) { MustExist = true, Default = RegValue.Dword(1) })
            with { Needs = Needs.Reboot, Cost = Cost.Battery, Tradeoff = "Slightly higher idle power." },
        ForGpu(Gpu.Amd, "amd-texture", "Texture filtering for speed",
            "The driver spends less work on smoothing textures.",
            new DeviceOp("AMD card settings", Devices.RadeonSettingKeys, "TFQ", RegValue.Binary([0x32, 0])) { Default = RegValue.Binary([0x31, 0]) })
            with { Needs = Needs.Reboot, Cost = Cost.Small, Tradeoff = "Slightly less sharp ground and walls in the distance." },
        ForGpu(Gpu.Amd, "amd-cache", "Shader cache always on",
            "Keeps compiled shaders for every game, not only the ones AMD picked, so games stutter less often.",
            new DeviceOp("AMD card settings", Devices.RadeonSettingKeys, "ShaderCache", RegValue.Binary([0x32, 0])) { Default = RegValue.Binary([0x31, 0]) })
            with { Needs = Needs.Reboot },
        ForGpu(Gpu.Amd, "amd-telemetry", "Turn off AMD's User Experience Program",
            "Stops the program that collects and uploads usage data.",
            new ServiceOp("AUEPLauncher", "auto"), new ScheduledTaskOp(@"\StartAUEP")),
        ForGpu(Gpu.Intel, "intel-power", "Maximum performance for Intel graphics",
            "Lets built-in Intel graphics run at full speed in the active power plan.",
            new PowerSettingOp("Intel graphics = Maximum performance", "44f3beca-a7c0-460e-9df2-bb8b99e0cba6", "3619c3f2-afb2-4afc-b0e9-e7fef372de36", 2, 1, 1))
            with { Cost = Cost.Battery, Tradeoff = "Shorter battery life. Intel's own app can set it back." },
        ForGpu(Gpu.Intel, "intel-dimming", "Turn off adaptive dimming",
            "Stops the laptop screen from changing brightness and contrast with what is on it.",
            new DeviceOp("Intel graphics", h => Devices.GpuKeys(h, Gpu.Intel), "FeatureTestControl", RegValue.Dword(0)) { Bits = 0x10, MustExist = true })
            with { Needs = Needs.Reboot, Cost = Cost.Battery, Tradeoff = "Slightly shorter battery life." },
        ForGpu(Gpu.Intel, "intel-telemetry", "Turn off Intel's Computing Improvement Program",
            "Stops the services that collect usage data. They are also known for using CPU in the background.",
            new ServiceOp("ESRV_SVC_QUEENCREEK", "auto"), new ServiceOp("USER_ESRV_SVC_QUEENCREEK", "demand"),
            new ServiceOp("SystemUsageReportSvc_QUEENCREEK", "auto")),

        // Network
        new("net-sleep", Network, "Keep network adapters awake",
            "Windows no longer turns off Wi-Fi or Ethernet to save power, which can cause drops and lag spikes.",
            [new DeviceOp("Network adapter", Devices.NetworkAdapters, "PnPCapabilities", RegValue.Dword(24)),
             Adapter("*SelectiveSuspend", "0"), Adapter("*DeviceSleepOnDisconnect", "0")])
            { Preset = Preset.Max, Needs = Needs.Reboot, Cost = Cost.Battery, Tradeoff = "Shorter battery life. The PC can't be woken over the network." },
        new("net-wifi-power", Network, "Wi-Fi at full power",
            "The Wi-Fi card stays at full power in the active power plan. Changes most on battery, because it is usually like this when plugged in.",
            [new PowerSettingOp("Wireless adapter = Maximum performance", "19cbb8fa-5279-450e-9fac-8a3d5fedd0c1", "12bbebe6-58d6-4636-95bb-3217ef867c1a", 0, 0, 2)])
            { Preset = Preset.Max, Cost = Cost.Battery, Tradeoff = "Shorter battery life." },
        new("net-wifi-driver", Network, "Wi-Fi driver power saving off",
            "Keeps all antennas listening and delivers packets right away instead of in batches.",
            [Adapter("MIMOPowerSaveMode", "3"), Adapter("uAPSDSupport", "0"), Adapter("*PacketCoalescing", "0")])
            { Preset = Preset.Max, Needs = Needs.Reboot, Cost = Cost.Battery, Tradeoff = "Shorter battery life. Which settings exist depends on your Wi-Fi card." },
        new("net-roaming", Network, "Stop looking for other access points",
            "The Wi-Fi card stays on its current access point instead of scanning for a better one, which can cause ping spikes.",
            [Adapter("RoamAggressiveness", "0")])
            { Needs = Needs.Reboot, Cost = Cost.Small, Tradeoff = "Bad if you walk around: it holds on to a weak signal. Intel cards only." },
        new("net-eee", Network, "Ethernet power saving off",
            "Turns off Energy Efficient Ethernet and Green Ethernet, a known cause of short drops on some routers.",
            [Adapter("*EEE", "0"), Adapter("EnableGreenEthernet", "0"), Adapter("EEELinkAdvertisement", "0")])
            { Preset = Preset.Max, Needs = Needs.Reboot },
        new("net-throttling", Network, "No network throttling during sound and video",
            "Windows limits network traffic while something plays. This lifts the limit.",
            [D(@"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", "NetworkThrottlingIndex", -1, 10)])
            { Preset = Preset.Max, Needs = Needs.Reboot },
        new("net-interrupts", Network, "Handle every packet at once",
            "The adapter stops grouping packets before it tells the CPU, which saves a fraction of a millisecond.",
            [Adapter("*InterruptModeration", "0")])
            { Needs = Needs.Reboot, Cost = Cost.Small, Tradeoff = "More CPU work. Fast downloads can lower your FPS on a weak CPU." },
        new("net-offload", Network, "Don't bundle traffic in the adapter",
            "The adapter passes data on as it comes instead of collecting bigger pieces first.",
            [Adapter("*LsoV2IPv4", "0"), Adapter("*LsoV2IPv6", "0"), Adapter("*RscIPv4", "0"), Adapter("*RscIPv6", "0")])
            { Needs = Needs.Reboot, Cost = Cost.Small, Tradeoff = "More CPU work during fast downloads and uploads. The gain is tiny on a modern PC." },
        new("net-nagle", Network, "Send small TCP packets right away",
            "Windows stops waiting to bundle small packets and confirmations.",
            [new DeviceOp("Network connection", Devices.Connections, "TcpAckFrequency", RegValue.Dword(1)),
             new DeviceOp("Network connection", Devices.Connections, "TCPNoDelay", RegValue.Dword(1))])
            { Needs = Needs.Reboot, Cost = Cost.Small, Tradeoff = "Only helps games that use TCP, such as some MMOs. Most shooters use UDP and won't notice." },

        // Processes
        new("proc-group", Processes, "Group Windows services together",
            "Services share processes like they did before Windows 10 1703. This is the big one: often dozens fewer processes and some memory back.",
            [D(Control, "SvcHostSplitThresholdInKB", int.MaxValue, 0x380000)])
            { Preset = Preset.Max, Needs = Needs.Reboot, Cost = Cost.Small, Tradeoff = "If one service crashes, the others in its group stop too." },
        new("proc-reserve", Processes, "Reserve less CPU for background work",
            "Games and sound that use the Windows multimedia scheduler get 90% of the CPU instead of 80%.",
            [D(@"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", "SystemResponsiveness", 10, 20)])
            { Preset = Preset.Max, Needs = Needs.Reboot },
        new("proc-rare", Processes, "Turn off services almost nobody uses",
            "Fax, shop demo mode, Insider builds, Wallet and repairing shortcuts to moved files.",
            [.. Services("Fax", "RetailDemo", "wisvc", "WalletService"), new ServiceOp("TrkWks", "auto")])
            { Preset = Preset.Max, Cost = Cost.Feature, Tradeoff = "You can't join the Windows Insider Program until you turn it off again." },
        new("proc-xbox", Processes, "Turn off Xbox services", "Fewer services if you only play on Steam, Epic or similar.",
            Services("XblAuthManager", "XblGameSave", "XboxNetApiSvc", "XboxGipSvc"))
            { Cost = Cost.Feature, Tradeoff = "Breaks Game Pass, Xbox sign-in, cloud saves and some Xbox accessories." },
        new("proc-bluetooth", Processes, "Turn off Bluetooth", "Fewer services if you have no Bluetooth devices.",
            Services("bthserv", "BTAGService", "BthAvctpSvc"))
            { Needs = Needs.Reboot, Cost = Cost.Feature, Tradeoff = "Bluetooth headsets, controllers, mice and keyboards stop working." },
        new("proc-smartcard", Processes, "Turn off smart card services", "Fewer services if you never sign in with a card.",
            Services("SCardSvr", "ScDeviceEnum", "SCPolicySvc"))
            { Cost = Cost.Feature, Tradeoff = "Smart cards and some security keys and ID card readers stop working." },
        new("proc-sensors", Processes, "Turn off sensor services", "Fewer services on a desktop PC.",
            Services("SensrSvc", "SensorService", "SensorDataService"))
            { Cost = Cost.Feature, Tradeoff = "No automatic rotation or brightness on laptops and tablets." },

        // Privacy
        new("telemetry", Privacy, "Minimum diagnostic data",
            "Sets diagnostic data to the lowest level your edition allows and turns off the service that sends it.",
            [D(Policy + @"\Windows\DataCollection", "AllowTelemetry", 0), new ServiceOp("DiagTrack", "auto"),
             new ServiceOp("dmwappushservice", "demand")])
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
        new("search-history", Privacy, "No search history on this device",
            "Windows search stops remembering what you looked for.",
            [D(Cv + @"\SearchSettings", "IsDeviceSearchHistoryEnabled", 0, 1)])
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
            { Cost = Cost.Feature, Tradeoff = "Voice typing with Win+H stops working." },
        new("app-tracking", Privacy, "Don't track app launches", "Windows stops counting which apps you start.",
            [D(Advanced, "Start_TrackProgs", 0, 1)])
            { Cost = Cost.Feature, Tradeoff = "Start can no longer show your most used apps." },
        new("location", Privacy, "Turn off location", "No app or website can ask Windows where you are.",
            [S(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\location", "Value", "Deny", "Allow")])
            { Cost = Cost.Feature, Tradeoff = "Breaks Find my device, automatic time zone and local weather." },
        new("error-reporting", Privacy, "Turn off error reporting", "Crash details stay on your PC.",
            [D(@"HKLM\SOFTWARE\Microsoft\Windows\Windows Error Reporting", "Disabled", 1)])
            { Cost = Cost.Small, Tradeoff = "Crashes leave less information to troubleshoot with." },
        new("edge-extras", Privacy, "Quieter Edge",
            "Turns off the sidebar, shopping pop-ups, tips and ad personalization in Edge.",
            [D(Policy + @"\Edge", "HubsSidebarEnabled", 0), D(Policy + @"\Edge", "EdgeShoppingAssistantEnabled", 0),
             D(Policy + @"\Edge", "ShowRecommendationsEnabled", 0), D(Policy + @"\Edge", "PersonalizationReportingEnabled", 0)])
            { Cost = Cost.Small, Tradeoff = "Edge says it is managed by your organization." },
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
            { Preset = Preset.Recommended, Cost = Cost.Small, Tradeoff = "Edge says it is managed by your organization." },
        new("delivery-opt", Network, "Don't share updates with other PCs",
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
            { Preset = Preset.Max, Cost = Cost.Feature, Tradeoff = "Notifications from closed Store apps stop, including alarms and mail." },
        new("fast-startup", Background, "Turn off Fast Startup",
            "Shutting down becomes a real shutdown, which fixes many odd driver problems.",
            [D(Control + @"\Session Manager\Power", "HiberbootEnabled", 0, 1)])
            { Cost = Cost.Small, Tradeoff = "Slightly slower cold boot." },
        new("search-index", Processes, "Turn off search indexing",
            "Ends background indexing. Worth it on slow disks or weak CPUs.",
            [new ServiceOp("WSearch", "delayed-auto")])
            { Cost = Cost.Small, Tradeoff = "File search gets much slower, and so does Outlook search." },
        new("sysmain", Processes, "Turn off SysMain",
            "Stops preloading apps into memory. Can help with constant disk use on hard drives.",
            [new ServiceOp("SysMain", "auto")])
            { Cost = Cost.Small, Tradeoff = "Apps may open slower. Rarely helps on an SSD." },
        new("print-spooler", Processes, "Turn off the print spooler",
            "One less service if you never print.", [new ServiceOp("Spooler", "auto")])
            { Cost = Cost.Feature, Tradeoff = "Printing stops working, including Print to PDF." },
        new("offline-maps", Processes, "Turn off the offline maps service",
            "Stops update checks for maps that hardly anyone downloads.", [new ServiceOp("MapsBroker", "delayed-auto")])
            { Preset = Preset.Recommended },
        new("fast-shutdown", Background, "Faster shutdown",
            "Closes hung apps and services after 2 seconds instead of 5 or more.",
            [S(@"HKCU\Control Panel\Desktop", "AutoEndTasks", "1"), S(@"HKCU\Control Panel\Desktop", "WaitToKillAppTimeout", "2000"),
             S(@"HKCU\Control Panel\Desktop", "HungAppTimeout", "2000"), S(Control, "WaitToKillServiceTimeout", "2000", "5000")])
            { Needs = Needs.Reboot, Cost = Cost.Feature, Tradeoff = "Apps close without asking, so unsaved work is lost if you forget to save." },
        new("hibernation", Background, "Turn off hibernation",
            "Deletes the hibernation file, which frees several gigabytes on the system drive.", [new HibernationOp()])
            { Cost = Cost.Feature, Tradeoff = "No hibernate or Fast Startup. A laptop that runs empty while asleep loses open work." },
        new("maintenance", Background, "Turn off automatic maintenance",
            "Stops the daily scans and clean-ups that can start while the PC is idle.",
            [D(@"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Schedule\Maintenance", "MaintenanceDisabled", 1)])
            { Cost = Cost.Feature, Tradeoff = "Drives are no longer optimized on schedule, so run Optimize Drives yourself now and then." },
        new("driver-updates", Background, "No drivers from Windows Update",
            "Stops Windows from replacing the GPU driver you installed.",
            [D(Policy + @"\Windows\WindowsUpdate", "ExcludeWUDriversInQualityUpdate", 1)])
            { Cost = Cost.Feature, Tradeoff = "You have to update all drivers yourself." },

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
            { MinBuild = 22000, Needs = Needs.Explorer, Cost = Cost.Small, Tradeoff = "Not supported by Microsoft, so an update can break it." },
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
            [D(Advanced, "ShowSecondsInSystemClock", 1)]) { Needs = Needs.Explorer, Cost = Cost.Small, Tradeoff = "Uses slightly more power." },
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
