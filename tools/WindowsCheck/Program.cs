// Applies and undoes tweaks on this very PC, and checks that every setting is back afterwards.
// Made for throwaway build machines, so it only runs when it is told that this is one.
using CoreTune.Core;

if (Environment.GetEnvironmentVariable("CORETUNE_THROWAWAY_PC") != "yes")
{
    Console.WriteLine("This changes the settings of this PC. Set CORETUNE_THROWAWAY_PC=yes on a throwaway machine to run it.");
    return 2;
}

var host = new WindowsHost();
var file = Path.Combine(Path.GetTempPath(), $"coretune-check-{Guid.NewGuid():N}.json");
var report = new List<string> { $"## Windows build {host.Build}", "", "| Tweaks | Tried | Turned on | Fully undone |", "|---|---|---|---|" };
var problems = new List<string>();

Check("Recommended", t => t.IsIn(Preset.Recommended, hasBattery: false));
Check("Max performance", t => t.IsIn(Preset.Max, hasBattery: false));
Check("In no preset", t => t.Preset == Preset.Optional);

report.AddRange(["", .. problems.Select(p => $"- {p}")]);
Console.WriteLine(string.Join(Environment.NewLine, report));
if (Environment.GetEnvironmentVariable("GITHUB_STEP_SUMMARY") is { Length: > 0 } summary) File.AppendAllLines(summary, report);
return problems.Count == 0 ? 0 : 1;

void Check(string name, Func<Tweak, bool> wanted)
{
    var engine = new Engine(host, new UndoStore(file));
    var tweaks = Catalog.All.Where(wanted).Where(t => engine.TryGetStatus(t) == Status.Off).ToList();
    var before = tweaks.ToDictionary(t => t.Id, State);
    int on = 0, undone = 0;
    foreach (var t in tweaks)
    {
        try { engine.Apply(t); on++; }
        catch (Exception e) { problems.Add($"{name}: {t.Name} did not turn on: {e.Message}"); }
    }
    // A new engine, because people undo after a restart.
    engine = new Engine(host, new UndoStore(file));
    foreach (var t in tweaks.Where(engine.HasUndo))
    {
        try { engine.Revert(t); }
        catch (Exception e) { problems.Add($"{name}: {t.Name} could not be undone: {e.Message}"); }
    }
    foreach (var t in tweaks)
    {
        var now = State(t);
        if (now == before[t.Id]) undone++;
        else problems.Add($"{name}: {t.Name} is different after undo. Before: {before[t.Id]} After: {now}");
    }
    report.Add($"| {name} | {tweaks.Count} | {on} | {undone} |");
}

string State(Tweak t) => string.Join("; ", t.Ops.Where(o => o.Applicable(host)).Select(o => $"{o.Target}={o.Capture(host)}"));
