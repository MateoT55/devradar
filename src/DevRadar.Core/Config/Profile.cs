namespace DevRadar.Core.Config;

public sealed class Profile
{
    public string Role { get; init; } = "";
    public string Level { get; init; } = "";
    public string Region { get; init; } = "";
    public IReadOnlyList<string> Knows { get; init; } = [];
    public IReadOnlyList<string> Learning { get; init; } = [];
    public IReadOnlyList<string> Goals { get; init; } = [];
    public IReadOnlyList<string> PrioritySections { get; init; } = [];
    public IReadOnlyList<string> Boost { get; init; } = [];
    public IReadOnlyList<string> Ignore { get; init; } = [];
}
