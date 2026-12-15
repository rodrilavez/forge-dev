using Forge.Core.Rules;
using Forge.Infrastructure.Contracts;
using Forge.Infrastructure.Data;
using Forge.Infrastructure.Llm;
using Microsoft.EntityFrameworkCore;

namespace Forge.Infrastructure.Services;

/// <summary>Generates CLAUDE.md, spec, architecture, tasks and the agent team (.claude/agents) for the target repository.</summary>
public class ContextService(
    ForgeDbContext db,
    ProjectService projects,
    AnalysisService analysis,
    TicketService tickets,
    LifecycleService lifecycle,
    ILlmClient llm)
{
    private const string SpecSystemPrompt =
        "You are a senior product engineer. Write a concise software specification in Markdown with these sections: " +
        "Problem, Users, User stories (each with Given/When/Then acceptance criteria), Out of scope, Constraints. " +
        "Use only the facts given. Mark anything unknown as [to be defined]. No preamble.";

    public Task<ContextResultDto> PreviewAsync(int projectId, CancellationToken ct = default) => GenerateAsync(projectId, apply: false, ct);

    public Task<ContextResultDto> ApplyAsync(int projectId, CancellationToken ct = default) => GenerateAsync(projectId, apply: true, ct);

    private async Task<ContextResultDto> GenerateAsync(int projectId, bool apply, CancellationToken ct)
    {
        var project = await projects.FindAsync(projectId, ct);
        var report = await analysis.FindLatestAsync(projectId, ct);
        var central = await analysis.CentralFilesAsync(projectId, 5, ct);
        var backlog = ContextTemplates.Backlog(project, report);

        string? specDraft = null;
        if (llm.IsConfigured && project.HasIntake)
        {
            var prompt =
                $"Project: {project.Name}\nUsers: {project.Audience}\nCore job: {project.CoreJob}\n" +
                $"Out of scope: {project.OutOfScope}\nTarget stack: {project.TargetStack}\n" +
                $"Known problems from analysis: {string.Join("; ", report?.Findings.Select(f => f.Title) ?? [])}";
            specDraft = await llm.CompleteAsync("spec-draft", projectId, SpecSystemPrompt, prompt, ct);
        }

        var files = ContextTemplates.Build(project, report, central, backlog, specDraft);
        files.AddRange(AgentTeamTemplates.Files(project)); // the agent team the coding tool will run
        var created = 0;

        if (apply)
        {
            var root = Path.GetFullPath(project.RepoPath);
            foreach (var file in files)
            {
                var target = Path.GetFullPath(Path.Combine(root, file.Path));
                if (!target.StartsWith(root, StringComparison.Ordinal))
                    throw new ValidationException($"Refusing to write outside the repository: {file.Path}");
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                await File.WriteAllTextAsync(target, file.Content, ct);
            }

            if (!await db.Tickets.AnyAsync(t => t.ProjectId == projectId, ct))
            {
                foreach (var draft in backlog)
                    await tickets.AddAsync(projectId, draft.Title, draft.Description, draft.Phase, draft.Skill, ct: ct);
                created = backlog.Count;
                await db.SaveChangesAsync(ct);
                await lifecycle.RecalculateBuildGateAsync(projectId, ct);
            }

            await lifecycle.SetAutomaticAsync(projectId, PhaseGates.Context, true, ct);
        }

        return new ContextResultDto(apply, specDraft is not null, files.Select(f => new ContextFileDto(f.Path, f.Content)).ToList(), created);
    }
}
