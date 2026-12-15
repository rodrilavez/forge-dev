using Forge.Core.Rules;
using Forge.Infrastructure.Contracts;
using Forge.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Forge.Infrastructure.Services;

public class LifecycleService(ForgeDbContext db)
{
    public async Task<LifecycleDto> GetAsync(int projectId, CancellationToken ct = default)
    {
        var project = await db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == projectId, ct)
            ?? throw new NotFoundException($"Project {projectId} not found.");
        var gates = await db.GateItems.AsNoTracking().Where(g => g.ProjectId == projectId).OrderBy(g => g.Id).ToListAsync(ct);
        return new LifecycleDto(
            project.Phase,
            PhaseGates.CanAdvance(project.Phase, gates),
            PhaseGates.Pending(project.Phase, gates).ToList(),
            gates.Select(g => g.ToDto()).ToList());
    }

    /// <summary>Manual gate items only; automatic ones are driven by events.</summary>
    public async Task<LifecycleDto> SetManualAsync(int projectId, int gateId, bool isDone, CancellationToken ct = default)
    {
        var gate = await db.GateItems.FirstOrDefaultAsync(g => g.Id == gateId && g.ProjectId == projectId, ct)
            ?? throw new NotFoundException($"Gate item {gateId} not found in project {projectId}.");
        if (gate.IsAutomatic)
            throw new ValidationException($"'{gate.Description}' is completed automatically by Forge and cannot be changed by hand.");
        gate.IsDone = isDone;
        await db.SaveChangesAsync(ct);
        return await GetAsync(projectId, ct);
    }

    public async Task<LifecycleDto> AdvanceAsync(int projectId, CancellationToken ct = default)
    {
        var project = await db.Projects.FirstOrDefaultAsync(p => p.Id == projectId, ct)
            ?? throw new NotFoundException($"Project {projectId} not found.");
        var gates = await db.GateItems.Where(g => g.ProjectId == projectId).ToListAsync(ct);
        if (!PhaseGates.CanAdvance(project.Phase, gates))
        {
            var pending = PhaseGates.Pending(project.Phase, gates);
            throw new ConflictException(pending.Count == 0
                ? $"{project.Phase} is the final phase."
                : $"Gate for {project.Phase} is not complete. Pending: {string.Join("; ", pending)}.");
        }
        project.Phase = PhaseGates.Next(project.Phase);
        await db.SaveChangesAsync(ct);
        return await GetAsync(projectId, ct);
    }

    public async Task SetAutomaticAsync(int projectId, string code, bool isDone, CancellationToken ct = default)
    {
        var gate = await db.GateItems.FirstOrDefaultAsync(g => g.ProjectId == projectId && g.Code == code, ct);
        if (gate is null || gate.IsDone == isDone) return;
        gate.IsDone = isDone;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Marks every manual item of a phase as done. Only called after an explicit human approval.</summary>
    public async Task ApproveManualItemsAsync(int projectId, Forge.Core.Enums.Phase phase, CancellationToken ct = default)
    {
        var items = await db.GateItems.Where(g => g.ProjectId == projectId && g.Phase == phase && !g.IsAutomatic).ToListAsync(ct);
        foreach (var item in items) item.IsDone = true;
        await db.SaveChangesAsync(ct);
    }

    public async Task RecalculateBuildGateAsync(int projectId, CancellationToken ct = default)
    {
        var tickets = await db.Tickets.AsNoTracking().Where(t => t.ProjectId == projectId).ToListAsync(ct);
        await SetAutomaticAsync(projectId, PhaseGates.BuildTickets, PhaseGates.BuildTicketsDone(tickets), ct);
    }
}
