using Forge.Core.Enums;

namespace Forge.Core.Entities;

/// <summary>One LLM call (or cache hit) for token accounting.</summary>
public class LlmUsage
{
    public int Id { get; set; }
    public int? ProjectId { get; set; }
    public required string Feature { get; set; }
    public required string Model { get; set; }
    public int InputTokens { get; set; }
    public int OutputTokens { get; set; }
    public long DurationMs { get; set; }
    public bool CacheHit { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
