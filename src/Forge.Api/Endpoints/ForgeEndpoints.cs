using Forge.Core.Enums;
using Forge.Infrastructure.Contracts;
using Forge.Infrastructure.Services;
using Forge.Infrastructure.Skills;

namespace Forge.Api.Endpoints;

/// <summary>
/// REST front door. Every handler is one line: call a service, return the result.
/// Routes and shapes follow docs/openapi.yaml.
/// </summary>
public static class ForgeEndpoints
{
    public record ModeRequest(BuildMode Mode);
    public record GateRequest(bool IsDone);
    public record StatusRequest(TicketStatus Status);
    public record SprintAssignment(int? SprintId);

    public static void MapForgeEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api");
        api.MapGet("/health", () => Results.Ok(new { status = "ok" })).WithTags("Health");

        var projects = api.MapGroup("/projects").WithTags("Projects");
        projects.MapGet("/", (ProjectService s, CancellationToken ct) => s.ListAsync(ct));
        projects.MapPost("/", async (CreateProjectRequest r, ProjectService s, CancellationToken ct) =>
        {
            var created = await s.CreateAsync(r, ct);
            return Results.Created($"/api/projects/{created.Id}", created);
        });
        projects.MapGet("/{projectId:int}", (int projectId, ProjectService s, CancellationToken ct) => s.GetAsync(projectId, ct));
        projects.MapPut("/{projectId:int}/intake", (int projectId, IntakeDto r, ProjectService s, CancellationToken ct) => s.SaveIntakeAsync(projectId, r, ct));
        projects.MapPost("/{projectId:int}/intake/suggest", (int projectId, IntakeSuggestionService s, CancellationToken ct) => s.SuggestAsync(projectId, ct));
        projects.MapPost("/{projectId:int}/auto-setup", (int projectId, bool? approveReviews, AutoSetupService s, CancellationToken ct) =>
            s.RunAsync(projectId, approveReviews ?? false, ct));
        projects.MapPut("/{projectId:int}/mode", (int projectId, ModeRequest r, ProjectService s, CancellationToken ct) => s.SetModeAsync(projectId, r.Mode, ct));

        var analysis = api.MapGroup("/").WithTags("Analysis");
        analysis.MapPost("/projects/{projectId:int}/analysis", async (int projectId, AnalysisService s, CancellationToken ct) =>
        {
            var job = await s.QueueAsync(projectId, ct);
            return Results.Accepted($"/api/analysis-jobs/{job.Id}", job);
        });
        analysis.MapGet("/projects/{projectId:int}/analysis", (int projectId, AnalysisService s, CancellationToken ct) => s.GetLatestAsync(projectId, ct));
        analysis.MapGet("/analysis-jobs/{jobId:guid}", (Guid jobId, AnalysisService s, CancellationToken ct) => s.GetJobAsync(jobId, ct));
        analysis.MapGet("/projects/{projectId:int}/code-graph", (int projectId, string? path, int? top, AnalysisService s, CancellationToken ct) =>
            s.GetGraphAsync(projectId, path, top ?? 10, ct));

        var context = api.MapGroup("/projects/{projectId:int}/context").WithTags("Context");
        context.MapPost("/preview", (int projectId, ContextService s, CancellationToken ct) => s.PreviewAsync(projectId, ct));
        context.MapPost("/apply", (int projectId, ContextService s, CancellationToken ct) => s.ApplyAsync(projectId, ct));

        var lifecycle = api.MapGroup("/projects/{projectId:int}").WithTags("Lifecycle");
        lifecycle.MapGet("/lifecycle", (int projectId, LifecycleService s, CancellationToken ct) => s.GetAsync(projectId, ct));
        lifecycle.MapPost("/lifecycle/advance", (int projectId, LifecycleService s, CancellationToken ct) => s.AdvanceAsync(projectId, ct));
        lifecycle.MapPut("/gates/{gateId:int}", (int projectId, int gateId, GateRequest r, LifecycleService s, CancellationToken ct) =>
            s.SetManualAsync(projectId, gateId, r.IsDone, ct));

        var tickets = api.MapGroup("/").WithTags("Tickets");
        tickets.MapGet("/projects/{projectId:int}/tickets", (int projectId, TicketService s, CancellationToken ct) => s.ListAsync(projectId, ct));
        tickets.MapPost("/projects/{projectId:int}/tickets", async (int projectId, CreateTicketRequest r, TicketService s, CancellationToken ct) =>
        {
            var created = await s.CreateAsync(projectId, r, ct);
            return Results.Created($"/api/tickets/{created.Id}", created);
        });
        tickets.MapGet("/projects/{projectId:int}/next-task", (int projectId, TicketService s, CancellationToken ct) => s.NextAsync(projectId, ct));
        tickets.MapPatch("/tickets/{ticketId:int}/status", (int ticketId, StatusRequest r, TicketService s, CancellationToken ct) =>
            s.ChangeStatusAsync(ticketId, r.Status, ct));
        tickets.MapPut("/tickets/{ticketId:int}/sprint", (int ticketId, SprintAssignment r, TicketService s, CancellationToken ct) =>
            s.SetSprintAsync(ticketId, r.SprintId, ct));
        tickets.MapPost("/tickets/{ticketId:int}/review", (int ticketId, string? skill, string? mode, ReviewService s, CancellationToken ct) =>
            s.ReviewAsync(ticketId, skill, mode ?? "host", ct));

        var team = api.MapGroup("/").WithTags("Team");
        team.MapGet("/projects/{projectId:int}/team", (int projectId, TeamService s, CancellationToken ct) => s.ListAsync(projectId, ct));
        team.MapPost("/projects/{projectId:int}/team", async (int projectId, CreateMemberRequest r, TeamService s, CancellationToken ct) =>
        {
            var created = await s.AddAsync(projectId, r, ct);
            return Results.Created($"/api/team/{created.Id}", created);
        });
        team.MapDelete("/team/{memberId:int}", async (int memberId, TeamService s, CancellationToken ct) =>
        {
            await s.RemoveAsync(memberId, ct);
            return Results.NoContent();
        });

        var sprints = api.MapGroup("/projects/{projectId:int}").WithTags("Sprints");
        sprints.MapGet("/sprints", (int projectId, SprintService s, CancellationToken ct) => s.ListAsync(projectId, ct));
        sprints.MapPost("/sprints", async (int projectId, CreateSprintRequest r, SprintService s, CancellationToken ct) =>
        {
            var created = await s.CreateAsync(projectId, r, ct);
            return Results.Created($"/api/projects/{projectId}/sprints/{created.Id}", created);
        });
        sprints.MapGet("/board", (int projectId, int? sprintId, SprintService s, CancellationToken ct) => s.BoardAsync(projectId, sprintId, ct));

        api.MapGet("/projects/{projectId:int}/usage", (int projectId, UsageService s, CancellationToken ct) => s.GetAsync(projectId, ct)).WithTags("Usage");

        var review = api.MapGroup("/projects/{projectId:int}/review").WithTags("Review");
        review.MapGet("/", (int projectId, ProjectReviewService s, CancellationToken ct) => s.GetAsync(projectId, ct));
        review.MapPost("/report", (int projectId, ProjectReviewService s, CancellationToken ct) => s.WriteReportAsync(projectId, ct));

        var chat = api.MapGroup("/projects/{projectId:int}/chat").WithTags("Chat");
        chat.MapGet("/", (int projectId, ChatService s, CancellationToken ct) => s.HistoryAsync(projectId, ct));
        chat.MapPost("/", (int projectId, ChatRequest r, ChatService s, CancellationToken ct) => s.SendAsync(projectId, r.Message, ct));
        chat.MapDelete("/", async (int projectId, ChatService s, CancellationToken ct) =>
        {
            await s.ClearAsync(projectId, ct);
            return Results.NoContent();
        });

        var skills = api.MapGroup("/skills").WithTags("Skills");
        skills.MapGet("/", (SkillCatalog c) => c.List());
        skills.MapGet("/{name}", (string name, SkillCatalog c) => c.Get(name));
    }
}
