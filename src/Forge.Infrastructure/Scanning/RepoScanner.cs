using System.Text.RegularExpressions;
using Forge.Core.Rules;

namespace Forge.Infrastructure.Scanning;

public sealed record ScanResult(RepoFacts Facts, IReadOnlyList<SourceFile> SourceFiles);

/// <summary>
/// Walks a repository on disk and collects facts. The only class of the analysis that touches the file system;
/// everything it finds is handed to the pure rules in Forge.Core.
/// </summary>
public partial class RepoScanner
{
    public const int MaxFiles = 5000;
    public const long MaxFileBytes = 1_000_000;

    private static readonly HashSet<string> SkippedFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        ".git", "node_modules", "bin", "obj", "dist", "build", "out", "target", ".venv", "venv",
        "__pycache__", ".idea", ".vs", ".vscode", "coverage", ".next", "packages",
    };

    private static readonly string[] CiMarkers =
        [".github/workflows", "azure-pipelines.yml", ".gitlab-ci.yml", "Jenkinsfile", ".circleci", "bitbucket-pipelines.yml"];

    public ScanResult Scan(string root)
    {
        if (!Directory.Exists(root)) throw new DirectoryNotFoundException($"Repository folder not found: {root}");

        var languages = new Dictionary<string, int>();
        var sources = new List<SourceFile>();
        var secrets = new List<(string, SecretHit)>();
        var sql = new List<(string, int)>();
        var folders = 0;
        var files = 0;
        var todos = 0;
        var hasTests = false;
        var hasReadme = false;

        var stack = new Stack<string>();
        stack.Push(root);
        while (stack.Count > 0 && files < MaxFiles)
        {
            var dir = stack.Pop();
            foreach (var sub in Directory.EnumerateDirectories(dir))
            {
                var name = Path.GetFileName(sub);
                if (SkippedFolders.Contains(name)) continue;
                folders++;
                if (name is "test" or "tests" or "__tests__" or "spec" || name.EndsWith(".Tests", StringComparison.OrdinalIgnoreCase))
                    hasTests = true;
                stack.Push(sub);
            }

            foreach (var file in Directory.EnumerateFiles(dir))
            {
                if (++files > MaxFiles) break;
                var relative = Path.GetRelativePath(root, file).Replace('\\', '/');
                var fileName = Path.GetFileName(file);

                if (fileName.StartsWith("README", StringComparison.OrdinalIgnoreCase)) hasReadme = true;
                if (IsTestFile(fileName)) hasTests = true;

                var info = new FileInfo(file);
                if (info.Length > MaxFileBytes || IsBinary(fileName)) continue;

                var language = Languages.FromPath(file);
                var isConfig = IsConfigFile(fileName);
                if (language is null && !isConfig) continue;

                var content = File.ReadAllText(file);
                foreach (var hit in SecretScanner.Scan(content)) secrets.Add((relative, hit));

                if (language is null) continue;
                languages[language] = languages.GetValueOrDefault(language) + 1;
                foreach (var line in SqlConcatenationDetector.FindLines(content)) sql.Add((relative, line));
                todos += TodoPattern().Matches(content).Count;
                sources.Add(new SourceFile(relative, language, content));
            }
        }

        var facts = new RepoFacts(
            FileCount: Math.Min(files, MaxFiles),
            FolderCount: folders,
            Languages: languages,
            HasTests: hasTests,
            HasReadme: hasReadme,
            HasCi: CiMarkers.Any(m => File.Exists(Path.Combine(root, m)) || Directory.Exists(Path.Combine(root, m))),
            HasGitignore: File.Exists(Path.Combine(root, ".gitignore")),
            Secrets: secrets,
            SqlConcatenations: sql,
            TodoCount: todos);

        return new ScanResult(facts, sources);
    }

    private static bool IsTestFile(string name) =>
        TestFilePattern().IsMatch(name);

    private static bool IsConfigFile(string name)
    {
        var ext = Path.GetExtension(name).ToLowerInvariant();
        return ext is ".json" or ".yml" or ".yaml" or ".properties" or ".env" or ".config" or ".xml" or ".ini" or ".toml"
            || name.StartsWith(".env", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsBinary(string name)
    {
        var ext = Path.GetExtension(name).ToLowerInvariant();
        return ext is ".png" or ".jpg" or ".jpeg" or ".gif" or ".ico" or ".pdf" or ".zip" or ".jar" or ".dll" or ".exe"
            or ".class" or ".so" or ".woff" or ".woff2" or ".ttf" or ".mp4" or ".mp3" or ".db" or ".sqlite" or ".lock";
    }

    // FooTest.java, FooTests.cs, foo.test.ts, foo.spec.js, test_foo.py, foo_test.go
    [GeneratedRegex(@"(?i)(Tests?\.(cs|java|kt)$|\.(test|spec)\.[jt]sx?$|^test_.*\.py$|_test\.(py|go)$)")]
    private static partial Regex TestFilePattern();

    [GeneratedRegex(@"\b(TODO|FIXME)\b")]
    private static partial Regex TodoPattern();
}
