using Forge.Core.Rules;
using Forge.Infrastructure.Contracts;
using Forge.Infrastructure.Llm;
using Forge.Infrastructure.Scanning;

namespace Forge.Infrastructure.Services;

/// <summary>
/// Suggests the intake by reading the repository: README, manifests, languages, central files, findings.
/// Uses the LLM when configured; otherwise (or if the LLM fails) falls back to rules. The human always reviews.
/// </summary>
public class IntakeSuggestionService(ProjectService projects, AnalysisService analysis, RepoScanner scanner, ILlmClient llm)
{
    private static readonly string[] ManifestNames =
        ["package.json", "pom.xml", "build.gradle", "build.gradle.kts", "requirements.txt", "pyproject.toml", "go.mod", "Cargo.toml", "composer.json"];

    private const string SystemPrompt =
        "You infer a software project's intake from a digest of its repository. Answer ONLY with a JSON object with the keys " +
        "\"audience\" (who uses it), \"coreJob\" (the one job it must do well, one sentence), \"outOfScope\" (what it clearly does not do, " +
        "or null), \"targetStack\" (main frameworks and database). Use only evidence in the digest; use null when unknown. No prose.";

    public async Task<IntakeSuggestionDto> SuggestAsync(int projectId, CancellationToken ct = default)
    {
        var project = await projects.FindAsync(projectId, ct);
        var input = await BuildInputAsync(projectId, project.Name, project.RepoPath, ct);
        var rules = IntakeHeuristics.Suggest(input);

        if (llm.IsConfigured)
        {
            var answer = await llm.CompleteAsync("intake-suggest", projectId, SystemPrompt, IntakeHeuristics.Digest(input), ct);
            var draft = IntakeHeuristics.ParseLlmJson(answer);
            if (draft is not null)
            {
                // Rules fill any gap the model left.
                var merged = new IntakeDraft(draft.Audience, draft.CoreJob ?? rules.CoreJob, draft.OutOfScope, draft.TargetStack ?? rules.TargetStack);
                return new IntakeSuggestionDto(ToDto(merged), "llm", "Suggested by the AI from the README, manifests and analysis. Review before saving.");
            }
        }

        return new IntakeSuggestionDto(ToDto(rules), "rules",
            llm.IsConfigured
                ? "The AI answer could not be used, so these come from rules (README and manifests). Fill the empty fields."
                : "No LLM configured: suggested from the README and manifests by rules. Fill the empty fields.");
    }

    private async Task<RepoDigestInput> BuildInputAsync(int projectId, string name, string root, CancellationToken ct)
    {
        string? readme = null;
        var readmeFile = Directory.Exists(root)
            ? Directory.EnumerateFiles(root).FirstOrDefault(f => Path.GetFileName(f).StartsWith("README", StringComparison.OrdinalIgnoreCase))
            : null;
        if (readmeFile is not null) readme = await File.ReadAllTextAsync(readmeFile, ct);

        // Manifests at the root and one level down (monorepos: web/, src/X/).
        var manifests = new Dictionary<string, string>();
        foreach (var dir in new[] { root }.Concat(Directory.Exists(root) ? Directory.EnumerateDirectories(root).Where(d => !Path.GetFileName(d).StartsWith('.')) : []))
        {
            foreach (var file in Directory.EnumerateFiles(dir))
            {
                var fileName = Path.GetFileName(file);
                if ((ManifestNames.Contains(fileName) || fileName.EndsWith(".csproj")) && manifests.Count < 6 && new FileInfo(file).Length < 200_000)
                    manifests[Path.GetRelativePath(root, file).Replace('\\', '/')] = await File.ReadAllTextAsync(file, ct);
            }
        }

        var report = await analysis.FindLatestAsync(projectId, ct);
        var languages = report?.Languages ?? scanner.Scan(root).Facts.Languages.ToDictionary();
        var central = (await analysis.CentralFilesAsync(projectId, 5, ct)).Select(n => n.Path).ToList();
        var findings = report?.Findings.Select(f => f.Title).Distinct().ToList() ?? [];

        return new RepoDigestInput(Path.GetFileName(root.TrimEnd('/', '\\')) is { Length: > 0 } folder ? folder : name,
            readme, manifests, languages, central, findings);
    }

    private static IntakeDto ToDto(IntakeDraft d) => new(d.Audience, d.CoreJob, d.OutOfScope, d.TargetStack);
}
