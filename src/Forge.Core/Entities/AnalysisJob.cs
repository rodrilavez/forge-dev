using Forge.Core.Enums;

namespace Forge.Core.Entities;

public class AnalysisJob
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public int ProjectId { get; set; }
    public JobStatus Status { get; set; } = JobStatus.Queued;
    public string? Error { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
}
