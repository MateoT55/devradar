using System.Text.Json;
using DevRadar.Core.Models;
using DevRadar.Pipeline.Infrastructure;
using Json.Schema;

namespace DevRadar.Pipeline.Commands;

/// <summary>Validates configuration and every data file against the versioned schemas in schemas/.</summary>
public static class ValidateCommand
{
    public static int Run(RepoPaths paths, int maxWords)
    {
        var errors = new List<string>();
        try { ConfigLoader.Load(paths); }
        catch (ConfigException ex) { errors.AddRange(ex.Errors); }

        var checks = new (string Schema, string Pattern, string Folder)[]
        {
            ("daily.schema.json", "*.json", "daily"),
            ("weekly.schema.json", "*.json", "weekly"),
            ("index.schema.json", "index.json", ""),
            ("search-index.schema.json", "search-index.json", ""),
        };
        var count = 0;
        foreach (var (schemaFile, pattern, folder) in checks)
        {
            var schema = JsonSchema.FromText(File.ReadAllText(Path.Combine(paths.Schemas, schemaFile)));
            var dir = Path.Combine(paths.Data, folder);
            if (!Directory.Exists(dir)) continue;
            foreach (var file in Directory.GetFiles(dir, pattern))
            {
                count++;
                var rel = Path.GetRelativePath(paths.Root, file).Replace('\\', '/');
                JsonDocument doc;
                try { doc = JsonDocument.Parse(File.ReadAllText(file)); }
                catch (JsonException ex) { errors.Add($"{rel}: JSON inválido ({ex.Message})"); continue; }
                using (doc)
                {
                    var result = schema.Evaluate(doc.RootElement, new EvaluationOptions { OutputFormat = OutputFormat.List });
                    if (!result.IsValid)
                    {
                        foreach (var d in (result.Details ?? []).Where(d => d.Errors is { Count: > 0 }).Take(10))
                            errors.Add($"{rel} {d.InstanceLocation}: {string.Join("; ", d.Errors!.Values)}");
                        if (result.Details is null or { Count: 0 }) errors.Add($"{rel}: no cumple el esquema");
                    }
                }
                if (folder == "daily")
                {
                    var edition = JsonFiles.Deserialize<DailyEdition>(File.ReadAllText(file));
                    if (edition is not null) errors.AddRange(EditionValidator.Validate(edition, maxWords).Select(e => $"{rel}: {e}"));
                }
            }
        }

        if (errors.Count == 0)
        {
            Console.WriteLine($"Todo válido: configuración y {count} archivos de datos.");
            return 0;
        }
        Console.Error.WriteLine($"Encontré {errors.Count} problemas:");
        foreach (var e in errors) Console.Error.WriteLine(" - " + e);
        return 1;
    }
}
