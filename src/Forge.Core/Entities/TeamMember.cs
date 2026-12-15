using Forge.Core.Enums;

namespace Forge.Core.Entities;

public class TeamMember
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public required string Name { get; set; }
    public required string Email { get; set; }
    public SkillArea Skills { get; set; }

    public bool Has(SkillArea skill) => skill != SkillArea.None && Skills.HasFlag(skill);
}
