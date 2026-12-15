using System.Text;
using Forge.Core.Entities;
using Forge.Core.Enums;

namespace Forge.Core.Rules;

public sealed record ContextFile(string Path, string Content);

public sealed record TicketDraft(string Title, string Description, Phase Phase, SkillArea Skill);

/// <summary>
/// Generates the context files an AI coding agent reads before touching the repository,
/// and the initial backlog derived from the analysis. Pure: input in, text out.
/// </summary>
public static class ContextTemplates
{
    public const string ClaudeMd = "CLAUDE.md";
    public const string Spec = "docs/spec.md";
    public const string Architecture = "docs/architecture.md";
    public const string Tasks = "docs/tasks.md";

    public static List<ContextFile> Build(
        Project project, AnalysisReport? report, IEnumerable<GraphNode> centralFiles,
        IReadOnlyList<TicketDraft> backlog, string? specOverride = null)
    {
        var central = centralFiles.ToList();
        return
        [
            new(ClaudeMd, BuildClaudeMd(project, report, central)),
            new(Spec, specOverride ?? BuildSpec(project)),
            new(Architecture, BuildArchitecture(report, central)),
            new(Tasks, BuildTasks(backlog)),
        ];
    }

    public static List<TicketDraft> Backlog(Project project, AnalysisReport? report)
    {
        var drafts = new List<TicketDraft>();
        if (report is not null)
        {
            var findings = report.Findings;
            if (findings.Any(f => f.Area == FindingArea.Security && f.Severity == Severity.High))
                drafts.Add(new("Remove hard-coded credentials",
                    "Move every committed secret to environment variables or a secret store, rotate them, and add the files to .gitignore. "
                    + "Files: " + string.Join(", ", findings.Where(f => f.Area == FindingArea.Security && f.Severity == Severity.High).Select(f => f.FilePath).Distinct()),
                    Phase.Build, SkillArea.Security));
            if (findings.Any(f => f.Title.StartsWith("SQL built")))
                drafts.Add(new("Use parameterized queries",
                    "Replace SQL string concatenation with parameters to prevent SQL injection.", Phase.Build, SkillArea.Security));
            if (findings.Any(f => f.Title.StartsWith("UI depends")))
                drafts.Add(new("Separate UI from data access",
                    "Introduce a service layer so presentation code never calls the database directly.", Phase.Build, SkillArea.Backend));
            if (!report.HasTests)
                drafts.Add(new("Add a test project and cover the core logic",
                    "Create the test project and write unit tests for the most central files first.", Phase.Build, SkillArea.QA));
            if (!report.HasReadme)
                drafts.Add(new("Write the README",
                    "Purpose, requirements, how to run, how to test.", Phase.Build, SkillArea.Backend));
            if (!report.HasGitignore)
                drafts.Add(new("Add .gitignore", "Ignore build output, dependencies and local config.", Phase.Build, SkillArea.Backend));
            if (!report.HasCi)
                drafts.Add(new("Add a CI pipeline", "Build and run the tests on every push and pull request.", Phase.Deploy, SkillArea.Backend));
        }
        if (!string.IsNullOrWhiteSpace(project.CoreJob))
            drafts.Add(new($"Implement the core job: {project.CoreJob}",
                "Deliver the main use case end to end, following docs/spec.md.", Phase.Build, SkillArea.Backend));
        return drafts;
    }

    private static string BuildClaudeMd(Project project, AnalysisReport? report, List<GraphNode> central)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# {project.Name} — instructions for AI agents").AppendLine();
        sb.AppendLine("Read this file before changing anything in this repository.").AppendLine();
        sb.AppendLine("## What this project is");
        sb.AppendLine($"- For: {Or(project.Audience)}");
        sb.AppendLine($"- Core job: {Or(project.CoreJob)}");
        sb.AppendLine($"- Out of scope: {Or(project.OutOfScope)}");
        sb.AppendLine($"- Target stack: {Or(project.TargetStack)}").AppendLine();
        if (report is not null)
        {
            sb.AppendLine("## Current state");
            sb.AppendLine($"- {report.FileCount} files, languages: {string.Join(", ", report.Languages.OrderByDescending(l => l.Value).Select(l => $"{l.Key} ({l.Value})"))}");
            sb.AppendLine($"- Tests: {YesNo(report.HasTests)} · README: {YesNo(report.HasReadme)} · CI: {YesNo(report.HasCi)}");
            if (central.Count > 0)
                sb.AppendLine($"- Most central files (change with care): {string.Join(", ", central.Select(c => $"`{c.Path}`"))}");
            sb.AppendLine();
        }
        sb.AppendLine("## How we work");
        sb.AppendLine($"- Build mode: **{project.Mode}**. {ModeRule(project.Mode)}");
        sb.AppendLine("- Spec first: read `docs/spec.md` and the ticket's acceptance criteria before writing code.");
        sb.AppendLine("- One ticket at a time from `docs/tasks.md`; small diffs; conventional commits.");
        sb.AppendLine("- Every change ships with tests. Never commit secrets.");
        sb.AppendLine("- When unsure, ask the human instead of guessing.").AppendLine();
        sb.AppendLine("## Agent team");
        sb.AppendLine("Subagents live in `.claude/agents/`: product-manager, architect, developer, qa-engineer, security-reviewer, code-reviewer.");
        sb.AppendLine("They coordinate through the Forge MCP server (tickets, code graph, reviews, gates). Only humans move tickets to Done.");
        return sb.ToString();
    }

    private static string BuildSpec(Project project)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# {project.Name} — Specification").AppendLine();
        sb.AppendLine("## Problem").AppendLine($"{Or(project.CoreJob)} — describe why this matters for the users.").AppendLine();
        sb.AppendLine("## Users").AppendLine($"- {Or(project.Audience)}").AppendLine();
        sb.AppendLine("## User stories");
        sb.AppendLine($"- As a user, I want to {Lower(Or(project.CoreJob))}, so that I can [benefit].");
        sb.AppendLine("  - Given [context], when [action], then [expected result].").AppendLine();
        sb.AppendLine("## Out of scope").AppendLine($"- {Or(project.OutOfScope)}").AppendLine();
        sb.AppendLine("## Constraints").AppendLine($"- Target stack: {Or(project.TargetStack)}");
        return sb.ToString();
    }

    private static string BuildArchitecture(AnalysisReport? report, List<GraphNode> central)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Architecture").AppendLine();
        sb.AppendLine("## Current state (from Forge analysis)");
        if (report is null)
        {
            sb.AppendLine("Run an analysis to fill this section.");
        }
        else
        {
            foreach (var f in report.Findings.Where(f => f.Area == FindingArea.Structure))
                sb.AppendLine($"- {f.Title}: {f.Detail}");
            if (central.Count > 0)
            {
                sb.AppendLine().AppendLine("Central files:");
                foreach (var c in central) sb.AppendLine($"- `{c.Path}` — imported by {c.FanIn}, imports {c.FanOut}");
            }
        }
        sb.AppendLine().AppendLine("## Target state");
        sb.AppendLine("- Presentation → Services (business rules) → Data access. Dependencies point inward.");
        sb.AppendLine("- Configuration and secrets from the environment.").AppendLine();
        sb.AppendLine("## Decisions (ADRs)");
        sb.AppendLine("- Record each important decision in `docs/adr/NNNN-title.md`: context, decision, consequences.");
        return sb.ToString();
    }

    private static string BuildTasks(IReadOnlyList<TicketDraft> backlog)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Tasks").AppendLine();
        sb.AppendLine("| # | Ticket | Phase | Review skill |").AppendLine("|---|---|---|---|");
        for (var i = 0; i < backlog.Count; i++)
            sb.AppendLine($"| T-{i + 1} | {backlog[i].Title} | {backlog[i].Phase} | {backlog[i].Skill} |");
        if (backlog.Count == 0) sb.AppendLine("| – | Run an analysis and answer the intake to generate tickets | – | – |");
        return sb.ToString();
    }

    private static string ModeRule(BuildMode mode) => mode switch
    {
        BuildMode.Autopilot => "Agents implement tickets; the human reviews every diff.",
        BuildMode.Guided => "The human writes the code. Agents explain concepts first and review; do not write the solution unless asked.",
        _ => "The human writes everything. Agents only answer questions and run reviews.",
    };

    private static string Or(string? value) => string.IsNullOrWhiteSpace(value) ? "[to be defined]" : value.Trim();
    private static string YesNo(bool value) => value ? "yes" : "no";
    private static string Lower(string value) => value.Length > 0 ? char.ToLowerInvariant(value[0]) + value[1..] : value;
}
