using Forge.Core.Entities;
using Forge.Core.Enums;

namespace Forge.Core.Rules;

/// <summary>
/// Picks who reviews a ticket. Pure function: same input, same output, easy to unit test.
/// Rule: has the required skill → is not the author → fewest open reviews → alphabetical by name.
/// </summary>
public static class ReviewerAssignment
{
    public static TeamMember? Pick(
        IEnumerable<TeamMember> members,
        SkillArea requiredSkill,
        int? authorId,
        IReadOnlyDictionary<int, int> openReviewsByMember)
    {
        return members
            .Where(m => m.Has(requiredSkill))
            .Where(m => m.Id != authorId)
            .OrderBy(m => openReviewsByMember.GetValueOrDefault(m.Id))
            .ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();
    }
}
