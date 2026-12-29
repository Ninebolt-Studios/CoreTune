using System.Text.Json;

namespace CoreTune.Core;

/// <summary>A list of tweaks in a file, to use the same ones on another PC.</summary>
public static class Setup
{
    sealed record Contents(string App, int Format, string[] Tweaks);

    public static string Write(IEnumerable<Tweak> tweaks) =>
        JsonSerializer.Serialize(new Contents("CoreTune", 1, tweaks.Select(t => t.Id).ToArray()), new JsonSerializerOptions { WriteIndented = true });

    /// <summary>
    /// The file only holds names, and only names from the catalog count. So a file from somebody else
    /// can never do more than tick tweaks that CoreTune has anyway.
    /// </summary>
    public static (IReadOnlyList<Tweak> Tweaks, int Unknown) Read(string text)
    {
        Contents? contents;
        try { contents = JsonSerializer.Deserialize<Contents>(text); }
        catch (JsonException) { contents = null; }
        if (contents is not { App: "CoreTune", Tweaks: { } ids }) throw new InvalidDataException("This is not a CoreTune setup file.");
        if (contents.Format > 1) throw new InvalidDataException("This setup file is from a newer version of CoreTune. Update CoreTune first.");
        var wanted = ids.ToHashSet();
        var found = Catalog.All.Where(t => wanted.Contains(t.Id)).ToList();
        return (found, wanted.Count - found.Count);
    }
}
