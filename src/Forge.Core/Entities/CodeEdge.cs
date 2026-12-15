using Forge.Core.Enums;

namespace Forge.Core.Entities;

/// <summary>"From imports To".</summary>
public class CodeEdge
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public int FromNodeId { get; set; }
    public int ToNodeId { get; set; }
}
