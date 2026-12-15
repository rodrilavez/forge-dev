using Forge.Core.Entities;
using Forge.Infrastructure.Contracts;
using Forge.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Forge.Infrastructure.Services;

public class TeamService(ForgeDbContext db, TicketService tickets)
{
    public async Task<List<TeamMemberDto>> ListAsync(int projectId, CancellationToken ct = default)
    {
        var members = await db.TeamMembers.AsNoTracking().Where(m => m.ProjectId == projectId).OrderBy(m => m.Name).ToListAsync(ct);
        var open = await tickets.OpenReviewsAsync(projectId, ct);
        return members.Select(m => new TeamMemberDto(m.Id, m.Name, m.Email, m.Skills.Split(), open.GetValueOrDefault(m.Id))).ToList();
    }

    /// <summary>A new member is eligible for review assignment immediately.</summary>
    public async Task<TeamMemberDto> AddAsync(int projectId, CreateMemberRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name)) throw new ValidationException("Name is required.");
        if (string.IsNullOrWhiteSpace(request.Email) || !request.Email.Contains('@')) throw new ValidationException("A valid email is required.");
        if (request.Skills is null || request.Skills.Count == 0) throw new ValidationException("At least one skill is required.");
        if (!await db.Projects.AnyAsync(p => p.Id == projectId, ct)) throw new NotFoundException($"Project {projectId} not found.");
        if (await db.TeamMembers.AnyAsync(m => m.ProjectId == projectId && m.Email == request.Email.Trim(), ct))
            throw new ConflictException($"{request.Email} is already on the team.");

        var member = new TeamMember
        {
            ProjectId = projectId, Name = request.Name.Trim(), Email = request.Email.Trim(), Skills = request.Skills.Combine(),
        };
        db.TeamMembers.Add(member);
        await db.SaveChangesAsync(ct);
        return new TeamMemberDto(member.Id, member.Name, member.Email, member.Skills.Split(), 0);
    }

    public async Task RemoveAsync(int memberId, CancellationToken ct = default)
    {
        var member = await db.TeamMembers.FindAsync([memberId], ct) ?? throw new NotFoundException($"Team member {memberId} not found.");
        db.TeamMembers.Remove(member);
        await db.SaveChangesAsync(ct);
    }
}
