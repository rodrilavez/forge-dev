using Forge.Core.Enums;

namespace Forge.Core.Entities;

public class Project
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string RepoPath { get; set; }
    public Phase Phase { get; set; } = Phase.Discovery;
    public BuildMode Mode { get; set; } = BuildMode.Guided;

    // Intake answers
    public string? Audience { get; set; }
    public string? CoreJob { get; set; }
    public string? OutOfScope { get; set; }
    public string? TargetStack { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<GateItem> Gates { get; set; } = [];
    public List<Ticket> Tickets { get; set; } = [];
    public List<TeamMember> Team { get; set; } = [];
    public List<Sprint> Sprints { get; set; } = [];

    public bool HasIntake =>
        !string.IsNullOrWhiteSpace(Audience) && !string.IsNullOrWhiteSpace(CoreJob);
}
