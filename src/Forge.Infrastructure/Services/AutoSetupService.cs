using Forge.Core.Enums;
using Forge.Infrastructure.Contracts;
using Forge.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Forge.Infrastructure.Services;

/// <summary>
/// Automatic mode: takes a freshly connected repository to a ready sprint in one call.
/// Analysis → intake (suggested if empty) → context files + backlog → sprint → advance phases.
/// Human review gates (spec, architecture, API contract) are only ticked when the caller explicitly
/// says the human approved them; otherwise the run stops there and lists what is pending.
/// </summary>
public class AutoSetupService(
    ForgeDbContext db,
    ProjectService projects,
    AnalysisService analysis,
    IntakeSuggestionService intake,
    ContextService context,
    SprintService sprints,
    LifecycleService lifecycle)
{
    public async Task<AutoSetupResultDto> RunAsync(int projectId, bool approveReviews, CancellationToken ct = default)
    {
        var steps = new List<AutoStepDto>();
        var project = await projects.FindAsync(projectId, ct);

        // 1. Analysis (run directly: the caller is waiting for the whole pipeline anyway).
        await analysis.RunAsync(projectId, ct);
        var report = await analysis.GetLatestAsync(projectId, ct);
        steps.Add(new("Analysis", "done",
            $"{report.FileCount} files, {report.Findings.Count} findings ({report.Findings.Count(f => f.Severity == Severity.High)} high)."));

        // 2. Intake.
        if (project.HasIntake)
        {
            steps.Add(new("Intake", "skipped", "Already answered."));
        }
        else
        {
            var suggestion = await intake.SuggestAsync(projectId, ct);
            var i = suggestion.Intake;
            await projects.SaveIntakeAsync(projectId, new IntakeDto(
                i.Audience ?? "[to confirm] users of this project",
                i.CoreJob ?? "[to confirm] main job of this project",
                i.OutOfScope ?? "[to confirm]",
                i.TargetStack ?? "[to confirm]"), ct);
            steps.Add(new("Intake", "done", $"Filled from {(suggestion.Source == "llm" ? "the AI" : "rules")}. Review the answers marked [to confirm]."));
        }

        // 3. Context files, agent team and backlog.
        var ctx = await context.ApplyAsync(projectId, ct);
        steps.Add(new("Context", "done",
            $"Wrote {ctx.Files.Count} files (CLAUDE.md, spec, architecture, tasks, agent team). {ctx.TicketsCreated} tickets created."));

        // 4. Sprint with the Build backlog.
        var existing = await sprints.ListAsync(projectId, ct);
        int sprintId;
        if (existing.Count == 0)
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            sprintId = (await sprints.CreateAsync(projectId, new CreateSprintRequest("Sprint 1", "First iteration created by Forge automatic setup", today, today.AddDays(13)), ct)).Id;
        }
        else
        {
            sprintId = existing[^1].Id;
        }
        var unplanned = await db.Tickets
            .Where(t => t.ProjectId == projectId && t.SprintId == null && t.Phase == Phase.Build && t.Status == TicketStatus.Todo)
            .ToListAsync(ct);
        foreach (var t in unplanned) t.SprintId = sprintId;
        await db.SaveChangesAsync(ct);
        steps.Add(new("Sprint", "done", $"{unplanned.Count} Build tickets planned in the sprint."));

        // 5. Advance as far as the gates allow.
        var moved = new List<string>();
        while (true)
        {
            var state = await lifecycle.GetAsync(projectId, ct);
            if (state.Phase >= Phase.Build) break;
            if (!state.CanAdvance)
            {
                if (approveReviews && state.Phase is Phase.Spec or Phase.Design)
                {
                    await lifecycle.ApproveManualItemsAsync(projectId, state.Phase, ct);
                    moved.Add($"{state.Phase} reviews approved by the user");
                    continue;
                }
                break;
            }
            var next = await lifecycle.AdvanceAsync(projectId, ct);
            moved.Add($"→ {next.Phase}");
        }

        var final = await lifecycle.GetAsync(projectId, ct);
        steps.Add(final.Phase >= Phase.Build
            ? new("Lifecycle", "done", $"{string.Join(", ", moved)}. Ready to build: run the agent team or start a ticket.")
            : new("Lifecycle", "waiting",
                $"{(moved.Count > 0 ? string.Join(", ", moved) + ". " : "")}Stopped at {final.Phase}: needs a human review — {string.Join("; ", final.Pending)}."));

        return new AutoSetupResultDto(steps, final.Phase, final.Pending);
    }
}
