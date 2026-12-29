using System.Text.Json;

namespace CoreTune.Core;

public enum Category { Gaming, Graphics, Network, Processes, Privacy, Background, Look }
/// <summary>Recommended is a subset of Max. Optional tweaks are in neither preset.</summary>
public enum Preset { Optional, Max, Recommended }
public enum Needs { Nothing, Explorer, SignOut, Reboot }
public enum Status { Off, On, Unavailable }

public sealed record Tweak(string Id, Category Category, string Name, string Description, Op[] Ops)
{
    public Preset Preset { get; init; } = Preset.Optional;
    public Needs Needs { get; init; }
    /// <summary>What you give up, if anything. Shown next to the tweak.</summary>
    public string? Tradeoff { get; init; }
    public int MinBuild { get; init; }
    /// <summary>The graphics card brand it is for, if it is for one.</summary>
    public Gpu? Gpu { get; init; }
    /// <summary>Whether the one-click pack for that brand includes it.</summary>
    public bool InPack { get; init; }
}

/// <summary>Remembers the state from before each tweak: tweak id, then target, then captured value.</summary>
public sealed class UndoStore
{
    readonly string _file;
    readonly Dictionary<string, Dictionary<string, string>> _data = [];

    public UndoStore(string file)
    {
        _file = file;
        if (!File.Exists(file)) return;
        try { _data = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(File.ReadAllText(file)) ?? []; }
        catch (JsonException) { File.Move(file, file + ".damaged", overwrite: true); }
    }

    /// <summary>Opens the undo file in the app's folder. Takes over the one from Redline, the app's name up to 0.2.</summary>
    public static UndoStore Open(string appData)
    {
        var file = Path.Combine(appData, "CoreTune", "undo.json");
        var old = Path.Combine(appData, "Redline", "undo.json");
        if (!File.Exists(file) && File.Exists(old))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.Move(old, file);
        }
        return new(file);
    }

    public IReadOnlyCollection<string> TweakIds => _data.Keys.ToArray();
    public IReadOnlyDictionary<string, string>? Find(string id) => _data.GetValueOrDefault(id);
    public void Put(string id, Dictionary<string, string> state) { _data[id] = state; Save(); }
    public void Remove(string id) { if (_data.Remove(id)) Save(); }

    void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
        var temp = _file + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(_data, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temp, _file, overwrite: true);
    }
}

public sealed class Engine(IHost host, UndoStore undo)
{
    Op[] Active(Tweak t) => host.Build < t.MinBuild ? [] : t.Ops.Where(o => o.Applicable(host)).ToArray();

    public Status GetStatus(Tweak t)
    {
        var ops = Active(t);
        return ops.Length == 0 ? Status.Unavailable : ops.All(o => o.IsApplied(host)) ? Status.On : Status.Off;
    }

    /// <summary>Like <see cref="GetStatus"/>, but a setting that cannot be read counts as unavailable.</summary>
    public Status TryGetStatus(Tweak t)
    {
        try { return GetStatus(t); }
        catch (Exception) { return Status.Unavailable; }
    }

    /// <summary>True when CoreTune turned this on and holds the settings from before.</summary>
    public bool HasUndo(Tweak t) => undo.Find(t.Id) is not null;

    public void Apply(Tweak t)
    {
        if (GetStatus(t) != Status.Off) return;
        var ops = Active(t);
        // An existing record is from before CoreTune's first change, so it is the one to keep.
        var isNew = undo.Find(t.Id) is null;
        if (isNew) undo.Put(t.Id, ops.ToDictionary(o => o.Target, o => o.Capture(host)));
        try
        {
            foreach (var op in ops) op.Apply(host);
            if (GetStatus(t) != Status.On) throw new InvalidOperationException("Windows did not keep the change.");
        }
        catch (Exception e)
        {
            try { Revert(t); }
            catch (Exception r) { throw new InvalidOperationException($"{e.Message} It was only partly put back: {r.Message}", e); }
            throw;
        }
    }

    /// <summary>Goes back to the recorded settings, or to the Windows defaults if there is no record.</summary>
    public void Revert(Tweak t)
    {
        var saved = undo.Find(t.Id);
        var errors = new List<string>();
        foreach (var op in Active(t).Reverse())
        {
            try { op.Restore(host, saved?.GetValueOrDefault(op.Target)); }
            catch (Exception e) { errors.Add(e.Message); }
        }
        // Keep the record after a failure, so the undo can be tried again.
        if (errors.Count > 0) throw new InvalidOperationException(string.Join(" ", errors));
        undo.Remove(t.Id);
    }
}
