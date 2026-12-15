using Forge.Core.Enums;

namespace Forge.Core.Entities;

public class LlmCacheEntry
{
    /// <summary>SHA-256 of model + system prompt + prompt.</summary>
    public required string Hash { get; set; }
    public required string Response { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
