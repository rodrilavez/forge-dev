using System.Text;
using Forge.Core.Enums;
using Forge.Infrastructure.Contracts;
using Forge.Infrastructure.Llm;
using Forge.Infrastructure.Skills;

namespace Forge.Infrastructure.Services;

/// <summary>
/// Skill-based reviews. Host mode returns checklist + context so Claude/Cursor reviews (no server tokens).
/// Server mode asks the configured LLM and returns its findings.
/// </summary>
public class ReviewService(TicketService tickets, AnalysisService analysis, SkillCatalog skills, ILlmClient llm)
{
    public async Task<ReviewResultDto> ReviewAsync(int ticketId, string? skillName, string mode, CancellationToken ct = default)
    {
        var ticket = await tickets.LoadAsync(ticketId, ct);
        var skill = skills.Get(string.IsNullOrWhiteSpace(skillName) ? DefaultSkill(ticket.RequiredSkill) : skillName);
        var report = await analysis.FindLatestAsync(ticket.ProjectId, ct);

        var context = new StringBuilder()
            .AppendLine($"Ticket {ticket.Key}: {ticket.Title}")
            .AppendLine($"Phase: {ticket.Phase} · Status: {ticket.Status} · Required review: {ticket.RequiredSkill}")
            .AppendLine($"Description: {ticket.Description}");
        var related = report?.Findings.Where(f => f.FilePath is not null && ticket.Description.Contains(f.FilePath)).ToList() ?? [];
        if (related.Count == 0 && report is not null)
            related = report.Findings.Where(f => AreaFor(ticket.RequiredSkill) == f.Area).ToList();
        if (related.Count > 0)
        {
            context.AppendLine("Related findings from Forge analysis:");
            foreach (var f in related) context.AppendLine($"- [{f.Severity}] {f.Title} — {f.Detail}{(f.FilePath is null ? "" : $" ({f.FilePath})")}");
        }

        if (!mode.Equals("server", StringComparison.OrdinalIgnoreCase))
            return new ReviewResultDto("host", skill.Name, skill.Content, context.ToString(),
                null);

        var findings = await llm.CompleteAsync($"review-{skill.Name}", ticket.ProjectId,
            "You are a strict senior reviewer. Apply the checklist to the ticket and context. " +
            "Return a Markdown list of concrete findings (severity, what, why, fix). If something cannot be verified, say so.",
            $"CHECKLIST:\n{skill.Content}\n\nCONTEXT:\n{context}", ct);

        return new ReviewResultDto("server", skill.Name, skill.Content, context.ToString(),
            findings ?? "Server-side review unavailable (no LLM configured or the call failed). Use host mode instead.");
    }

    private static string DefaultSkill(SkillArea area) => area switch
    {
        SkillArea.Security => "security",
        SkillArea.QA => "qa",
        SkillArea.Design or SkillArea.Frontend => "design",
        _ => "backend",
    };

    private static FindingArea? AreaFor(SkillArea area) => area switch
    {
        SkillArea.Security => FindingArea.Security,
        SkillArea.QA => FindingArea.Quality,
        SkillArea.Backend => FindingArea.Structure,
        _ => null,
    };
}
