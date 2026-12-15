namespace Forge.Api;

/// <summary>Finds the repository root (the folder with Forge.slnx) so relative paths work from any working directory.</summary>
public static class RepoRoot
{
    public static string Find(string start)
    {
        foreach (var origin in new[] { start, AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            var dir = new DirectoryInfo(origin);
            while (dir is not null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "Forge.slnx"))) return dir.FullName;
                dir = dir.Parent;
            }
        }
        return start;
    }

    public static string ResolveConnectionString(string root, string? connectionString)
    {
        const string prefix = "Data Source=";
        var cs = connectionString ?? "Data Source=data/forge.db";
        if (!cs.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return cs;
        var file = cs[prefix.Length..].Split(';')[0];
        return Path.IsPathRooted(file) ? cs : prefix + Path.Combine(root, file) + cs[(prefix.Length + file.Length)..];
    }
}
