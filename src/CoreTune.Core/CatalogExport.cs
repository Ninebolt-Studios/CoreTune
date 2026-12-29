using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CoreTune.Core;

/// <summary>Writes the catalog as JSON for the website.</summary>
public static class CatalogExport
{
    static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true, NewLine = "\n", PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // The website escapes the text itself.
        Converters = { new JsonStringEnumConverter() }
    };

    public static string ToJson() => JsonSerializer.Serialize(new
    {
        Tweaks = Catalog.All.Select(t => new
        {
            t.Id, t.Category, t.Name, t.Description, t.Tradeoff, t.Cost, t.Preset, t.Needs, t.Gpu,
            InPack = t.InPack ? true : (bool?)null,
            MinBuild = t.MinBuild == 0 ? (int?)null : t.MinBuild,
            Changes = t.Ops.Select(o => o.Change)
        }),
        Apps = StoreApps.Known.Select(a => a.Name),
        Cleanup = Cleaner.Targets.Select(t => new { t.Name, t.Description })
    }, Options) + "\n";
}
