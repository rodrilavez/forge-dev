using Forge.Core.Entities;
using Forge.Core.Enums;
using Forge.Core.Rules;
using Forge.Infrastructure.Contracts;
using Forge.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Forge.Infrastructure.Services;

public class ProjectService(ForgeDbContext db, LifecycleService lifecycle, Forge.Infrastructure.Llm.ILlmClient llm)
{
    public async Task<List<ProjectSummaryDto>> ListAsync(CancellationToken ct = default) =>
        (await db.Projects.AsNoTracking().OrderBy(p => p.Id).ToListAsync(ct)).Select(p => p.ToSummary()).ToList();

    public async Task<ProjectDetailDto> GetAsync(int id, CancellationToken ct = default)
    {
        var p = await FindAsync(id, ct);
        var hasAnalysis = await db.AnalysisReports.AnyAsync(r => r.ProjectId == id, ct);
        var tickets = await db.Tickets.CountAsync(t => t.ProjectId == id, ct);
        var context = await db.GateItems.AnyAsync(g => g.ProjectId == id && g.Code == PhaseGates.Context && g.IsDone, ct);
        var sprints = await db.Sprints.CountAsync(s => s.ProjectId == id, ct);
        return new ProjectDetailDto(p.Id, p.Name, p.RepoPath, p.Phase, p.Mode, p.ToIntake(), hasAnalysis, tickets,
            p.HasIntake, context, sprints, llm.IsConfigured);
    }

    public async Task<ProjectDetailDto> CreateAsync(CreateProjectRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name)) throw new ValidationException("Name is required.");
        if (string.IsNullOrWhiteSpace(request.RepoPath)) throw new ValidationException("Repository path is required.");
        var path = Path.GetFullPath(request.RepoPath.Trim());
        if (!Directory.Exists(path)) throw new ValidationException($"Folder does not exist: {path}");

        var project = new Project { Name = request.Name.Trim(), RepoPath = path };
        db.Projects.Add(project);
        await db.SaveChangesAsync(ct);

        db.GateItems.AddRange(PhaseGates.DefaultChecklist(project.Id));
        await db.SaveChangesAsync(ct);
        return await GetAsync(project.Id, ct);
    }

    public async Task<ProjectDetailDto> SaveIntakeAsync(int id, IntakeDto intake, CancellationToken ct = default)
    {
        var p = await FindAsync(id, ct);
        p.Audience = intake.Audience?.Trim();
        p.CoreJob = intake.CoreJob?.Trim();
        p.OutOfScope = intake.OutOfScope?.Trim();
        p.TargetStack = intake.TargetStack?.Trim();
        await db.SaveChangesAsync(ct);
        await lifecycle.SetAutomaticAsync(id, PhaseGates.Intake, p.HasIntake, ct);
        return await GetAsync(id, ct);
    }

    public async Task<ProjectDetailDto> SetModeAsync(int id, BuildMode mode, CancellationToken ct = default)
    {
        var p = await FindAsync(id, ct);
        p.Mode = mode;
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<Project> FindAsync(int id, CancellationToken ct = default) =>
        await db.Projects.FirstOrDefaultAsync(p => p.Id == id, ct)
        ?? throw new NotFoundException($"Project {id} not found.");
}
