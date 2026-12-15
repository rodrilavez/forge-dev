using Forge.Core.Entities;
using Forge.Core.Enums;

namespace Forge.Core.Rules;

/// <summary>Turns "the next ticket" into instructions that depend on the build mode.</summary>
public static class ModeGuidance
{
    private static readonly Dictionary<SkillArea, string> ConceptBySkill = new()
    {
        [SkillArea.Backend] = "Separation of concerns: keep data access, business rules and presentation in different layers, and test the rules without a database.",
        [SkillArea.Frontend] = "Components and state: one component per responsibility, state kept as close as possible to where it is used.",
        [SkillArea.QA] = "Unit testing with Arrange–Act–Assert: each test checks one behavior, has a descriptive name and does not depend on other tests.",
        [SkillArea.Security] = "Never trust input and never store secrets in code: validate at the boundary, use parameterized queries, read secrets from the environment.",
        [SkillArea.Design] = "Accessibility first: real buttons and labels, enough contrast, and every state designed (loading, empty, error).",
    };

    public static string For(BuildMode mode, Ticket ticket)
    {
        var header = $"{ticket.Key} · {ticket.Title} (phase {ticket.Phase}, review skill {ticket.RequiredSkill})";
        return mode switch
        {
            BuildMode.Autopilot =>
                $"{header}\nAutopilot: the coding agent implements this ticket from the spec. You review the diff, " +
                $"run the tests and move it to InReview; Forge assigns a {ticket.RequiredSkill} reviewer.",
            BuildMode.Guided =>
                $"{header}\nGuided: before writing code, learn the concept:\n  {Concept(ticket.RequiredSkill)}\n" +
                "Then implement it yourself in small steps. Ask the AI to explain, not to write the solution. " +
                "When the tests pass, move it to InReview for a skill-based review.",
            _ =>
                $"{header}\nManual: you implement it on your own. Forge only checks the gates: tests pass and the " +
                $"{ticket.RequiredSkill} review is done before it can be closed.",
        };
    }

    public static string Concept(SkillArea skill) =>
        ConceptBySkill.TryGetValue(skill, out var concept) ? concept : "Read the spec and the acceptance criteria before you start.";
}
