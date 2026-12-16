using Forge.Core.Enums;
using Forge.Core.Rules;
using Forge.Infrastructure.Contracts;
using Forge.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Forge.Infrastructure.Services;

/// <summary>Final review stage: before/after analysis, ticket summary and release readiness.</summary>
public class ProjectReviewService(ForgeDbContext db, ProjectService projects)
{
    public const string ReportPath = "docs/review.md";

    public async Task<ProjectReviewReport> GetAsync(int projectId, CancellationToken ct = default)
    {
        var project = await projects.FindAsync(projectId, ct);
        var reports = await db.AnalysisReports.AsNoTracking().Include(r => r.Findings)
            .Where(r => r.ProjectId == projectId).OrderBy(r => r.Id).ToListAsync(ct);
        var first = reports.FirstOrDefault();
        var latest = reports.LastOrDefault();
        var tickets = await db.Tickets.AsNoTracking().Include(t => t.Reviewer)
            .Where(t => t.ProjectId == projectId).OrderBy(t => t.Number).ToListAsync(ct);
        var tokens = await db.LlmUsages.Where(u => u.ProjectId == projectId).SumAsync(u => u.InputTokens + u.OutputTokens, ct);

        var (resolved, remaining, introduced) = first is null || latest is null
            ? ([], [], [])
            : ProjectReviewRules.Compare(first.Findings, latest.Findings);

        return new ProjectReviewReport(
            project.Name, project.Phase, project.Mode, DateTime.UtcNow,
            reports.Count, first?.CreatedAt, latest?.CreatedAt,
            resolved, remaining, introduced,
            Enum.GetValues<TicketStatus>().ToDictionary(s => s, s => tickets.Count(t => t.Status == s)),
            tickets.Select(t => new ReviewTicket(t.Key, t.Title, t.Status, t.Reviewer?.Name)).ToList(),
            ProjectReviewRules.Checks(latest, tickets),
            tokens);
    }

    /// <summary>Writes the review as docs/review.md into the repository (explicit action only).</summary>
    public async Task<ProjectReviewReport> WriteReportAsync(int projectId, CancellationToken ct = default)
    {
        var report = await GetAsync(projectId, ct);
        var project = await projects.FindAsync(projectId, ct);
        var root = Path.GetFullPath(project.RepoPath);
        var target = Path.GetFullPath(Path.Combine(root, ReportPath));
        if (!target.StartsWith(root, StringComparison.Ordinal)) throw new ValidationException("Refusing to write outside the repository.");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        await File.WriteAllTextAsync(target, ProjectReviewRules.Markdown(report), ct);
        return report;
    }
}
