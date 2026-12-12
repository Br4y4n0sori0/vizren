using System.Text.Json;
using System.Text.Json.Nodes;
using Cockpit.Application.Ports;
using AppSettings = Cockpit.Application.Settings;

namespace Cockpit.Infrastructure.Settings;

public static class CockpitJson
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };

    public static JsonSerializerOptions Indented { get; } = new(Options) { WriteIndented = true };
}

/// <summary>
/// Settings in a JSON file. Missing keys fall back to defaults (file is merged over the defaults);
/// a corrupt file is renamed to settings.json.bak and defaults are used.
/// </summary>
public sealed class JsonSettingsStore(string path) : ISettingsStore
{
    public static string DefaultPath { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Cockpit", "settings.json");

    public AppSettings Load()
    {
        if (!File.Exists(path)) return AppSettings.Default;
        try
        {
            var defaults = JsonSerializer.SerializeToNode(AppSettings.Default, CockpitJson.Options)!.AsObject();
            var file = JsonNode.Parse(File.ReadAllText(path))?.AsObject() ?? throw new JsonException("empty");
            Merge(defaults, file);
            return defaults.Deserialize<AppSettings>(CockpitJson.Options) ?? AppSettings.Default;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException)
        {
            File.Copy(path, path + ".bak", overwrite: true);
            return AppSettings.Default;
        }
    }

    public void Save(AppSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(settings, CockpitJson.Indented));
        File.Move(tmp, path, overwrite: true);
    }

    private static void Merge(JsonObject target, JsonObject source)
    {
        foreach (var (key, value) in source)
        {
            if (value is JsonObject child && target[key] is JsonObject existing) Merge(existing, child);
            else target[key] = value?.DeepClone();
        }
    }
}
