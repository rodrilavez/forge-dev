using Forge.Core.Enums;

namespace Forge.Core.Entities;

public class AnalysisReport
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int FileCount { get; set; }
    public int FolderCount { get; set; }

    /// <summary>Language name → number of files, stored as JSON.</summary>
    public Dictionary<string, int> Languages { get; set; } = [];

    public bool HasTests { get; set; }
    public bool HasReadme { get; set; }
    public bool HasCi { get; set; }
    public bool HasGitignore { get; set; }
    public List<Finding> Findings { get; set; } = [];
}
