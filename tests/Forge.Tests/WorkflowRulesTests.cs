using Forge.Core.Entities;
using Forge.Core.Enums;
using Forge.Core.Rules;

namespace Forge.Tests;

public class ReviewerAssignmentTests
{
    private static TeamMember Member(int id, string name, SkillArea skills) =>
        new() { Id = id, Name = name, Email = $"{name}@x.com", Skills = skills };

    [Fact]
    public void Pick_ReturnsMemberWithRequiredSkill()
    {
        var members = new[] { Member(1, "Ana", SkillArea.Backend), Member(2, "Luis", SkillArea.QA) };

        var reviewer = ReviewerAssignment.Pick(members, SkillArea.QA, authorId: null, new Dictionary<int, int>());

        Assert.Equal("Luis", reviewer?.Name);
    }

    [Fact]
    public void Pick_NeverReturnsTheAuthor()
    {
        var members = new[] { Member(1, "Ana", SkillArea.QA), Member(2, "Luis", SkillArea.QA) };

        var reviewer = ReviewerAssignment.Pick(members, SkillArea.QA, authorId: 1, new Dictionary<int, int>());

        Assert.Equal("Luis", reviewer?.Name);
    }

    [Fact]
    public void Pick_ReturnsNull_WhenOnlyTheAuthorHasTheSkill()
    {
        var members = new[] { Member(1, "Ana", SkillArea.Security), Member(2, "Luis", SkillArea.QA) };

        Assert.Null(ReviewerAssignment.Pick(members, SkillArea.Security, authorId: 1, new Dictionary<int, int>()));
    }

    [Fact]
    public void Pick_PrefersTheLeastLoadedReviewer()
    {
        var members = new[] { Member(1, "Ana", SkillArea.QA), Member(2, "Zoe", SkillArea.QA) };
        var open = new Dictionary<int, int> { [1] = 3, [2] = 1 };

        Assert.Equal("Zoe", ReviewerAssignment.Pick(members, SkillArea.QA, null, open)?.Name);
    }

    [Fact]
    public void Pick_BreaksTiesAlphabetically()
    {
        var members = new[] { Member(1, "Zoe", SkillArea.QA), Member(2, "Ana", SkillArea.QA) };

        Assert.Equal("Ana", ReviewerAssignment.Pick(members, SkillArea.QA, null, new Dictionary<int, int>())?.Name);
    }

    [Fact]
    public void Pick_UsesMembersWithSeveralSkills()
    {
        var members = new[] { Member(1, "Ana", SkillArea.Backend | SkillArea.Security) };

        Assert.Equal("Ana", ReviewerAssignment.Pick(members, SkillArea.Security, null, new Dictionary<int, int>())?.Name);
    }
}

public class PhaseGatesTests
{
    [Fact]
    public void CanAdvance_IsFalse_WhenAnItemOfTheCurrentPhaseIsPending()
    {
        var gates = PhaseGates.DefaultChecklist(1);
        gates.Single(g => g.Code == PhaseGates.Intake).IsDone = true;

        Assert.False(PhaseGates.CanAdvance(Phase.Discovery, gates));
        Assert.Equal(["Repository analyzed"], PhaseGates.Pending(Phase.Discovery, gates));
    }

    [Fact]
    public void CanAdvance_IsTrue_WhenAllItemsOfTheCurrentPhaseAreDone()
    {
        var gates = PhaseGates.DefaultChecklist(1);
        foreach (var g in gates.Where(g => g.Phase == Phase.Discovery)) g.IsDone = true;

        Assert.True(PhaseGates.CanAdvance(Phase.Discovery, gates));
    }

    [Fact]
    public void CanAdvance_IsFalse_InTheFinalPhase()
    {
        Assert.False(PhaseGates.CanAdvance(Phase.Operate, PhaseGates.DefaultChecklist(1)));
        Assert.Equal(Phase.Operate, PhaseGates.Next(Phase.Operate));
    }

    [Fact]
    public void BuildTicketsDone_RequiresAtLeastOneBuildTicketAndAllDone()
    {
        Ticket T(Phase p, TicketStatus s) => new() { Title = "t", Phase = p, Status = s };

        Assert.False(PhaseGates.BuildTicketsDone([]));
        Assert.False(PhaseGates.BuildTicketsDone([T(Phase.Build, TicketStatus.Done), T(Phase.Build, TicketStatus.InReview)]));
        Assert.True(PhaseGates.BuildTicketsDone([T(Phase.Build, TicketStatus.Done), T(Phase.Deploy, TicketStatus.Todo)]));
    }
}

public class TicketWorkflowTests
{
    [Theory]
    [InlineData(TicketStatus.Todo, TicketStatus.InProgress, true)]
    [InlineData(TicketStatus.InProgress, TicketStatus.InReview, true)]
    [InlineData(TicketStatus.InReview, TicketStatus.Done, true)]
    [InlineData(TicketStatus.InReview, TicketStatus.InProgress, true)]
    [InlineData(TicketStatus.Todo, TicketStatus.Done, false)]
    [InlineData(TicketStatus.Done, TicketStatus.Todo, false)]
    [InlineData(TicketStatus.InProgress, TicketStatus.Done, false)]
    public void CanMove_FollowsTheWorkflow(TicketStatus from, TicketStatus to, bool expected)
    {
        Assert.Equal(expected, TicketWorkflow.CanMove(from, to));
    }
}

public class ModeGuidanceTests
{
    private static readonly Ticket Ticket = new() { Number = 4, Title = "Add tests", Phase = Phase.Build, RequiredSkill = SkillArea.QA };

    [Fact]
    public void Guided_ExplainsTheConceptFirst()
    {
        var text = ModeGuidance.For(BuildMode.Guided, Ticket);

        Assert.Contains("T-4", text);
        Assert.Contains("Arrange–Act–Assert", text);
    }

    [Fact]
    public void EachModeGivesDifferentInstructions()
    {
        var texts = Enum.GetValues<BuildMode>().Select(m => ModeGuidance.For(m, Ticket)).ToList();

        Assert.Equal(texts.Count, texts.Distinct().Count());
    }
}

public class ProjectReviewRulesTests
{
    private static Finding F(string title, string? path = null, Severity s = Severity.High) =>
        new() { Title = title, Detail = "d", FilePath = path, Severity = s };

    [Fact]
    public void Compare_SplitsResolvedRemainingAndIntroduced()
    {
        var first = new List<Finding> { F("No tests found"), F("Hard-coded credential committed", "db.java"), F("No README") };
        var latest = new List<Finding> { F("No README"), F("No CI pipeline") };

        var (resolved, remaining, introduced) = ProjectReviewRules.Compare(first, latest);

        Assert.Equal(["No tests found", "Hard-coded credential committed"], resolved.Select(f => f.Title));
        Assert.Equal(["No README"], remaining.Select(f => f.Title));
        Assert.Equal(["No CI pipeline"], introduced.Select(f => f.Title));
    }

    [Fact]
    public void Checks_AreAllGreen_ForAShippableProject()
    {
        var report = new AnalysisReport { HasTests = true, HasCi = true, HasReadme = true, Findings = [F("Most central file", s: Severity.Low)] };
        var tickets = new List<Ticket> { new() { Title = "t", Phase = Phase.Build, Status = TicketStatus.Done, ReviewerId = 1 } };

        var checks = ProjectReviewRules.Checks(report, tickets);

        Assert.All(checks, c => Assert.True(c.Passed, c.Name));
    }

    [Fact]
    public void Checks_FlagHighFindingsAndUnreviewedWork()
    {
        var report = new AnalysisReport { HasTests = true, HasCi = true, HasReadme = true, Findings = [F("Hard-coded credential committed")] };
        var tickets = new List<Ticket> { new() { Title = "t", Phase = Phase.Build, Status = TicketStatus.Done, ReviewerId = null } };

        var failed = ProjectReviewRules.Checks(report, tickets).Where(c => !c.Passed).Select(c => c.Name).ToList();

        Assert.Equal(["Every done ticket was reviewed", "No High severity findings"], failed);
    }
}
