using System.Text;
using Forge.Core.Entities;
using Forge.Infrastructure.Contracts;
using Forge.Infrastructure.Data;
using Forge.Infrastructure.Llm;
using Microsoft.EntityFrameworkCore;

namespace Forge.Infrastructure.Services;

/// <summary>
/// Per-project chat. Every answer is grounded in Forge's own data about the project (intake, phase, findings,
/// central files, tickets) instead of the raw repository, so each message costs few tokens.
/// </summary>
public class ChatService(ForgeDbContext db, ProjectService projects, AnalysisService analysis, LifecycleService lifecycle, ILlmClient llm)
{
    private const int HistoryTurns = 10;

    public async Task<List<ChatMessageDto>> HistoryAsync(int projectId, CancellationToken ct = default) =>
        (await db.ChatMessages.AsNoTracking().Where(m => m.ProjectId == projectId).OrderByDescending(m => m.Id).Take(100).ToListAsync(ct))
        .OrderBy(m => m.Id).Select(ToDto).ToList();

    public async Task ClearAsync(int projectId, CancellationToken ct = default) =>
        await db.ChatMessages.Where(m => m.ProjectId == projectId).ExecuteDeleteAsync(ct);

    public async Task<ChatReplyDto> SendAsync(int projectId, string message, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(message)) throw new ValidationException("Message is empty.");
        var project = await projects.FindAsync(projectId, ct);
        if (!llm.IsConfigured)
            return new ChatReplyDto(false, null, null,
                "The project chat needs a server-side LLM. Set Llm:Provider, Llm:Model and Llm:ApiKey with dotnet user-secrets (see README) and restart Forge. " +
                "Meanwhile you can chat about the project from Claude Code or Cursor through the Forge MCP server.");

        var system = await SystemPromptAsync(project, ct);
        var recent = (await db.ChatMessages.AsNoTracking().Where(m => m.ProjectId == projectId)
            .OrderByDescending(m => m.Id).Take(HistoryTurns).ToListAsync(ct)).OrderBy(m => m.Id);
        var prompt = new StringBuilder();
        foreach (var m in recent) prompt.AppendLine($"{(m.Role == "user" ? "User" : "Assistant")}: {m.Content}").AppendLine();
        prompt.AppendLine($"User: {message.Trim()}").AppendLine().Append("Assistant:");

        var answer = await llm.CompleteAsync("chat", projectId, system, prompt.ToString(), ct);
        if (answer is null)
            return new ChatReplyDto(true, null, null, "The LLM call failed. Check the Forge console for the error and try again.");

        var user = new ChatMessage { ProjectId = projectId, Role = "user", Content = message.Trim() };
        var assistant = new ChatMessage { ProjectId = projectId, Role = "assistant", Content = answer.Trim() };
        db.ChatMessages.AddRange(user, assistant);
        await db.SaveChangesAsync(ct);
        return new ChatReplyDto(true, ToDto(user), ToDto(assistant), null);
    }

    private async Task<string> SystemPromptAsync(Project project, CancellationToken ct)
    {
        var report = await analysis.FindLatestAsync(project.Id, ct);
        var central = await analysis.CentralFilesAsync(project.Id, 5, ct);
        var state = await lifecycle.GetAsync(project.Id, ct);
        var tickets = await db.Tickets.AsNoTracking().Include(t => t.Reviewer).Where(t => t.ProjectId == project.Id)
            .OrderBy(t => t.Number).Take(40).ToListAsync(ct);

        var sb = new StringBuilder()
            .AppendLine($"You are the AI engineer assistant of the project '{project.Name}' inside Forge, an AI engineering hub.")
            .AppendLine("Answer concisely and concretely, using the project facts below. If something is not in the facts, say so instead of guessing.")
            .AppendLine("Recommend professional practice: small tickets, tests, reviews, and respecting the lifecycle gates.")
            .AppendLine()
            .AppendLine("PROJECT FACTS")
            .AppendLine($"- Users: {project.Audience ?? "unknown"} | Core job: {project.CoreJob ?? "unknown"} | Out of scope: {project.OutOfScope ?? "unknown"} | Stack: {project.TargetStack ?? "unknown"}")
            .AppendLine($"- Build mode: {project.Mode} | Phase: {state.Phase} | Pending gate items: {(state.Pending.Count == 0 ? "none" : string.Join("; ", state.Pending))}");
        if (report is not null)
        {
            sb.AppendLine($"- Repository: {report.FileCount} files; languages {string.Join(", ", report.Languages.Select(l => $"{l.Key} {l.Value}"))}; tests {(report.HasTests ? "yes" : "no")}; CI {(report.HasCi ? "yes" : "no")}");
            foreach (var f in report.Findings.Take(12)) sb.AppendLine($"- Finding [{f.Severity}] {f.Title}{(f.FilePath is null ? "" : $" ({f.FilePath})")}");
        }
        if (central.Count > 0) sb.AppendLine($"- Central files: {string.Join(", ", central.Select(c => $"{c.Path} (imported by {c.FanIn})"))}");
        foreach (var t in tickets) sb.AppendLine($"- Ticket {t.Key} [{t.Status}, {t.Phase}, {t.RequiredSkill}{(t.Reviewer is null ? "" : $", reviewer {t.Reviewer.Name}")}]: {t.Title}");
        return sb.ToString();
    }

    private static ChatMessageDto ToDto(ChatMessage m) => new(m.Id, m.Role, m.Content, m.CreatedAt);
}
