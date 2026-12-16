# Forge — AI Engineering Hub

Forge connects to a code repository (new or an old, unfinished one), analyzes it, generates the context files an AI coding agent needs, and guides the project through a professional lifecycle with quality gates, sprint board and automatic reviewer assignment.

It has **two front doors to the same logic**: a React web app over a REST API, and an **MCP server** so Claude or Cursor can use Forge directly.

```
React (web/)  ──REST /api──┐
                           ├──► ASP.NET Core (Forge.Api) ──► services ──► rules (Forge.Core)
Claude/Cursor ──MCP /mcp───┘                                  │
                                                              ├──► SQLite (EF Core)
                                                              ├──► target repo on disk
                                                              └──► LLM (optional, logged + cached)
```

## What it does

| Feature | How |
|---|---|
| Repository analysis | Deterministic scan: languages, tests, README, CI, `.gitignore`, committed secrets, SQL built by concatenation, UI→DB layering violations, TODOs. Runs on a background queue. |
| Code graph (token saver) | Parses imports (C#, TS/JS, Python, Java) into a dependency graph stored in SQL. Agents ask for the central files or one file's neighbors instead of reading the repo. |
| Context generation | Writes `CLAUDE.md`, `docs/spec.md`, `docs/architecture.md`, `docs/tasks.md` into the repo and creates the backlog from the findings. Spec drafted by an LLM if configured, template otherwise. |
| Lifecycle with gates | Discovery → Spec → Design → Build → Test → Deploy → Operate. A phase advances only when its checklist is complete. |
| Build modes | Autopilot (agents code, you review), Guided (you code, AI explains first), Manual. Next-task guidance adapts to the mode. |
| Team & reviews | Members with skills. Moving a ticket to review assigns the reviewer: required skill → not the author → fewest open reviews → alphabetical. |
| Sprint board | Sprints, Kanban by status, ticket workflow enforced (Todo → InProgress → InReview → Done). |
| Agent team | Applying the context writes 6 subagents to `.claude/agents/` (Cursor and Claude Code run them): product-manager, architect, developer, qa-engineer, security-reviewer, code-reviewer. The `run_agent_team` MCP prompt runs one ticket through them. The developer writes code only in Autopilot; humans approve Done. |
| Guided flow | Stepper Intake → Analysis → Context → Gates → Sprint → Review with the current step below and Next buttons; opens on the first unfinished step. Light/dark theme. |
| AI intake | Reads README, manifests (package.json, .csproj, pom.xml…), languages and findings to suggest the intake. LLM when configured, rules otherwise; the human reviews and saves. |
| Automatic setup | One click: analysis → intake → context + agents + backlog → Sprint 1 → advance phases. Stops at human review gates unless the user explicitly approves them. Also the `auto_setup` MCP tool. |
| Final review | Last stage: compares the first and latest analysis (resolved / still open / new findings), summarizes tickets and reviewers, and runs 6 release checks for a ship/no-ship verdict. Can write `docs/review.md` into the repo. MCP tool `get_project_review`. |
| Responsive | Works on phones: collapsible menu, scrollable stepper and board. |
| Project chat | Chat with the AI about one project, grounded in Forge's facts (intake, phase, findings, central files, tickets). Needs the server LLM. |
| Skills | Markdown checklists in `skills/` (security, qa, design, backend, architecture), served over MCP as prompts — nothing to install on the client. |
| Token accounting | Every LLM call logged (tokens, duration); identical prompts answered from a SHA-256 cache. |

## Run it

Requirements: .NET 10 SDK and Node 20+.

```bash
# 1. Build the web app into the API's wwwroot (once, or after UI changes)
cd web && npm install && npm run build && cd ..

# 2. Run API + web + MCP on one port
dotnet run --project src/Forge.Api
```

Open http://localhost:5080. On first start Forge creates `data/forge.db` and a demo project from `samples/uni-library-system` (an unfinished university project with real problems) plus a team and a sprint.

UI development with hot reload: run the API as above and, in another terminal, `cd web && npm run dev` → http://localhost:5173.

Tests: `dotnet test`.

## Connect Claude or Cursor (MCP)

Endpoint: `http://localhost:5080/mcp` (Streamable HTTP).

- **Cursor** — `.cursor/mcp.json`:
  ```json
  { "mcpServers": { "forge": { "url": "http://localhost:5080/mcp" } } }
  ```
- **Claude Code** — `claude mcp add --transport http forge http://localhost:5080/mcp` (keep the name `forge`: the generated agents allow `mcp__forge__*`). Prompts appear as `/mcp__forge__run_agent_team 1`.

Tools: `list_projects`, `analyze_repo`, `get_analysis`, `query_code_graph`, `generate_context`, `suggest_intake`, `save_intake`, `auto_setup`, `advance_phase`, `get_project_review`, `get_next_task`, `list_tickets`, `update_task_status`, `get_lifecycle_status`, `run_review`. Prompts: `run_agent_team`, `load_skill`, `start_ticket`.

### Run the agent team
1. Apply the context files (web → Context files → Apply). This writes `.claude/agents/*.md` into your repo.
2. Open the repo in Cursor (or Claude Code) with the Forge MCP server connected.
3. Use the `run_agent_team` prompt (or ask: *"Run the next Forge ticket for project 1 with the agent team"*).
4. The lead agent plans with the architect, implements with the developer (Autopilot) or guides you (Guided), tests with QA, reviews, and moves the ticket to InReview. You approve it.

## Optional: server-side LLM

Without an LLM everything works; reviews run in *host* mode (the MCP client reasons). To enable spec drafting and server reviews, set (user-secrets or environment variables, never in git):

```bash
dotnet user-secrets --project src/Forge.Api set "Llm:Provider" "anthropic"   # or "openai" / "azure-openai"
dotnet user-secrets --project src/Forge.Api set "Llm:Model" "<model name>"
dotnet user-secrets --project src/Forge.Api set "Llm:ApiKey" "<key>"
# openai-compatible endpoints also need Llm:BaseUrl (e.g. https://api.openai.com/v1)
```

## Repository map

```
CLAUDE.md                  constitution: rules for humans and agents
docs/spec.md               product spec with acceptance criteria
docs/architecture.md       HLD + LLD, data model, rules in pseudo-code
docs/adr/                  architecture decision records
docs/openapi.yaml          API contract (written before the code)
docs/tasks.md              build plan as tickets
docs/runbook.md            operate and troubleshoot
docs/demo.md               5-minute demo script
docs/evals.md              MCP tool-selection evals
skills/                    review checklists served over MCP
samples/uni-library-system demo target repository
src/Forge.Core             entities + pure rules (no I/O)
src/Forge.Infrastructure   EF Core, scanner, services, queue, LLM client
src/Forge.Api              REST endpoints, MCP tools/prompts, hosting
tests/Forge.Tests          xUnit tests
web/                       React + TypeScript (Vite)
```

## Roadmap

- Jira adapter behind `ITrackerAdapter` (ticket ↔ issue sync).
- Azure: Azure SQL, Azure Service Bus for the analysis queue, API Management in front, Entra ID auth.
- Model router with per-project token budgets across approved providers.
- AST-based parsing (Roslyn for C#) and importing Graphify graphs generated in CI.
- Server-side autonomous agents (Forge running the team itself through the LLM API, in an isolated branch).
