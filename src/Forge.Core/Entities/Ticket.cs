using Forge.Core.Enums;

namespace Forge.Core.Entities;

public class Ticket
{
    public int Id { get; set; }
    public int ProjectId { get; set; }

    /// <summary>Per-project sequential number, shown as T-{Number}.</summary>
    public int Number { get; set; }
    public required string Title { get; set; }
    public string Description { get; set; } = "";
    public Phase Phase { get; set; }
    public TicketStatus Status { get; set; } = TicketStatus.Todo;
    public SkillArea RequiredSkill { get; set; }

    public int? AuthorId { get; set; }
    public TeamMember? Author { get; set; }
    public int? ReviewerId { get; set; }
    public TeamMember? Reviewer { get; set; }
    public int? SprintId { get; set; }
    public Sprint? Sprint { get; set; }

    public string Key => $"T-{Number}";
}
