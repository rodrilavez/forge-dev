using Forge.Core.Enums;

namespace Forge.Core.Entities;

public class Finding
{
    public int Id { get; set; }
    public int AnalysisReportId { get; set; }
    public FindingArea Area { get; set; }
    public Severity Severity { get; set; }
    public required string Title { get; set; }
    public required string Detail { get; set; }
    public string? FilePath { get; set; }
}
