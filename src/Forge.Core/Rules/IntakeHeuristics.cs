using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Forge.Core.Rules;

/// <summary>Suggested intake answers. Null means "could not infer, ask the human".</summary>
public sealed record IntakeDraft(string? Audience, string? CoreJob, string? OutOfScope, string? TargetStack);

/// <summary>What Forge reads from a repository to suggest the intake.</summary>
public sealed record RepoDigestInput(
    string ProjectName,
    string? Readme,
    IReadOnlyDictionary<string, string> Manifests,
    IReadOnlyDictionary<string, int> Languages,
    IReadOnlyList<string> CentralFiles,
    IReadOnlyList<string> FindingTitles);

/// <summary>
/// Suggests intake answers from a repository. Two paths: a compact digest for an LLM, and a rule-based
/// fallback that works with no LLM at all. Both pure.
/// </summary>
public static partial class IntakeHeuristics
{
    public const int MaxReadmeChars = 3000;
    public const int MaxManifestChars = 1500;

    /// <summary>Rule-based suggestion: stack from manifests and languages, core job from README or manifest description.</summary>
    public static IntakeDraft Suggest(RepoDigestInput input) =>
        new(Audience: null, CoreJob: CoreJob(input), OutOfScope: null, TargetStack: Stack(input));

    /// <summary>Compact text sent to the LLM: never the whole repository.</summary>
    public static string Digest(RepoDigestInput input)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Project folder name: {input.ProjectName}");
        sb.AppendLine($"Languages (files): {string.Join(", ", input.Languages.OrderByDescending(l => l.Value).Select(l => $"{l.Key} {l.Value}"))}");
        if (input.CentralFiles.Count > 0) sb.AppendLine($"Most central files: {string.Join(", ", input.CentralFiles)}");
        if (input.FindingTitles.Count > 0) sb.AppendLine($"Known problems: {string.Join("; ", input.FindingTitles)}");
        if (!string.IsNullOrWhiteSpace(input.Readme)) sb.AppendLine().AppendLine("README (truncated):").AppendLine(Truncate(input.Readme, MaxReadmeChars));
        foreach (var (name, content) in input.Manifests)
            sb.AppendLine().AppendLine($"{name} (truncated):").AppendLine(Truncate(content, MaxManifestChars));
        return sb.ToString();
    }

    /// <summary>Reads the LLM answer. Accepts a JSON object, also wrapped in a ```json fence. Null if unusable.</summary>
    public static IntakeDraft? ParseLlmJson(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');
        if (start < 0 || end <= start) return null;
        try
        {
            using var doc = JsonDocument.Parse(text[start..(end + 1)]);
            string? Get(string name) =>
                doc.RootElement.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(v.GetString())
                    ? v.GetString()!.Trim()
                    : null;
            var draft = new IntakeDraft(Get("audience"), Get("coreJob"), Get("outOfScope"), Get("targetStack"));
            return draft.CoreJob is null && draft.Audience is null && draft.TargetStack is null ? null : draft;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? CoreJob(RepoDigestInput input)
    {
        if (!string.IsNullOrWhiteSpace(input.Readme))
        {
            var paragraph = input.Readme.Replace("\r\n", "\n").Split("\n\n")
                .Select(p => p.Trim())
                .FirstOrDefault(p => p.Length > 20 && !p.StartsWith('#') && !p.StartsWith('!') && !p.StartsWith('[') && !p.StartsWith("```"));
            if (paragraph is not null) return Truncate(Regex.Replace(paragraph, @"\s+", " "), 200);
        }
        foreach (var content in input.Manifests.Values)
        {
            var m = DescriptionPattern().Match(content);
            var description = (m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value).Trim();
            if (m.Success && description.Length > 10) return description;
        }
        return null;
    }

    private static string? Stack(RepoDigestInput input)
    {
        var parts = new List<string>();
        var all = string.Join("\n", input.Manifests.Values).ToLowerInvariant();
        void AddIf(bool condition, string name) { if (condition && !parts.Contains(name)) parts.Add(name); }

        AddIf(all.Contains("\"next\""), "Next.js");
        AddIf(all.Contains("\"react\""), "React");
        AddIf(all.Contains("\"vue\""), "Vue");
        AddIf(all.Contains("@angular/core"), "Angular");
        AddIf(all.Contains("\"express\""), "Express");
        AddIf(input.Manifests.Keys.Any(k => k.EndsWith(".csproj")) && all.Contains("microsoft.net.sdk.web"), "ASP.NET Core");
        AddIf(all.Contains("spring-boot") || all.Contains("org.springframework"), "Spring Boot");
        AddIf(all.Contains("django"), "Django");
        AddIf(all.Contains("fastapi"), "FastAPI");
        AddIf(all.Contains("flask"), "Flask");

        // Languages complete the picture when no framework was recognized.
        foreach (var language in input.Languages.OrderByDescending(l => l.Value).Select(l => l.Key).Take(2))
            if (parts.Count < 2) AddIf(true, language);

        var dbSource = all + "\n" + (input.Readme ?? "").ToLowerInvariant();
        AddIf(dbSource.Contains("postgres"), "PostgreSQL");
        AddIf(dbSource.Contains("mysql"), "MySQL");
        AddIf(dbSource.Contains("sqlserver") || dbSource.Contains("sql server"), "SQL Server");
        AddIf(dbSource.Contains("sqlite"), "SQLite");
        AddIf(dbSource.Contains("mongodb"), "MongoDB");

        return parts.Count == 0 ? null : string.Join(" + ", parts);
    }

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max] + "…";

    [GeneratedRegex("""(?i)"description"\s*:\s*"([^"]+)"|<description>([^<]+)</description>""")]
    private static partial Regex DescriptionPattern();
}
