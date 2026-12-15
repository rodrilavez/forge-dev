using Forge.Core.Entities;
using Forge.Core.Enums;

namespace Forge.Core.Rules;

/// <summary>
/// Quality gates of the lifecycle. A phase can only be left when every item of its checklist is done.
/// </summary>
public static class PhaseGates
{
    public const string Intake = "INTAKE";
    public const string Analyzed = "ANALYZED";
    public const string Context = "CONTEXT";
    public const string SpecReviewed = "SPEC_REVIEWED";
    public const string ArchitectureReviewed = "ARCH_REVIEWED";
    public const string ApiContract = "API_CONTRACT";
    public const string BuildTickets = "BUILD_TICKETS";
    public const string TestsPass = "TESTS_PASS";
    public const string QaReview = "QA_REVIEW";
    public const string Runbook = "RUNBOOK";

    /// <summary>The checklist every new project starts with.</summary>
    public static List<GateItem> DefaultChecklist(int projectId) =>
    [
        Item(projectId, Phase.Discovery, Intake, "Intake answered", automatic: true),
        Item(projectId, Phase.Discovery, Analyzed, "Repository analyzed", automatic: true),
        Item(projectId, Phase.Spec, Context, "Context files generated", automatic: true),
        Item(projectId, Phase.Spec, SpecReviewed, "Spec reviewed by the owner"),
        Item(projectId, Phase.Design, ArchitectureReviewed, "Architecture reviewed"),
        Item(projectId, Phase.Design, ApiContract, "API contract defined"),
        Item(projectId, Phase.Build, BuildTickets, "All Build tickets done", automatic: true),
        Item(projectId, Phase.Test, TestsPass, "Tests pass"),
        Item(projectId, Phase.Test, QaReview, "QA review completed"),
        Item(projectId, Phase.Deploy, Runbook, "Runbook written"),
    ];

    public static bool CanAdvance(Phase current, IEnumerable<GateItem> items) =>
        current != Phase.Operate && items.Where(i => i.Phase == current).All(i => i.IsDone);

    public static IReadOnlyList<string> Pending(Phase current, IEnumerable<GateItem> items) =>
        items.Where(i => i.Phase == current && !i.IsDone).Select(i => i.Description).ToList();

    public static Phase Next(Phase current) =>
        current == Phase.Operate ? Phase.Operate : current + 1;

    /// <summary>Build gate: at least one Build ticket and all of them done.</summary>
    public static bool BuildTicketsDone(IEnumerable<Ticket> tickets)
    {
        var build = tickets.Where(t => t.Phase == Phase.Build).ToList();
        return build.Count > 0 && build.All(t => t.Status == TicketStatus.Done);
    }

    private static GateItem Item(int projectId, Phase phase, string code, string description, bool automatic = false) =>
        new() { ProjectId = projectId, Phase = phase, Code = code, Description = description, IsAutomatic = automatic };
}
