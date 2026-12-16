using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using Forge.Core.Enums;
using Forge.Infrastructure.Contracts;
using Forge.Infrastructure.Services;
using ModelContextProtocol.Server;

namespace Forge.Api.Mcp;

/// <summary>
/// MCP front door. Each tool is a thin adapter over the same services the REST API uses.
/// Tools return compact JSON or a plain-text error, never an exception, so the model can recover.
/// </summary>
[McpServerToolType]
public static class ForgeTools
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    [McpServerTool(Name = "list_projects", ReadOnly = true), Description("List the projects registered in Forge with their id, phase and build mode. Call this first to get a projectId.")]
    public static Task<string> ListProjects(ProjectService projects, CancellationToken ct) =>
        Run(() => projects.ListAsync(ct));

    [McpServerTool(Name = "analyze_repo"), Description("Analyze a project's repository: languages, tests, README, CI, committed secrets, SQL injection risks, layering problems and the code graph. Waits for the result.")]
    public static Task<string> AnalyzeRepo(
        AnalysisService analysis,
        [Description("Project id from list_projects")] int projectId,
        CancellationToken ct) =>
        Run(async () =>
        {
            var job = await analysis.QueueAsync(projectId, ct);
            job = await analysis.WaitForJobAsync(job.Id, TimeSpan.FromSeconds(30), ct);
            if (job.Status == JobStatus.Failed) return (object)$"Analysis failed: {job.Error}";
            if (job.Status != JobStatus.Done) return $"Analysis still running (job {job.Id}). Call get_analysis in a few seconds.";
            return await analysis.GetLatestAsync(projectId, ct);
        });

    [McpServerTool(Name = "get_analysis", ReadOnly = true), Description("Get the latest analysis report of a project without running a new one.")]
    public static Task<string> GetAnalysis(AnalysisService analysis, [Description("Project id")] int projectId, CancellationToken ct) =>
        Run(() => analysis.GetLatestAsync(projectId, ct));

    [McpServerTool(Name = "query_code_graph", ReadOnly = true), Description(
        "Token-saving view of the codebase structure. Without 'path' returns the most central files (most imported). " +
        "With 'path' returns only that file's direct imports and the files that import it. Use this before opening files.")]
    public static Task<string> QueryCodeGraph(
        AnalysisService analysis,
        [Description("Project id")] int projectId,
        [Description("Optional file path (or its ending, e.g. 'db/Database.java')")] string? path = null,
        [Description("How many central files to return when no path is given")] int top = 10,
        CancellationToken ct = default) =>
        Run(() => analysis.GetGraphAsync(projectId, path, top, ct));

    [McpServerTool(Name = "generate_context"), Description(
        "Generate CLAUDE.md, docs/spec.md, docs/architecture.md and docs/tasks.md for the repository. " +
        "apply=false only previews. apply=true writes the files into the repository and creates backlog tickets.")]
    public static Task<string> GenerateContext(
        ContextService context,
        [Description("Project id")] int projectId,
        [Description("false = preview only (default), true = write files and create tickets")] bool apply = false,
        CancellationToken ct = default) =>
        Run(async () => apply ? await context.ApplyAsync(projectId, ct) : await context.PreviewAsync(projectId, ct));

    [McpServerTool(Name = "save_intake"), Description(
        "Save the project's intake answers (who it is for, the one core job, what is out of scope, target stack). " +
        "Ask the human for the answers first; never invent them. Completes the 'Intake answered' gate item.")]
    public static Task<string> SaveIntake(
        ProjectService projects,
        [Description("Project id")] int projectId,
        [Description("Who the product is for")] string audience,
        [Description("The one job it must do well")] string coreJob,
        [Description("What is out of scope for now")] string outOfScope,
        [Description("Target stack, e.g. React + ASP.NET Core + SQL")] string targetStack,
        CancellationToken ct) =>
        Run(() => projects.SaveIntakeAsync(projectId, new IntakeDto(audience, coreJob, outOfScope, targetStack), ct));

    [McpServerTool(Name = "advance_phase"), Description(
        "Move the project to the next lifecycle phase. Only succeeds when every gate item of the current phase is done; " +
        "otherwise returns the pending items. Manual gate items are ticked by humans in the Forge web app.")]
    public static Task<string> AdvancePhase(LifecycleService lifecycle, [Description("Project id")] int projectId, CancellationToken ct) =>
        Run(() => lifecycle.AdvanceAsync(projectId, ct));

    [McpServerTool(Name = "suggest_intake", ReadOnly = true), Description(
        "Suggest the intake answers by reading the repository (README, manifests, languages, analysis). " +
        "Show the suggestion to the human and save it with save_intake only after they confirm or correct it.")]
    public static Task<string> SuggestIntake(IntakeSuggestionService intake, [Description("Project id")] int projectId, CancellationToken ct) =>
        Run(() => intake.SuggestAsync(projectId, ct));

    [McpServerTool(Name = "auto_setup"), Description(
        "Automatic mode: analysis, intake (suggested if empty), context files + agent team + backlog, sprint, and advance phases. " +
        "Set approveReviews=true ONLY if the human explicitly said they reviewed the generated spec and architecture; otherwise it stops at the review gate.")]
    public static Task<string> AutoSetup(
        AutoSetupService auto,
        [Description("Project id")] int projectId,
        [Description("True only with explicit human approval of the spec/architecture reviews")] bool approveReviews = false,
        CancellationToken ct = default) =>
        Run(() => auto.RunAsync(projectId, approveReviews, ct));

    [McpServerTool(Name = "get_project_review", ReadOnly = true), Description(
        "Final review of a project: findings resolved / still open / new since the first analysis, ticket summary, " +
        "and release-readiness checks with a verdict. Run analyze_repo first to compare against the current code.")]
    public static Task<string> GetProjectReview(ProjectReviewService review, [Description("Project id")] int projectId, CancellationToken ct) =>
        Run(() => review.GetAsync(projectId, ct));

    [McpServerTool(Name = "get_next_task", ReadOnly = true), Description("Get the next ticket to work on in the current phase, with instructions adapted to the build mode (Autopilot, Guided, Manual).")]
    public static Task<string> GetNextTask(TicketService tickets, [Description("Project id")] int projectId, CancellationToken ct) =>
        Run(() => tickets.NextAsync(projectId, ct));

    [McpServerTool(Name = "list_tickets", ReadOnly = true), Description("List all tickets of a project with status, phase and reviewer.")]
    public static Task<string> ListTickets(TicketService tickets, [Description("Project id")] int projectId, CancellationToken ct) =>
        Run(() => tickets.ListAsync(projectId, ct));

    [McpServerTool(Name = "update_task_status"), Description(
        "Move a ticket. Allowed: Todo→InProgress→InReview→Done and InReview→InProgress. " +
        "Moving to InReview automatically assigns a reviewer by skill and workload.")]
    public static Task<string> UpdateTaskStatus(
        TicketService tickets,
        [Description("Ticket id (number from list_tickets 'id', not the T-n key)")] int ticketId,
        [Description("Todo, InProgress, InReview or Done")] TicketStatus status,
        CancellationToken ct) =>
        Run(() => tickets.ChangeStatusAsync(ticketId, status, ct));

    [McpServerTool(Name = "get_lifecycle_status", ReadOnly = true), Description("Current lifecycle phase, whether the gate passes, and pending gate items.")]
    public static Task<string> GetLifecycleStatus(LifecycleService lifecycle, [Description("Project id")] int projectId, CancellationToken ct) =>
        Run(() => lifecycle.GetAsync(projectId, ct));

    [McpServerTool(Name = "run_review"), Description(
        "Skill-based review of a ticket. mode='host' (default) returns the checklist and context so YOU perform the review. " +
        "mode='server' asks Forge's configured LLM and returns its findings. Skills: security, qa, design, backend, architecture.")]
    public static Task<string> RunReview(
        ReviewService reviews,
        [Description("Ticket id")] int ticketId,
        [Description("Skill name; defaults to the ticket's required skill")] string? skill = null,
        [Description("host or server")] string mode = "host",
        CancellationToken ct = default) =>
        Run(() => reviews.ReviewAsync(ticketId, skill, mode, ct));

    private static async Task<string> Run<T>(Func<Task<T>> action)
    {
        try
        {
            var result = await action();
            return result is string text ? text : JsonSerializer.Serialize(result, Json);
        }
        catch (ForgeException ex)
        {
            return $"Error: {ex.Message}";
        }
    }
}
