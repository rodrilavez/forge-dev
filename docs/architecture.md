# Forge — Architecture (HLD + LLD)

## 1. Context

```mermaid
flowchart LR
  Dev[Developer] -->|browser| Web[React web app]
  Agent[Claude / Cursor] -->|MCP Streamable HTTP /mcp| Api
  Web -->|REST /api| Api[Forge.Api]
  Api --> Svc[Use-case services]
  Svc --> Core[Forge.Core rules]
  Svc --> Db[(SQLite via EF Core)]
  Svc --> FS[Target repository on disk]
  Svc --> Llm[LLM provider - optional]
  Api --> Q[[In-process queue]] --> Worker[AnalysisWorker]
  Worker --> Svc
```

**Key idea: two front doors, one brain.** REST endpoints and MCP tools are thin adapters. Both call the same services in `Forge.Infrastructure`, which use the pure rules in `Forge.Core`. Adding a third door (a CLI, a Jira webhook) would not touch business logic.

## 2. Projects

| Project | Responsibility | References |
|---|---|---|
| `Forge.Core` | Entities, enums, pure rules: `SecretScanner`, `ImportParser`, `CodeGraphBuilder`, `ReviewerAssignment`, `PhaseGates`, `TicketWorkflow`, `ContextTemplates`, `ModeGuidance` | nothing |
| `Forge.Infrastructure` | `ForgeDbContext`, `RepoScanner` (file system), use-case services, `LlmClient` + usage log + cache, `AnalysisQueue` + `AnalysisWorker`, `SkillCatalog` | Core |
| `Forge.Api` | Endpoint groups, MCP tools and prompts, DI, OpenAPI, CORS | Infrastructure, Core |
| `Forge.Tests` | xUnit tests for Core rules and the scanner | Core, Infrastructure |
| `web/` | React + TS client | REST only |

## 3. Data model

```mermaid
erDiagram
  Project ||--o{ AnalysisJob : has
  Project ||--o{ AnalysisReport : has
  AnalysisReport ||--o{ Finding : contains
  Project ||--o{ CodeNode : has
  CodeNode ||--o{ CodeEdge : "from"
  Project ||--o{ GateItem : has
  Project ||--o{ Ticket : has
  Project ||--o{ TeamMember : has
  Project ||--o{ Sprint : has
  Sprint ||--o{ Ticket : groups
  TeamMember ||--o{ Ticket : "authors / reviews"
  Project ||--o{ LlmUsage : logs
```

- `Project`: Id, Name, RepoPath, Phase, Mode, intake answers (Audience, CoreJob, OutOfScope, TargetStack), CreatedAt.
- `AnalysisJob`: Id (Guid), ProjectId, Status (Queued/Running/Done/Failed), Error, timestamps.
- `AnalysisReport`: counts, languages (JSON), HasTests/HasReadme/HasCi/HasGitignore, findings.
- `Finding`: Area (Structure/Quality/Security/Docs), Severity (Low/Medium/High), Title, Detail, FilePath.
- `CodeNode`: Path, Language, FanIn, FanOut. `CodeEdge`: FromNodeId, ToNodeId.
- `GateItem`: Phase, Code, Description, IsAutomatic, IsDone.
- `Ticket`: Number (shown as T-n), Title, Description, Phase, Status, RequiredSkill, AuthorId, ReviewerId, SprintId.
- `TeamMember`: Name, Email, Skills (flags enum).
- `Sprint`: Name, Goal, StartDate, EndDate.
- `LlmUsage`: Feature, Model, InputTokens, OutputTokens, DurationMs, CacheHit. `LlmCacheEntry`: Hash (PK), Response.

## 4. Low-level design of the rules

### 4.1 Reviewer assignment (`ReviewerAssignment.Pick`)
```
input: members, requiredSkill, authorId, openReviewCounts
candidates = members where member.Skills has requiredSkill and member.Id != authorId
if candidates empty → return null
return candidates ordered by openReviewCounts[member.Id] (missing = 0), then by Name → first
```

### 4.2 Phase gates (`PhaseGates`)
```
Default checklist (created with the project):
  Discovery: INTAKE (auto) "Intake answered", ANALYZED (auto) "Repository analyzed"
  Spec:      CONTEXT (auto) "Context files generated", SPEC_REVIEWED "Spec reviewed by the owner"
  Design:    ARCH_REVIEWED "Architecture reviewed", API_CONTRACT "API contract defined"
  Build:     BUILD_TICKETS (auto) "All Build tickets done"
  Test:      TESTS_PASS "Tests pass", QA_REVIEW "QA review completed"
  Deploy:    RUNBOOK "Runbook written"
  Operate:   (none, final phase)

CanAdvance(phase, items) = phase != Operate and every item of that phase is done
Pending(phase, items)    = descriptions of items of that phase not done
```
`BUILD_TICKETS` is recalculated whenever a ticket changes: done when the project has at least one Build ticket and all are Done.

### 4.3 Ticket workflow (`TicketWorkflow.CanMove`)
```
Todo → InProgress | InProgress → InReview | InReview → Done | InReview → InProgress
anything else → rejected
```

### 4.4 Secret scanner
Line-by-line regexes: hard-coded `password|passwd|pwd|secret|token|api_key` assignment to a quoted literal of 4+ chars, `Password=` inside a connection string, AWS access key `AKIA[0-9A-Z]{16}`, PEM private key header. The matched value is never stored; only file, line and rule.

### 4.5 Import parser + code graph
Per language, extract import targets, then resolve them to files of the same repo:
- TS/JS: `import … from './x'`, `require('./x')` → relative path + `.ts/.tsx/.js/.jsx` or `/index.*`.
- Python: `from .x import y`, `from a.b import c`, `import a.b` → `a/b.py` or `a/b/__init__.py`.
- Java: `import com.x.Y;` → file whose `package` + class name equals `com.x.Y`.
- C#: `using A.B;` → files that declare `namespace A.B`.
Unresolved imports (external libraries) are ignored. Fan-in/fan-out are counted from the resolved edges.

### 4.6 Analysis pipeline
`POST /analysis` → create `AnalysisJob(Queued)` → write job id to `Channel<Guid>` → return 202. `AnalysisWorker` (BackgroundService) reads the channel, sets Running, calls `AnalysisService.RunAsync`, sets Done/Failed. Clients poll `GET /analysis-jobs/{id}`. The MCP tool waits for the job (up to 30 s) so the agent gets the result in one call.

### 4.7 LLM client
`ILlmClient.CompleteAsync(feature, projectId, system, prompt)`:
1. If no provider configured → return null (callers fall back to templates / host mode).
2. hash = SHA-256(model + system + prompt). If cached → log usage with CacheHit=true, return.
3. Call provider over HTTP (OpenAI-compatible `/chat/completions` or Anthropic `/v1/messages`), log tokens and duration, store in cache.
4. On any error → log a warning and return null.

## 5. Non-functional notes
- Local-only, single user; no authentication in the MVP (documented risk).
- The analyzer reads at most 5,000 files and skips files over 1 MB.
- All writes to a target repository go through `context/apply` only.
- Moving to Azure: SQLite → Azure SQL (provider swap), in-process channel → Azure Service Bus (same `IAnalysisQueue` interface), API behind Azure API Management.
