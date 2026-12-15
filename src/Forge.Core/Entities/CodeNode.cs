using Forge.Core.Enums;

namespace Forge.Core.Entities;

/// <summary>One source file of the analyzed repository.</summary>
public class CodeNode
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public required string Path { get; set; }
    public required string Language { get; set; }

    /// <summary>How many files import this one.</summary>
    public int FanIn { get; set; }

    /// <summary>How many files this one imports.</summary>
    public int FanOut { get; set; }
}
