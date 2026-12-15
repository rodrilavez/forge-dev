namespace Forge.Core.Enums;

/// <summary>Skills a team member has and the skill a ticket needs for review. Flags so a member can have several.</summary>
[Flags]
public enum SkillArea
{
    None = 0,
    Backend = 1,
    Frontend = 2,
    QA = 4,
    Security = 8,
    Design = 16
}
