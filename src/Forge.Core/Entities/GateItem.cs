using Forge.Core.Enums;

namespace Forge.Core.Entities;

public class GateItem
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public Phase Phase { get; set; }

    /// <summary>Stable code used by events to complete automatic items, e.g. ANALYZED.</summary>
    public required string Code { get; set; }
    public required string Description { get; set; }
    public bool IsAutomatic { get; set; }
    public bool IsDone { get; set; }
}
