namespace Forge.Core.Entities;

/// <summary>One message of the per-project chat with the AI.</summary>
public class ChatMessage
{
    public int Id { get; set; }
    public int ProjectId { get; set; }

    /// <summary>"user" or "assistant".</summary>
    public required string Role { get; set; }
    public required string Content { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
