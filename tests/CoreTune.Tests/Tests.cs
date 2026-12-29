using Xunit;
using Microsoft.Win32;
using CoreTune.Core;

namespace CoreTune.Tests;

public sealed class EngineTests : IDisposable
{
    readonly FakeHost _host = new();
    readonly string _dir = Directory.CreateTempSubdirectory("coretune").FullName;
    string UndoFile => Path.Combine(_dir, "undo.json");
    Engine NewEngine() => new(_host, new UndoStore(UndoFile));
    static Tweak T(string id) => Catalog.All.Single(t => t.Id == id);
    public void Dispose() { _host.Dispose(); Directory.Delete(_dir, true); }

    public static TheoryData<string> Ids => [.. Catalog.All.Select(t => t.Id)];

    [Theory, MemberData(nameof(Ids))]
    public void Every_tweak_applies_and_undoes_exactly(string id)
    {
        var t = T(id);
        var before = t.Ops.Select(o => o.Capture(_host)).ToList();
        Assert.Equal(Status.Off, NewEngine().GetStatus(t));
        NewEngine().Apply(t);
        Assert.Equal(Status.On, NewEngine().GetStatus(t));
        NewEngine().Revert(t); // A new engine each time, so this also covers saving to disk.
        Assert.Equal(before, t.Ops.Select(o => o.Capture(_host)));
        Assert.False(NewEngine().HasUndo(t));
    }

    [Theory, MemberData(nameof(Ids))]
    public void Every_tweak_can_be_turned_off_without_a_record(string id)
    {
        foreach (var op in T(id).Ops) op.Apply(_host);
        NewEngine().Revert(T(id));
        Assert.Equal(Status.Off, NewEngine().GetStatus(T(id)));
    }

    [Fact]
    public void Undo_restores_custom_values_with_their_type()
    {
        const string mouse = @"HKCU\Control Panel\Mouse";
        _host.Registry.Set(mouse, "MouseSpeed", new(RegistryValueKind.ExpandString, "2"));
        _host.Registry.Set(FakeHost.ServiceKey("DiagTrack"), "Start", RegValue.Dword(3));
        var e = NewEngine();
        foreach (var id in new[] { "mouse-accel", "telemetry" }) { e.Apply(T(id)); e.Revert(T(id)); }
        Assert.Equal(new(RegistryValueKind.ExpandString, "2"), _host.Registry.Get(mouse, "MouseSpeed"));
        Assert.Equal("3", _host.Registry.Get(FakeHost.ServiceKey("DiagTrack"), "Start")!.Data);
    }

    [Fact]
    public void Reapplying_after_an_outside_change_keeps_the_first_record()
    {
        const string key = @"HKCU\Control Panel\Mouse";
        _host.Registry.Set(key, "MouseSpeed", RegValue.Text("2"));
        var e = NewEngine();
        e.Apply(T("mouse-accel"));
        _host.Registry.Set(key, "MouseSpeed", RegValue.Text("1"));
        e.Apply(T("mouse-accel"));
        e.Revert(T("mouse-accel"));
        Assert.Equal("2", _host.Registry.Get(key, "MouseSpeed")!.Data);
    }

    [Fact]
    public void A_failed_step_rolls_back_the_ones_before_it()
    {
        var t = new Tweak("x", Category.Gaming, "", "", [new RegistryOp(@"HKCU\A\B", "v", RegValue.Dword(1)), new FailingOp()]);
        Assert.Throws<InvalidOperationException>(() => NewEngine().Apply(t));
        Assert.Null(_host.Registry.Get(@"HKCU\A\B", "v"));
        Assert.False(NewEngine().HasUndo(t));
    }

    sealed class FailingOp : Op
    {
        public override string Target => "fail";
        public override string Change => "";
        public override bool IsApplied(IHost h) => false;
        public override string Capture(IHost h) => "";
        public override void Apply(IHost h) => throw new InvalidOperationException("no");
        public override void Restore(IHost h, string? c) { }
    }

    [Fact]
    public void A_failed_undo_keeps_the_record()
    {
        var e = NewEngine();
        e.Apply(T("telemetry"));
        _host.FailTools.Add("sc");
        Assert.Throws<InvalidOperationException>(() => e.Revert(T("telemetry")));
        Assert.True(NewEngine().HasUndo(T("telemetry")));
        _host.FailTools.Clear();
        NewEngine().Revert(T("telemetry"));
        Assert.Equal("2", _host.Registry.Get(FakeHost.ServiceKey("DiagTrack"), "Start")!.Data);
    }

    [Fact]
    public void List_values_keep_their_other_entries()
    {
        const string key = @"HKCU\Software\Microsoft\DirectX\UserGpuPreferences", name = "DirectXUserGlobalSettings";
        _host.Registry.Set(key, name, RegValue.Text("VRROptimizeEnable=0;SwapEffectUpgradeEnable=0;"));
        var e = NewEngine();
        e.Apply(T("windowed-opt"));
        Assert.Equal("VRROptimizeEnable=0;SwapEffectUpgradeEnable=1;", _host.Registry.Get(key, name)!.Data);
        e.Revert(T("windowed-opt"));
        Assert.Equal("VRROptimizeEnable=0;SwapEffectUpgradeEnable=0;", _host.Registry.Get(key, name)!.Data);
    }

    [Fact]
    public void Tweaks_that_share_a_list_value_undo_separately()
    {
        const string key = @"HKCU\Software\Microsoft\DirectX\UserGpuPreferences", name = "DirectXUserGlobalSettings";
        var e = NewEngine();
        e.Apply(T("windowed-opt"));
        e.Apply(T("vrr-windowed"));
        e.Revert(T("windowed-opt"));
        Assert.Equal("VRROptimizeEnable=1;", _host.Registry.Get(key, name)!.Data);
        e.Revert(T("vrr-windowed"));
        Assert.Null(_host.Registry.Get(key, name));
    }

    [Fact]
    public void Gpu_packs_only_touch_their_own_card()
    {
        var e = NewEngine();
        foreach (var t in Catalog.All.Where(t => t.Gpu == Gpu.Amd)) e.Apply(t);
        Assert.Empty(_host.Nvidia.Chosen);
        Assert.Equal("512", _host.Registry.Get(Devices.Displays + @"\0002", "FeatureTestControl")!.Data);
        Assert.Null(_host.Registry.Get(Devices.Displays + @"\0000", "EnableUlps"));
        Assert.Null(_host.Registry.Get(Devices.Displays + @"\0000", "ShaderCache"));
    }

    [Fact]
    public void Tweaks_for_a_missing_card_are_unavailable()
    {
        _host.Nvidia.Available = false;
        _host.Registry.Set(Devices.Displays + @"\0000", "MatchingDeviceId", RegValue.Text("root\\basicdisplay"));
        Assert.Equal(Status.Unavailable, NewEngine().GetStatus(T("nv-power")));
        Assert.Equal(Status.Unavailable, NewEngine().GetStatus(T("nv-pstate")));
        Assert.DoesNotContain(Devices.InstalledGpus(_host), g => g.Gpu == Gpu.Nvidia);
    }

    [Fact]
    public void Bit_settings_keep_the_other_bits()
    {
        const string key = Devices.Displays + @"\0002";
        NewEngine().Apply(T("intel-dimming"));
        Assert.Equal("528", _host.Registry.Get(key, "FeatureTestControl")!.Data);
        NewEngine().Revert(T("intel-dimming"));
        Assert.Equal("512", _host.Registry.Get(key, "FeatureTestControl")!.Data);
    }

    [Fact]
    public void Network_drivers_only_get_values_they_offer()
    {
        _host.Registry.Delete(FakeHost.WiFi + @"\Ndi\Params\MIMOPowerSaveMode\enum", "3");
        NewEngine().Apply(T("net-wifi-driver"));
        Assert.Equal("2", _host.Registry.Get(FakeHost.WiFi, "MIMOPowerSaveMode")!.Data);
        Assert.Equal("0", _host.Registry.Get(FakeHost.WiFi, "uAPSDSupport")!.Data);
        Assert.Null(_host.Registry.Get(FakeHost.Ethernet, "uAPSDSupport"));
    }

    [Fact]
    public void Undo_skips_drivers_that_are_gone()
    {
        NewEngine().Apply(T("nv-pstate"));
        foreach (var n in _host.Registry.ValueNames(Devices.Displays + @"\0000")) _host.Registry.Delete(Devices.Displays + @"\0000", n);
        NewEngine().Revert(new Tweak("nv-pstate", Category.Graphics, "", "", [.. T("nv-pstate").Ops, .. T("mouse-accel").Ops]));
        Assert.False(_host.Registry.KeyExists(Devices.Displays + @"\0000"));
    }

    [Fact]
    public void Power_settings_go_back_in_the_plan_they_were_changed_in()
    {
        const string wifi = "12bbebe6-58d6-4636-95bb-3217ef867c1a";
        NewEngine().Apply(T("net-wifi-power"));
        Assert.Equal([0, 0], _host.Power[(FakeHost.Balanced, wifi)]);
        NewEngine().Apply(T("ultimate-power"));
        Assert.Equal(Status.Off, NewEngine().GetStatus(T("net-wifi-power")));
        NewEngine().Revert(T("net-wifi-power"));
        Assert.Equal([1, 2], _host.Power[(FakeHost.Balanced, wifi)]);
    }

    [Fact]
    public void Old_builds_and_missing_services_are_unavailable()
    {
        _host.Build = 19045;
        Assert.Equal(Status.Unavailable, NewEngine().GetStatus(T("classic-menu")));
        _host.Registry.Delete(FakeHost.ServiceKey("Spooler"), "Start");
        Assert.Equal(Status.Unavailable, NewEngine().GetStatus(T("print-spooler")));
    }

    [Fact]
    public void Unreadable_tasks_are_unavailable()
    {
        _host.BlankTaskOutput = true;
        Assert.Equal(Status.Unavailable, NewEngine().GetStatus(T("telemetry-tasks")));
    }

    [Fact]
    public void Undoing_the_classic_menu_removes_its_key()
    {
        var op = (RegistryOp)T("classic-menu").Ops[0];
        NewEngine().Apply(T("classic-menu"));
        NewEngine().Revert(T("classic-menu"));
        Assert.False(_host.Registry.KeyExists(op.Path));
    }

    [Fact]
    public void Deleting_never_removes_a_key_directly_under_the_hive()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Needs the Windows registry.");
        var top = $"CoreTuneTest_{Guid.NewGuid():N}";
        try
        {
            var registry = new WindowsRegistry();
            registry.Set($@"HKCU\{top}\Child", "v", RegValue.Dword(1));
            registry.Delete($@"HKCU\{top}\Child", "v");
            Assert.False(registry.KeyExists($@"HKCU\{top}\Child"));
            Assert.True(registry.KeyExists($@"HKCU\{top}"));
        }
        finally { Registry.CurrentUser.DeleteSubKeyTree(top, throwOnMissingSubKey: false); }
    }

    [Fact]
    public void Undo_history_from_Redline_is_taken_over_once()
    {
        void Write(string app, string id)
        {
            Directory.CreateDirectory(Path.Combine(_dir, app));
            File.WriteAllText(Path.Combine(_dir, app, "undo.json"), $"{{\"{id}\":{{}}}}");
        }
        Write("Redline", "old");
        Assert.Equal(["old"], UndoStore.Open(_dir).TweakIds);
        Write("CoreTune", "new");
        Write("Redline", "old");
        Assert.Equal(["new"], UndoStore.Open(_dir).TweakIds);
    }

    [Fact]
    public void A_damaged_undo_file_is_set_aside()
    {
        File.WriteAllText(UndoFile, "{oops");
        Assert.Empty(new UndoStore(UndoFile).TweakIds);
        Assert.True(File.Exists(UndoFile + ".damaged"));
    }

    [Fact]
    public void Catalog_is_consistent()
    {
        Assert.Equal(Catalog.All.Count, Catalog.All.DistinctBy(t => t.Id).Count());
        var targets = Catalog.All.SelectMany(t => t.Ops).Select(o => o.Target).ToList();
        Assert.Equal(targets.Count, targets.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void Every_downside_has_a_kind() =>
        Assert.All(Catalog.All, t => Assert.Equal(t.Tradeoff is null, t.Cost == Cost.None));

    [Fact]
    public void Presets_never_lower_security_and_spare_the_battery()
    {
        Assert.DoesNotContain(Catalog.All, t => t.Cost == Cost.Security && t.IsIn(Preset.Max, false));
        Assert.DoesNotContain(Catalog.All, t => t.Cost == Cost.Battery && t.IsIn(Preset.Max, true));
        Assert.True(T("ultimate-power").IsIn(Preset.Recommended, false));
        Assert.False(T("proc-xbox").IsIn(Preset.Max, false));
    }

    [Fact]
    public void Website_list_is_up_to_date()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "CoreTune.slnx"))) root = root.Parent;
        Assert.SkipWhen(root is null, "Not running inside the repository.");
        var saved = File.ReadAllText(Path.Combine(root.FullName, "site", "catalog.json")).ReplaceLineEndings("\n");
        Assert.True(CatalogExport.ToJson() == saved, "Run: dotnet run --project tools/ExportCatalog");
    }

    [Fact]
    public void Setups_round_trip_and_ignore_unknown_names()
    {
        var text = Setup.Write([T("game-mode"), T("nv-power")]);
        Assert.Equal(["game-mode", "nv-power"], Setup.Read(text).Tweaks.Select(t => t.Id));
        var (tweaks, unknown) = Setup.Read(text.Replace("nv-power", "from-the-future"));
        Assert.Equal(["game-mode"], tweaks.Select(t => t.Id));
        Assert.Equal(1, unknown);
    }

    [Theory, InlineData(""), InlineData("{}"), InlineData("[1]"), InlineData("null"), InlineData("""{"App":"Other","Format":1,"Tweaks":[]}"""),
     InlineData("""{"App":"CoreTune","Format":2,"Tweaks":[]}""")]
    public void Other_files_are_not_setups(string text) => Assert.Throws<InvalidDataException>(() => Setup.Read(text));

    static Measurement M(int processes, long memory, double cpu, int minutes = 5) => new(DateTime.UtcNow, processes, processes / 2, memory, cpu, minutes);

    [Fact]
    public void Measurements_keep_the_first_and_the_latest()
    {
        var file = Path.Combine(_dir, "m.json");
        var m = new Measurements(file);
        Assert.Empty(m.Compare());
        m.Add(M(180, 6144, 4.2));
        m.Add(M(150, 6000, 4.2));
        m.Add(M(120, 5120, 1.1));
        m = new(file);
        Assert.Equal((180, 120), (m.Before!.Processes, m.After!.Processes));
        Assert.Equal(["60 fewer", "30 fewer", "1.0 GB less", "3.1% less"], m.Compare().Select(l => l.Change));
        Assert.Equal("Before: 180. Now: 120", m.Compare()[0].Description);
        m.Clear();
        Assert.Null(new Measurements(file).Before);
    }

    [Fact]
    public void Measurements_say_same_and_warn_when_unfair()
    {
        var m = new Measurements(Path.Combine(_dir, "m.json"));
        m.Add(M(100, 5000, 2));
        m.Add(M(110, 5001, 2));
        Assert.Equal(["10 more", "5 more", "Same", "Same"], m.Compare().Select(l => l.Change));
        Assert.Null(m.Caution);
        m.Add(M(110, 5001, 2, minutes: 0));
        Assert.NotNull(m.Caution);
    }

    [Fact]
    public void Measuring_gives_believable_numbers()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Needs Windows.");
        var m = Measurement.Take(TimeSpan.FromMilliseconds(300));
        Assert.InRange(m.Processes, 1, 5000);
        Assert.InRange(m.MemoryMb, 1, 1 << 24);
        Assert.InRange(m.CpuPercent, 0, 100);
    }

    [Fact]
    public void Startup_apps_can_be_switched()
    {
        _host.Registry.Set(@"HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "Demo", RegValue.Text("demo.exe"));
        var s = new StartupApps(_host);
        StartupApp Demo() => s.List().Single(a => a.Name == "Demo");
        Assert.True(Demo().Enabled);
        s.SetEnabled(Demo(), false);
        Assert.False(Demo().Enabled);
        s.SetEnabled(Demo(), true);
        Assert.True(Demo().Enabled);
    }

    [Fact]
    public void Cleaner_deletes_old_files_but_not_new_ones_or_through_links()
    {
        var old = DateTime.UtcNow.AddDays(-3);
        string Make(string folder, bool aged)
        {
            Directory.CreateDirectory(folder);
            var f = Path.Combine(folder, "f.bin");
            File.WriteAllBytes(f, new byte[100]);
            if (aged) { File.SetCreationTimeUtc(f, old); File.SetLastWriteTimeUtc(f, old); }
            return f;
        }
        var temp = Path.Combine(_dir, "temp");
        var aged = Make(Path.Combine(temp, "a"), true);
        var fresh = Make(Path.Combine(temp, "b"), false);
        var outside = Make(Path.Combine(_dir, "outside"), true);
        
        try { Directory.CreateSymbolicLink(Path.Combine(temp, "link"), Path.Combine(_dir, "outside")); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // Needs a privilege on Windows.

        var target = new CleanTarget("t", "", [temp]);
        // Linux derives creation time from the write time, but not on every file system.
        Assert.SkipUnless(File.GetCreationTimeUtc(aged) < DateTime.UtcNow.AddDays(-1), "Cannot set the creation time here.");
        Assert.Equal(100, Cleaner.Measure(target));
        Assert.Equal(new CleanResult(100, 0), Cleaner.Clean(target));
        Assert.False(File.Exists(aged));
        Assert.True(File.Exists(fresh));
        Assert.True(File.Exists(outside));
    }
}
