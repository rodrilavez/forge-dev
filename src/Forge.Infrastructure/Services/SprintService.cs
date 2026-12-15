using Forge.Core.Entities;
using Forge.Core.Enums;
using Forge.Infrastructure.Contracts;
using Forge.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Forge.Infrastructure.Services;

public class SprintService(ForgeDbContext db)
{
    public async Task<List<SprintDto>> ListAsync(int projectId, CancellationToken ct = default) =>
        (await db.Sprints.AsNoTracking().Where(s => s.ProjectId == projectId).OrderBy(s => s.StartDate).ToListAsync(ct))
        .Select(s => s.ToDto()).ToList();

    public async Task<SprintDto> CreateAsync(int projectId, CreateSprintRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name)) throw new ValidationException("Name is required.");
        if (request.EndDate < request.StartDate) throw new ValidationException("End date must be on or after the start date.");
        if (!await db.Projects.AnyAsync(p => p.Id == projectId, ct)) throw new NotFoundException($"Project {projectId} not found.");

        var sprint = new Sprint
        {
            ProjectId = projectId, Name = request.Name.Trim(), Goal = request.Goal?.Trim() ?? "",
            StartDate = request.StartDate, EndDate = request.EndDate,
        };
        db.Sprints.Add(sprint);
        await db.SaveChangesAsync(ct);
        return sprint.ToDto();
    }

    /// <summary>Kanban columns. With a sprint id, only that sprint's tickets.</summary>
    public async Task<BoardDto> BoardAsync(int projectId, int? sprintId, CancellationToken ct = default)
    {
        var query = db.Tickets.AsNoTracking().Include(t => t.Author).Include(t => t.Reviewer).Where(t => t.ProjectId == projectId);
        if (sprintId is not null) query = query.Where(t => t.SprintId == sprintId);
        var tickets = await query.OrderBy(t => t.Number).ToListAsync(ct);

        var columns = Enum.GetValues<TicketStatus>()
            .Select(status => new BoardColumnDto(status, tickets.Where(t => t.Status == status).Select(t => t.ToDto()).ToList()))
            .ToList();
        return new BoardDto(sprintId, columns);
    }
}
