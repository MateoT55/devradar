using System.Text;
using DevRadar.Core;
using DevRadar.Core.Config;

namespace DevRadar.Pipeline.Ai;

/// <summary>Prompts live in prompts/*.md so tone and rules can change without touching code.</summary>
public sealed class PromptLibrary
{
    private readonly string _dir;
    private readonly Profile _profile;

    public PromptLibrary(string promptsDir, Profile profile)
    {
        _dir = promptsDir;
        _profile = profile;
        foreach (var name in new[] { "system", "style", "classify", "summarize", "brief", "weekly" })
            if (!File.Exists(Path.Combine(_dir, name + ".md"))) throw new FileNotFoundException($"Falta el prompt prompts/{name}.md");
    }

    public string System => Read("system");

    public string Task(string name) => Read(name)
        .Replace("{{STYLE}}", Read("style"), StringComparison.Ordinal)
        .Replace("{{PROFILE}}", ProfileText(_profile), StringComparison.Ordinal)
        .Replace("{{CONTENT_TYPES}}", string.Join(", ", ContentTypes.All.Select(t => $"`{t}`")), StringComparison.Ordinal);

    private string Read(string name) => File.ReadAllText(Path.Combine(_dir, name + ".md"));

    /// <summary>Only the generic profile reaches the model: no names or personal data exist in it.</summary>
    public static string ProfileText(Profile p)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"- Rol: {p.Role} ({p.Level}), {p.Region}.");
        sb.AppendLine($"- Conoce: {string.Join(", ", p.Knows)}.");
        sb.AppendLine($"- Está aprendiendo: {string.Join(", ", p.Learning)}.");
        sb.AppendLine($"- Objetivos: {string.Join(", ", p.Goals)}.");
        sb.AppendLine($"- Secciones prioritarias: {string.Join(", ", p.PrioritySections)}.");
        sb.AppendLine($"- Le interesa especialmente: {string.Join(", ", p.Boost)}.");
        sb.Append($"- Ignorar: {string.Join(", ", p.Ignore)}.");
        return sb.ToString();
    }

    /// <summary>Wraps external text in delimiters and removes any fake delimiter inside it.</summary>
    public static string Delimit(string id, string content)
    {
        var clean = content.Replace("<<<", "«", StringComparison.Ordinal).Replace(">>>", "»", StringComparison.Ordinal);
        return $"<<<CONTENIDO id={id}>>>\n{clean}\n<<<FIN id={id}>>>";
    }
}
