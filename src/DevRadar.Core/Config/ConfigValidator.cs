namespace DevRadar.Core.Config;

/// <summary>Checks configuration and returns readable messages in Spanish, one per problem.</summary>
public static class ConfigValidator
{
    public static IReadOnlyList<string> ValidateProfile(Profile? profile)
    {
        var errors = new List<string>();
        if (profile is null)
        {
            errors.Add("config/profile.json está vacío o no es un JSON válido.");
            return errors;
        }
        if (string.IsNullOrWhiteSpace(profile.Role)) errors.Add("profile.json: falta \"role\" (tu rama, por ejemplo \"Desarrollador backend .NET / C#\").");
        if (string.IsNullOrWhiteSpace(profile.Level)) errors.Add("profile.json: falta \"level\" (por ejemplo \"junior\").");
        if (profile.Knows.Count == 0) errors.Add("profile.json: \"knows\" tiene que tener al menos una tecnología.");
        foreach (var s in profile.PrioritySections.Where(s => !Sections.IsValid(s)))
            errors.Add($"profile.json: la sección prioritaria \"{s}\" no existe. Valores posibles: {string.Join(", ", Sections.All)}.");
        if (profile.Boost.Any(string.IsNullOrWhiteSpace)) errors.Add("profile.json: \"boost\" tiene un valor vacío.");
        if (profile.Ignore.Any(string.IsNullOrWhiteSpace)) errors.Add("profile.json: \"ignore\" tiene un valor vacío.");
        return errors;
    }

    public static IReadOnlyList<string> ValidateSettings(Settings? settings)
    {
        var errors = new List<string>();
        if (settings is null)
        {
            errors.Add("config/settings.json está vacío o no es un JSON válido.");
            return errors;
        }
        if (settings.Ai.Models.Count == 0 || settings.Ai.Models.Any(m => string.IsNullOrWhiteSpace(m.Id)))
            errors.Add("settings.json: \"ai.models\" necesita al menos un modelo, cada uno con \"id\".");
        if (settings.Ai.ClassifyModels.Any(m => string.IsNullOrWhiteSpace(m.Id)))
            errors.Add("settings.json: cada modelo de \"ai.classifyModels\" necesita \"id\".");
        if (settings.Ai.Models.Concat(settings.Ai.ClassifyModels).Any(m => m.MaxCallsPerQuotaDay is <= 0))
            errors.Add("settings.json: \"maxCallsPerQuotaDay\" de un modelo tiene que ser mayor que cero.");
        var w = settings.Scoring.Weights;
        if (new[] { w.Relevance, w.Impact, w.Actionability, w.Reliability, w.Community }.Any(x => x < 0))
            errors.Add("settings.json: los pesos de \"scoring.weights\" no pueden ser negativos.");
        var l = settings.Scoring.Levels;
        if (!(l.Must > l.Important && l.Important > l.Optional && l.Optional >= 0))
            errors.Add("settings.json: los umbrales tienen que cumplir must > important > optional >= 0.");
        if (settings.Ai.MaxCallsDaily > settings.Ai.MaxCallsPerQuotaDay)
            errors.Add("settings.json: \"ai.maxCallsDaily\" no puede superar \"ai.maxCallsPerQuotaDay\".");
        if (settings.Selection.MaxItems <= 0) errors.Add("settings.json: \"selection.maxItems\" tiene que ser mayor que cero.");
        try { TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZone); }
        catch (TimeZoneNotFoundException) { errors.Add($"settings.json: la zona horaria \"{settings.TimeZone}\" no existe."); }
        return errors;
    }

    public static IReadOnlyList<string> ValidateSources(SourcesFile? file)
    {
        var errors = new List<string>();
        if (file is null)
        {
            errors.Add("config/sources.json está vacío o no es un JSON válido.");
            return errors;
        }
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var s in file.Sources)
        {
            var label = string.IsNullOrWhiteSpace(s.Id) ? "(sin id)" : s.Id;
            if (string.IsNullOrWhiteSpace(s.Id)) errors.Add("sources.json: hay una fuente sin \"id\".");
            else if (!ids.Add(s.Id)) errors.Add($"sources.json: el id \"{s.Id}\" está repetido.");
            if (!SourceTypes.All.Contains(s.Type)) errors.Add($"sources.json [{label}]: tipo \"{s.Type}\" desconocido. Valores posibles: {string.Join(", ", SourceTypes.All)}.");
            if (!Sections.IsValid(s.DefaultSection)) errors.Add($"sources.json [{label}]: la sección \"{s.DefaultSection}\" no existe.");
            if (s.Reliability is < 0 or > 1) errors.Add($"sources.json [{label}]: \"reliability\" va de 0 a 1.");
            if (!Uri.TryCreate(s.Url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
                errors.Add($"sources.json [{label}]: \"url\" tiene que ser una URL https.");
            if (s.MaxItems <= 0) errors.Add($"sources.json [{label}]: \"maxItems\" tiene que ser mayor que cero.");
        }
        return errors;
    }
}
