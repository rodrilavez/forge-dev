using Forge.Core.Enums;

namespace Forge.Infrastructure.Contracts;

// Data transfer objects shared by the REST API and the MCP tools.
// Entities never leave the service layer; these records are the public shape (see docs/openapi.yaml).

public record CreateProjectRequest(string Name, string RepoPath);
public record IntakeDto(string? Audience, string? CoreJob, string? OutOfScope, string? TargetStack);
public record ProjectSummaryDto(int Id, string Name, string RepoPath, Phase Phase, BuildMode Mode);
public record ProjectDetailDto(int Id, string Name, string RepoPath, Phase Phase, BuildMode Mode,
    IntakeDto Intake, bool HasAnalysis, int TicketCount, bool HasIntake, bool ContextGenerated, int SprintCount, bool LlmConfigured);

public record AnalysisJobDto(Guid Id, int ProjectId, JobStatus Status, string? Error);
public record FindingDto(FindingArea Area, Severity Severity, string Title, string Detail, string? FilePath);
public record AnalysisReportDto(DateTime CreatedAt, int FileCount, int FolderCount, Dictionary<string, int> Languages,
    bool HasTests, bool HasReadme, bool HasCi, bool HasGitignore, List<FindingDto> Findings);

public record CodeNodeDto(string Path, string Language, int FanIn, int FanOut);
public record CodeGraphViewDto(string? Focus, List<CodeNodeDto> Nodes, List<string> Imports, List<string> ImportedBy,
    int TotalFiles, int TotalEdges);

public record ContextFileDto(string Path, string Content);
public record ContextResultDto(bool Applied, bool UsedLlm, List<ContextFileDto> Files, int TicketsCreated);

public record GateItemDto(int Id, Phase Phase, string Code, string Description, bool IsAutomatic, bool IsDone);
public record LifecycleDto(Phase Phase, bool CanAdvance, List<string> Pending, List<GateItemDto> Gates);

public record TicketDto(int Id, string Key, string Title, string Description, Phase Phase, TicketStatus Status,
    SkillArea RequiredSkill, int? AuthorId, string? AuthorName, int? ReviewerId, string? ReviewerName, int? SprintId);
public record CreateTicketRequest(string Title, string? Description, Phase Phase, SkillArea RequiredSkill, int? AuthorId, int? SprintId);
public record StatusChangeResultDto(TicketDto Ticket, string Message);
public record NextTaskDto(TicketDto? Ticket, BuildMode Mode, Phase Phase, string Guidance);
public record ReviewResultDto(string Mode, string Skill, string Checklist, string Context, string? Findings);

public record TeamMemberDto(int Id, string Name, string Email, List<SkillArea> Skills, int OpenReviews);
public record CreateMemberRequest(string Name, string Email, List<SkillArea> Skills);

public record SprintDto(int Id, string Name, string Goal, DateOnly StartDate, DateOnly EndDate);
public record CreateSprintRequest(string Name, string? Goal, DateOnly StartDate, DateOnly EndDate);
public record BoardColumnDto(TicketStatus Status, List<TicketDto> Tickets);
public record BoardDto(int? SprintId, List<BoardColumnDto> Columns);

public record FeatureUsageDto(string Feature, int Calls, int Tokens);
public record UsageDto(int Calls, int CacheHits, int InputTokens, int OutputTokens, List<FeatureUsageDto> ByFeature, bool LlmConfigured);

public record SkillDto(string Name, string Title, string Content);

public record IntakeSuggestionDto(IntakeDto Intake, string Source, string Note);

public record AutoStepDto(string Name, string Status, string Detail);
public record AutoSetupResultDto(List<AutoStepDto> Steps, Phase Phase, List<string> Pending);

public record ChatMessageDto(int Id, string Role, string Content, DateTime CreatedAt);
public record ChatRequest(string Message);
public record ChatReplyDto(bool Configured, ChatMessageDto? User, ChatMessageDto? Assistant, string? Notice);
