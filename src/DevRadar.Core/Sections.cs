namespace DevRadar.Core;

public static class Sections
{
    public const string DotNet = "dotnet";
    public const string Ai = "ai";
    public const string AiWorld = "ai-world";
    public const string General = "general";
    public const string Jobs = "jobs";
    public const string Architecture = "architecture";
    public const string Freelance = "freelance";
    public const string Experiences = "experiences";

    public static readonly IReadOnlyList<string> All =
        [DotNet, Ai, AiWorld, General, Jobs, Architecture, Freelance, Experiences];

    public static bool IsValid(string? section) => section is not null && All.Contains(section);
}

public static class ContentTypes
{
    public static readonly IReadOnlyList<string> All =
        ["release", "model-launch", "agent-launch", "security", "tutorial", "analysis", "opinion",
         "news", "research", "experience", "job-market", "case-study", "tool", "regulation", "discussion"];

    public static bool IsValid(string? value) => value is not null && All.Contains(value);
}

public static class ActionTypes
{
    public const string Learn = "learn";
    public const string Try = "try";
    public const string Read = "read";
    public const string KeepInMind = "keep-in-mind";
    public const string Nothing = "nothing";

    public static readonly IReadOnlyList<string> All = [Learn, Try, Read, KeepInMind, Nothing];

    public static bool IsValid(string? value) => value is not null && All.Contains(value);
}

public static class Levels
{
    public const string Must = "must";
    public const string Important = "important";
    public const string Optional = "optional";
}

public static class EditionModes
{
    public const string Ai = "ai";
    public const string Fallback = "fallback";
}
