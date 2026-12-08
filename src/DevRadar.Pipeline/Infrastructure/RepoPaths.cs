namespace DevRadar.Pipeline.Infrastructure;

public sealed class RepoPaths(string root)
{
    public string Root { get; } = Path.GetFullPath(root);
    public string Config => Path.Combine(Root, "config");
    public string Prompts => Path.Combine(Root, "prompts");
    public string Data => Path.Combine(Root, "data");
    public string Schemas => Path.Combine(Root, "schemas");

    /// <summary>Walks up from the working directory until it finds the folder that holds config/ and DevRadar.slnx.</summary>
    public static RepoPaths Discover(string? explicitRoot)
    {
        if (!string.IsNullOrWhiteSpace(explicitRoot)) return new RepoPaths(explicitRoot);
        var env = Environment.GetEnvironmentVariable("DEVRADAR_ROOT");
        if (!string.IsNullOrWhiteSpace(env)) return new RepoPaths(env);
        for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DevRadar.slnx")) && Directory.Exists(Path.Combine(dir.FullName, "config")))
                return new RepoPaths(dir.FullName);
        }
        throw new InvalidOperationException("No encontré la raíz del repositorio (la carpeta con DevRadar.slnx y config/). Corré el comando desde el repo o usá --root.");
    }
}
