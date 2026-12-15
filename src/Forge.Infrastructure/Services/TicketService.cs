using Forge.Core.Entities;
using Forge.Core.Enums;
using Forge.Core.Rules;
using Forge.Infrastructure.Contracts;
using Forge.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Forge.Infrastructure.Services;

public class TicketService(ForgeDbContext db, LifecycleService lifecycle)
{
    private IQueryable<Ticket> Tickets => db.Tickets.Include(t => t.Author).Include(t => t.Reviewer);

    public async Task<List<TicketDto>> ListAsync(int projectId, CancellationToken ct = default) =>
        (await Tickets.AsNoTracking().Where(t => t.ProjectId == projectId).OrderBy(t => t.Number).ToListAsync(ct))
        .Select(t => t.ToDto()).ToList();

    public async Task<TicketDto> CreateAsync(int projectId, CreateTicketRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Title)) throw new ValidationException("Title is required.");
        if (request.RequiredSkill == SkillArea.None) throw new ValidationException("A review skill is required.");
        if (!await db.Projects.AnyAsync(p => p.Id == projectId, ct)) throw new NotFoundException($"Project {projectId} not found.");

        var ticket = await AddAsync(projectId, request.Title.Trim(), request.Description ?? "", request.Phase,
            request.RequiredSkill, request.AuthorId, request.SprintId, ct);
        await db.SaveChangesAsync(ct);
        await lifecycle.RecalculateBuildGateAsync(projectId, ct);
        return (await LoadAsync(ticket.Id, ct)).ToDto();
    }

    /// <summary>Adds a ticket with the next per-project number. Caller saves.</summary>
    public async Task<Ticket> AddAsync(int projectId, string title, string description, Phase phase, SkillArea skill,
        int? authorId = null, int? sprintId = null, CancellationToken ct = default)
    {
        var tracked = db.Tickets.Local.Where(t => t.ProjectId == projectId).Select(t => t.Number).DefaultIfEmpty(0).Max();
        var stored = await db.Tickets.Where(t => t.ProjectId == projectId).MaxAsync(t => (int?)t.Number, ct) ?? 0;
        var ticket = new Ticket
        {
            ProjectId = projectId, Number = Math.Max(tracked, stored) + 1, Title = title, Description = description,
            Phase = phase, RequiredSkill = skill, AuthorId = authorId, SprintId = sprintId,
        };
        db.Tickets.Add(ticket);
        return ticket;
    }

    public async Task<StatusChangeResultDto> ChangeStatusAsync(int ticketId, TicketStatus to, CancellationToken ct = default)
    {
        var ticket = await LoadAsync(ticketId, ct);
        if (!TicketWorkflow.CanMove(ticket.Status, to))
            throw new ConflictException($"{ticket.Key} cannot move from {ticket.Status} to {to}. " +
                "Allowed: Todo→InProgress→InReview→Done, or InReview→InProgress.");

        var message = $"{ticket.Key} moved to {to}.";
        if (to == TicketStatus.InReview)
        {
            var members = await db.TeamMembers.Where(m => m.ProjectId == ticket.ProjectId).ToListAsync(ct);
            var open = await OpenReviewsAsync(ticket.ProjectId, ct);
            var reviewer = ReviewerAssignment.Pick(members, ticket.RequiredSkill, ticket.AuthorId, open);
            ticket.Reviewer = reviewer;
            ticket.ReviewerId = reviewer?.Id;
            message += reviewer is null
                ? $" No team member with the {ticket.RequiredSkill} skill (other than the author) is available to review."
                : $" Reviewer assigned automatically: {reviewer.Name} ({ticket.RequiredSkill}, {open.GetValueOrDefault(reviewer.Id)} open review(s) before this one).";
        }

        ticket.Status = to;
        await db.SaveChangesAsync(ct);
        await lifecycle.RecalculateBuildGateAsync(ticket.ProjectId, ct);
        return new StatusChangeResultDto(ticket.ToDto(), message);
    }

    public async Task<TicketDto> SetSprintAsync(int ticketId, int? sprintId, CancellationToken ct = default)
    {
        var ticket = await LoadAsync(ticketId, ct);
        if (sprintId is not null && !await db.Sprints.AnyAsync(s => s.Id == sprintId && s.ProjectId == ticket.ProjectId, ct))
            throw new ValidationException($"Sprint {sprintId} does not belong to this project.");
        ticket.SprintId = sprintId;
        await db.SaveChangesAsync(ct);
        return ticket.ToDto();
    }

    public async Task<NextTaskDto> NextAsync(int projectId, CancellationToken ct = default)
    {
        var project = await db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == projectId, ct)
            ?? throw new NotFoundException($"Project {projectId} not found.");

        // Work already started comes first, then the oldest ticket of the current phase.
        var next = await Tickets.AsNoTracking()
            .Where(t => t.ProjectId == projectId && t.Phase == project.Phase
                        && (t.Status == TicketStatus.Todo || t.Status == TicketStatus.InProgress))
            .OrderByDescending(t => t.Status == TicketStatus.InProgress)
            .ThenBy(t => t.Number)
            .FirstOrDefaultAsync(ct);

        if (next is not null)
            return new NextTaskDto(next.ToDto(), project.Mode, project.Phase, ModeGuidance.For(project.Mode, next));

        var lifecycleState = await lifecycle.GetAsync(projectId, ct);
        var guidance = lifecycleState.Pending.Count > 0
            ? $"No open tickets in {project.Phase}. To pass the {project.Phase} gate, complete: {string.Join("; ", lifecycleState.Pending)}."
            : project.Phase == Phase.Operate
                ? "The project is in Operate, the final phase. Monitor it and plan the next iteration."
                : $"The {project.Phase} gate is complete. Advance the lifecycle to {PhaseGates.Next(project.Phase)}.";
        return new NextTaskDto(null, project.Mode, project.Phase, guidance);
    }

    public async Task<Ticket> LoadAsync(int ticketId, CancellationToken ct = default) =>
        await Tickets.FirstOrDefaultAsync(t => t.Id == ticketId, ct)
        ?? throw new NotFoundException($"Ticket {ticketId} not found.");

    public async Task<Dictionary<int, int>> OpenReviewsAsync(int projectId, CancellationToken ct = default) =>
        await db.Tickets
            .Where(t => t.ProjectId == projectId && t.Status == TicketStatus.InReview && t.ReviewerId != null)
            .GroupBy(t => t.ReviewerId!.Value)
            .Select(g => new { MemberId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.MemberId, x => x.Count, ct);
}
