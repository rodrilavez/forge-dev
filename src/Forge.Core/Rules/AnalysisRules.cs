using Forge.Core.Entities;
using Forge.Core.Enums;

namespace Forge.Core.Rules;

/// <summary>Facts collected from the file system by the scanner.</summary>
public sealed record RepoFacts(
    int FileCount,
    int FolderCount,
    IReadOnlyDictionary<string, int> Languages,
    bool HasTests,
    bool HasReadme,
    bool HasCi,
    bool HasGitignore,
    IReadOnlyList<(string Path, SecretHit Hit)> Secrets,
    IReadOnlyList<(string Path, int Line)> SqlConcatenations,
    int TodoCount);

/// <summary>Turns raw facts and the code graph into findings a human can act on.</summary>
public static class AnalysisRules
{
    private static readonly string[] PresentationFolders = ["/ui/", "/view/", "/views/", "/components/", "/pages/", "/screens/", "/controllers/"];
    private static readonly string[] DataFolders = ["/db/", "/data/", "/database/", "/repository/", "/repositories/", "/dal/"];

    public static List<Finding> Evaluate(RepoFacts facts, CodeGraph graph)
    {
        var findings = new List<Finding>();

        foreach (var (path, hit) in facts.Secrets)
            findings.Add(New(FindingArea.Security, Severity.High, $"{hit.Rule} committed",
                $"Line {hit.Line} looks like a secret in source control. Move it to an environment variable or secret store and rotate it.", path));

        foreach (var group in facts.SqlConcatenations.GroupBy(s => s.Path))
            findings.Add(New(FindingArea.Security, Severity.Medium, "SQL built with string concatenation",
                $"Lines {string.Join(", ", group.Select(g => g.Line))} concatenate values into SQL. Use parameterized queries to prevent SQL injection.", group.Key));

        if (!facts.HasTests)
            findings.Add(New(FindingArea.Quality, Severity.High, "No tests found",
                "There are no test files or test folders. Nothing protects the code from regressions."));
        if (!facts.HasCi)
            findings.Add(New(FindingArea.Quality, Severity.Medium, "No CI pipeline",
                "No GitHub Actions, Azure Pipelines, GitLab CI or Jenkins config. Builds and tests are not verified automatically."));
        if (!facts.HasReadme)
            findings.Add(New(FindingArea.Docs, Severity.Medium, "No README",
                "Nobody (human or AI) can learn how to run or what this project does without reading the code."));
        if (!facts.HasGitignore)
            findings.Add(New(FindingArea.Quality, Severity.Low, "No .gitignore",
                "Build output, dependencies or local config may end up in the repository."));
        if (facts.TodoCount > 0)
            findings.Add(New(FindingArea.Quality, Severity.Low, $"{facts.TodoCount} TODO comment(s)",
                "Unfinished work is marked in the code. Turn each TODO into a ticket."));

        foreach (var edge in graph.Edges.Where(IsLayerViolation))
            findings.Add(New(FindingArea.Structure, Severity.Medium, "UI depends directly on data access",
                $"{edge.From} imports {edge.To}. Presentation code should go through a service layer.", edge.From));

        var central = graph.MostCentral(1).FirstOrDefault();
        if (central is { FanIn: > 1 })
            findings.Add(New(FindingArea.Structure, Severity.Low, "Most central file",
                $"{central.Path} is imported by {central.FanIn} files. Changes here have the largest impact; test it first.", central.Path));

        return findings
            .OrderByDescending(f => f.Severity)
            .ThenBy(f => f.Area)
            .ToList();
    }

    private static bool IsLayerViolation(GraphEdge edge)
    {
        var from = "/" + edge.From.ToLowerInvariant();
        var to = "/" + edge.To.ToLowerInvariant();
        return PresentationFolders.Any(from.Contains) && DataFolders.Any(to.Contains);
    }

    private static Finding New(FindingArea area, Severity severity, string title, string detail, string? path = null) =>
        new() { Area = area, Severity = severity, Title = title, Detail = detail, FilePath = path };
}
