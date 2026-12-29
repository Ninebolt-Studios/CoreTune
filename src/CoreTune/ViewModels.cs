using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using CoreTune.Core;

namespace CoreTune;

public abstract class Observable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    protected void Raise(string? name) => PropertyChanged?.Invoke(this, new(name));
    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        Raise(name);
        return true;
    }
}

/// <summary>One line in a list. A switch acts at once, a checkbox only selects.</summary>
public sealed class Row(string name, string description) : Observable
{
    bool _isOn, _canChange = true;
    string _note = "";

    public string Name => name;
    public string Description => description;
    public string? Tradeoff { get; init; }
    public bool HasTradeoff => Tradeoff is not null;
    public bool IsSwitch { get; init; }
    public object? Item { get; init; }
    /// <summary>Called when the person changes it, but not after <see cref="Show"/>.</summary>
    public Action<Row>? Changed { get; init; }

    public bool CanChange { get => _canChange; set => Set(ref _canChange, value); }
    public string Note { get => _note; set => Set(ref _note, value); }
    public bool IsOn { get => _isOn; set { if (Set(ref _isOn, value)) Changed?.Invoke(this); } }
    public void Show(bool on) => Set(ref _isOn, on, nameof(IsOn));
}

public sealed class Page(string title, string intro) : Observable
{
    string? _actionText;
    public string Title => title;
    public string Intro => intro;
    public ObservableCollection<Row> Rows { get; } = [];
    public bool HasPresets { get; init; }
    public required Func<Page, Task> Load { get; init; }
    public Func<Page, Task>? Action { get; init; }
    public bool HasAction => Action is not null;
    public string? ActionText { get => _actionText; set => Set(ref _actionText, value); }
    /// <summary>What the action button works on. Normally the rows that are ticked.</summary>
    public Func<Row, bool> Picks { get; init; } = r => r.IsOn;
    public Func<Page, int, string> ActionLabel { get; init; } = (_, _) => "";
    /// <summary>Shown at the bottom once the page has loaded.</summary>
    public string? Status { get; set; }
    public IEnumerable<Row> Selected => Rows.Where(r => r.CanChange && Picks(r));
}

public sealed class MainViewModel : Observable
{
    readonly IHost _host = new WindowsHost();
    readonly Engine _engine;
    readonly StartupApps _startup;
    readonly StoreApps _store;
    readonly HashSet<Needs> _pending = [];
    Page _page;
    bool _idle = true;
    string _message = "";

    public MainViewModel()
    {
        _engine = new(_host, UndoStore.Open(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)));
        _startup = new(_host);
        _store = new(_host);
        Pages =
        [
            new("Quick tune", "Pick a preset, change what you like, then apply. Only tweaks that are still off are listed.")
                { HasPresets = true, Load = LoadQuick, Action = ApplySelected, ActionLabel = (_, n) => n == 1 ? "Apply 1 tweak" : $"Apply {n} tweaks" },
            Tweaks("Gaming", "Frame rate, latency and input.", Category.Gaming),
            new("Graphics card", "A pack for your NVIDIA, AMD or Intel graphics. Apply it in one click, or pick single settings.")
            {
                Load = LoadGraphics, Action = ApplySelected,
                Picks = r => !r.IsOn && r.Item is Tweak { InPack: true },
                ActionLabel = (page, n) => n > 0 ? $"Apply my pack ({n})" : page.Rows.Any(r => r.CanChange) ? "Pack applied" : "No pack available"
            },
            Tweaks("Network", "Fewer lag spikes and drops on Wi-Fi and Ethernet. These can't make your internet connection itself faster.", Category.Network),
            Tweaks("Processes", "Fewer programs and services running in the background. Turn off only what you don't use.", Category.Processes),
            Tweaks("Privacy", "Less tracking and fewer ads.", Category.Privacy),
            Tweaks("Background", "Services and features that use memory, CPU or bandwidth.", Category.Background),
            Tweaks("Look and feel", "Taskbar, Explorer and visual effects.", Category.Look),
            new("Startup apps", "Programs that open when you sign in. Turning one off does not uninstall it.") { Load = LoadStartup },
            new("Remove apps", "Uninstalls preinstalled apps for your account. Get them back from the Microsoft Store.")
                { Load = LoadApps, Action = RemoveApps, ActionLabel = (_, n) => n == 1 ? "Remove 1 app" : $"Remove {n} apps" },
            new("Clean up", "Files from the last 24 hours and files in use are kept.") { Load = LoadCleanup, Action = Clean, ActionLabel = (_, _) => "Clean selected" },
        ];
        _page = Pages[0];
    }

    public IReadOnlyList<Page> Pages { get; }
    public Page Page { get => _page; set { if (value is not null && Set(ref _page, value)) { UpdateAction(); _ = Open(); } } }
    public bool Idle { get => _idle; private set { Set(ref _idle, value); Raise(nameof(CanAct)); } }
    public string Message { get => _message; private set => Set(ref _message, value); }
    public bool ExplorerPending => _pending.Contains(Needs.Explorer);
    public bool CanAct => Idle && Page.Selected.Any();

    /// <summary>Runs one job at a time. Shows its result, or the error if it fails.</summary>
    async Task Busy(string doing, Func<Task<string?>> work)
    {
        if (!Idle) return;
        Idle = false;
        Message = doing;
        try { Message = await work() ?? PendingText(); }
        catch (Exception e) { Message = e.Message; }
        finally { Idle = true; UpdateAction(); }
    }

    public Task Open() => Busy("Loading...", async () => { await Page.Load(Page); return Page.Status; });
    public Task Act() => Page.Action?.Invoke(Page) ?? Task.CompletedTask;

    string PendingText() =>
        _pending.Contains(Needs.Reboot) ? "Restart your PC to finish applying your changes." :
        _pending.Contains(Needs.SignOut) ? "Sign out and back in to finish applying your changes." :
        ExplorerPending ? "Restart Explorer to see your changes." : "";

    void AddPending(Needs needs)
    {
        if (needs != Needs.Nothing) _pending.Add(needs);
        Raise(nameof(ExplorerPending));
    }

    void UpdateAction()
    {
        Page.ActionText = Page.ActionLabel(Page, Page.Selected.Count());
        Raise(nameof(CanAct));
    }

    // Tweaks

    Page Tweaks(string title, string intro, Category category) => new(title, intro)
    {
        Load = async page =>
        {
            await LoadTweaks(page, Catalog.All.Where(t => t.Category == category));
            if (category == Category.Processes) page.Status = await Task.Run(CountProcesses);
        }
    };

    async Task LoadTweaks(Page page, IEnumerable<Tweak> which)
    {
        var tweaks = which.ToList();
        var states = await Task.Run(() => tweaks.Select(_engine.TryGetStatus).ToList());
        page.Rows.Clear();
        foreach (var (t, s) in tweaks.Zip(states))
        {
            var row = new Row(t.Name, t.Description) { Tradeoff = t.Tradeoff, IsSwitch = true, Item = t, Changed = r => _ = Toggle(r, t) };
            ShowStatus(row, s);
            page.Rows.Add(row);
        }
    }

    static string CountProcesses()
    {
        var all = Process.GetProcesses();
        var hosts = all.Count(p => p.ProcessName.Equals("svchost", StringComparison.OrdinalIgnoreCase));
        foreach (var p in all) p.Dispose();
        return $"Running right now: {all.Length} processes, {hosts} of them Windows service groups.";
    }

    async Task LoadGraphics(Page page)
    {
        var cards = await Task.Run(() => Devices.InstalledGpus(_host).ToList());
        var brands = cards.Select(c => c.Gpu).ToHashSet();
        // Other brands are left out, because their settings can never apply here.
        await LoadTweaks(page, Catalog.All.Where(t => t.Gpu is { } g && brands.Contains(g)));
        if (cards.Count == 0) page.Rows.Add(new("No supported graphics card found", "CoreTune has packs for NVIDIA, AMD and Intel. Install the driver from the maker's website first.") { CanChange = false });
        page.Status = cards.Count == 0 ? null : $"Found: {string.Join(", ", cards.Select(c => c.Name).Distinct())}.";
    }

    static string Brand(Gpu g) => g switch { Gpu.Nvidia => "NVIDIA", Gpu.Amd => "AMD", _ => "Intel" };

    static void ShowStatus(Row row, Status s)
    {
        row.Show(s == Status.On);
        row.CanChange = s != Status.Unavailable;
        row.Note = s == Status.Unavailable ? "Not on this PC" : row.Item is Tweak { Gpu: { } g } ? Brand(g) : "";
    }

    async Task Toggle(Row row, Tweak t)
    {
        var on = row.IsOn;
        if (!Idle) { row.Show(!on); return; }
        await Busy(on ? $"Turning on: {t.Name}" : $"Undoing: {t.Name}", async () =>
        {
            try
            {
                await Task.Run(() => { if (on) _engine.Apply(t); else _engine.Revert(t); });
                AddPending(t.Needs);
                return null;
            }
            finally { ShowStatus(row, await Task.Run(() => _engine.TryGetStatus(t))); }
        });
    }

    async Task LoadQuick(Page page)
    {
        var off = await Task.Run(() => Catalog.All.Where(t => t.Preset != Preset.Optional && _engine.TryGetStatus(t) == Status.Off).ToList());
        page.Rows.Clear();
        foreach (var t in off)
        {
            var row = new Row(t.Name, t.Description) { Tradeoff = t.Tradeoff, Item = t, Changed = _ => UpdateAction() };
            row.Show(t.Preset == Preset.Recommended);
            page.Rows.Add(row);
        }
        if (off.Count == 0) page.Rows.Add(new("All tuned", "Every preset tweak that works on this PC is on.") { CanChange = false });
    }

    public void Select(Preset preset)
    {
        foreach (var r in Page.Rows) if (r.Item is Tweak t) r.Show(t.Preset >= preset);
        UpdateAction();
    }

    Task ApplySelected(Page page) => Busy("Applying...", async () =>
    {
        var chosen = page.Selected.Select(r => (Tweak)r.Item!).ToList();
        var failed = await ForEach(chosen, t => t.Name, t => _engine.Apply(t), t => AddPending(t.Needs));
        await page.Load(page);
        return Summary("Applied", chosen.Count - failed.Count, failed) + " " + PendingText();
    });

    public async Task UndoAll()
    {
        await Busy("Undoing...", async () =>
        {
            var mine = Catalog.All.Where(_engine.HasUndo).ToList();
            var failed = await ForEach(mine, t => t.Name, t => _engine.Revert(t), t => AddPending(t.Needs));
            await Page.Load(Page);
            return Summary("Undid", mine.Count - failed.Count, failed) + " " + PendingText();
        });
    }

    async Task<List<string>> ForEach<T>(IReadOnlyList<T> items, Func<T, string> name, Action<T> work, Action<T>? done = null)
    {
        var failed = new List<string>();
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            Message = $"{i + 1} of {items.Count}: {name(item)}";
            try { await Task.Run(() => work(item)); done?.Invoke(item); }
            catch (Exception e) { failed.Add($"{name(item)}: {e.Message}"); }
        }
        return failed;
    }

    static string Summary(string verb, int count, List<string> failed) =>
        $"{verb} {count}." + (failed.Count == 0 ? "" : $" {failed.Count} failed. {string.Join(" ", failed)}");

    // Startup apps

    async Task LoadStartup(Page page)
    {
        var apps = await Task.Run(_startup.List);
        page.Rows.Clear();
        foreach (var a in apps)
        {
            var row = new Row(a.Name, a.Command)
            {
                IsSwitch = true, Item = a, Note = a.Source,
                Changed = r =>
                {
                    try { _startup.SetEnabled(a, r.IsOn); Message = $"{a.Name} will {(r.IsOn ? "" : "no longer ")}open when you sign in."; }
                    catch (Exception e) { r.Show(!r.IsOn); Message = e.Message; }
                }
            };
            row.Show(a.Enabled);
            page.Rows.Add(row);
        }
        if (apps.Count == 0) page.Rows.Add(new("Nothing here", "No programs are set to open when you sign in.") { IsSwitch = true, CanChange = false });
    }

    // Store apps

    async Task LoadApps(Page page)
    {
        page.Rows.Clear();
        foreach (var a in await Task.Run(_store.Installed))
            page.Rows.Add(new(a.Name, a.Description) { Item = a, Changed = _ => UpdateAction() });
        if (page.Rows.Count == 0) page.Rows.Add(new("All clear", "None of the apps CoreTune can remove are installed.") { CanChange = false });
    }

    Task RemoveApps(Page page) => Busy("Removing...", async () =>
    {
        var chosen = page.Selected.Select(r => (StoreApp)r.Item!).ToList();
        var failed = await ForEach(chosen, a => a.Name, _store.Remove);
        await LoadApps(page);
        return Summary("Removed", chosen.Count - failed.Count, failed);
    });

    // Cleanup

    static string Size(long b) => b >= 1L << 30 ? $"{b / (double)(1L << 30):0.0} GB" : $"{b / (double)(1L << 20):0.0} MB";

    async Task LoadCleanup(Page page)
    {
        page.Rows.Clear();
        var sizes = await Task.Run(() => Cleaner.Targets.Select(Cleaner.Measure).ToList());
        foreach (var (t, size) in Cleaner.Targets.Zip(sizes))
        {
            var row = new Row(t.Name, t.Description) { Item = t, Note = Size(size), CanChange = size > 0, Changed = _ => UpdateAction() };
            row.Show(size > 0);
            page.Rows.Add(row);
        }
    }

    Task Clean(Page page) => Busy("Cleaning...", async () =>
    {
        long bytes = 0; var skipped = 0;
        var failed = await ForEach(page.Selected.Select(r => (CleanTarget)r.Item!).ToList(), t => t.Name, t =>
        {
            var r = Cleaner.Clean(t);
            bytes += r.Bytes; skipped += r.Skipped;
        });
        await LoadCleanup(page);
        return $"Freed {Size(bytes)}." + (skipped > 0 ? $" Skipped {skipped} files in use." : "") + string.Concat(failed.Select(f => " " + f));
    });

    // System

    public Task CreateRestorePoint() => Busy("Creating a restore point. This can take a minute...", async () =>
    {
        // Windows silently ignores a second restore point within 24 hours, so check that one was really added.
        var r = await Task.Run(() => _host.Run("powershell", "-NoProfile", "-NonInteractive", "-Command",
            "$ErrorActionPreference='Stop'; $a=@(Get-ComputerRestorePoint).Count; Checkpoint-Computer -Description 'CoreTune' -RestorePointType MODIFY_SETTINGS; " +
            "$b=@(Get-ComputerRestorePoint); if ($b.Count -gt $a -or ($b.Count -gt 0 -and $b[-1].Description -eq 'CoreTune')) { 'ok' } else { 'recent' }"));
        if (r.ExitCode != 0) return "Could not create a restore point. System Protection may be off for this drive.";
        return r.Output.Contains("ok") ? "Restore point created." : "Windows already made a restore point in the last 24 hours, so it did not add another.";
    });

    public Task RestartExplorer() => Busy("Restarting Explorer...", async () =>
    {
        // Windows starts the shell again by itself, without this program's admin rights.
        await Task.Run(() => _host.Run("taskkill", "/F", "/IM", "explorer.exe"));
        _pending.Remove(Needs.Explorer);
        Raise(nameof(ExplorerPending));
        return null;
    });
}
