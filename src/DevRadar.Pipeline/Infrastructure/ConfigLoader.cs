using System.Text.Json;
using DevRadar.Core.Config;

namespace DevRadar.Pipeline.Infrastructure;

public sealed record AppConfig(Settings Settings, Profile Profile, SourcesFile Sources);

public sealed class ConfigException(IReadOnlyList<string> errors)
    : Exception("Configuración inválida:\n - " + string.Join("\n - ", errors))
{
    public IReadOnlyList<string> Errors { get; } = errors;
}

public static class ConfigLoader
{
    public static AppConfig Load(RepoPaths paths)
    {
        var errors = new List<string>();
        var settings = Read<Settings>(Path.Combine(paths.Config, "settings.json"), errors);
        var profile = Read<Profile>(Path.Combine(paths.Config, "profile.json"), errors);
        var sources = Read<SourcesFile>(Path.Combine(paths.Config, "sources.json"), errors);
        if (settings is not null) errors.AddRange(ConfigValidator.ValidateSettings(settings));
        if (profile is not null) errors.AddRange(ConfigValidator.ValidateProfile(profile));
        if (sources is not null) errors.AddRange(ConfigValidator.ValidateSources(sources));
        if (errors.Count > 0) throw new ConfigException(errors);
        return new AppConfig(settings!, profile!, sources!);
    }

    private static T? Read<T>(string path, List<string> errors) where T : class
    {
        var name = Path.GetFileName(path);
        if (!File.Exists(path))
        {
            errors.Add($"No existe config/{name}.");
            return null;
        }
        try
        {
            var value = JsonFiles.Deserialize<T>(File.ReadAllText(path));
            if (value is null) errors.Add($"config/{name} está vacío.");
            return value;
        }
        catch (JsonException ex)
        {
            errors.Add($"config/{name} no es un JSON válido (línea {ex.LineNumber + 1}): {ex.Message.Split('.')[0]}.");
            return null;
        }
    }
}
