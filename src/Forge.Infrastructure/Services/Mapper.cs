using Forge.Core.Entities;
using Forge.Core.Enums;
using Forge.Infrastructure.Contracts;

namespace Forge.Infrastructure.Services;

/// <summary>Entity → DTO conversions in one place.</summary>
public static class Mapper
{
    public static ProjectSummaryDto ToSummary(this Project p) => new(p.Id, p.Name, p.RepoPath, p.Phase, p.Mode);

    public static IntakeDto ToIntake(this Project p) => new(p.Audience, p.CoreJob, p.OutOfScope, p.TargetStack);

    public static TicketDto ToDto(this Ticket t) => new(
        t.Id, t.Key, t.Title, t.Description, t.Phase, t.Status, t.RequiredSkill,
        t.AuthorId, t.Author?.Name, t.ReviewerId, t.Reviewer?.Name, t.SprintId);

    public static GateItemDto ToDto(this GateItem g) => new(g.Id, g.Phase, g.Code, g.Description, g.IsAutomatic, g.IsDone);

    public static FindingDto ToDto(this Finding f) => new(f.Area, f.Severity, f.Title, f.Detail, f.FilePath);

    public static AnalysisJobDto ToDto(this AnalysisJob j) => new(j.Id, j.ProjectId, j.Status, j.Error);

    public static SprintDto ToDto(this Sprint s) => new(s.Id, s.Name, s.Goal, s.StartDate, s.EndDate);

    public static List<SkillArea> Split(this SkillArea skills) =>
        Enum.GetValues<SkillArea>().Where(s => s != SkillArea.None && skills.HasFlag(s)).ToList();

    public static SkillArea Combine(this IEnumerable<SkillArea> skills) =>
        skills.Aggregate(SkillArea.None, (acc, s) => acc | s);
}
