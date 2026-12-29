using System.Text.Json;

namespace CoreTune.Core;

/// <summary>Small settings files that must survive a crash or a damaged disk.</summary>
static class JsonFile
{
    static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static T? Load<T>(string file) where T : class
    {
        if (!File.Exists(file)) return null;
        try { return JsonSerializer.Deserialize<T>(File.ReadAllText(file)); }
        catch (JsonException) { File.Move(file, file + ".damaged", overwrite: true); return null; }
    }

    public static void Save<T>(string file, T data)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var temp = file + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(data, Options));
        File.Move(temp, file, overwrite: true);
    }
}
