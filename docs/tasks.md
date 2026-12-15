# Forge — Build plan (tickets)

Each ticket is small, testable on its own, and maps to one commit.

| # | Ticket | Acceptance criteria | Test |
|---|---|---|---|
| T1 | Solution scaffold: Core, Infrastructure, Api, Tests, health endpoint | `dotnet build` green, `GET /api/health` → 200 | manual + build |
| T2 | Domain entities, enums, `ForgeDbContext`, SQLite, seed | DB file created on startup; demo project, 3 members, 1 sprint seeded | manual |
| T3 | `SecretScanner` | Detects passwords, connection-string passwords, AWS keys, PEM keys; ignores safe lines | unit |
| T4 | `ImportParser` + `CodeGraphBuilder` | Resolves imports for TS/JS, Python, Java, C#; computes fan-in/fan-out | unit |
| T5 | `RepoScanner` + `AnalysisService` | Report with counts, languages, flags, findings; graph saved | unit (fixture repo) |
| T6 | Analysis queue + worker + endpoints | `POST` returns 202 + job id; job reaches Done; report readable | manual |
| T7 | `PhaseGates` + lifecycle endpoints | Advance only when gate complete; pending list returned | unit |
| T8 | `TicketWorkflow` + tickets endpoints | Invalid transitions rejected with 409 | unit |
| T9 | `ReviewerAssignment` + team endpoints | Skill, not author, least loaded, alphabetical tie-break | unit |
| T10 | Sprints + board | Board grouped by status with reviewer names | manual |
| T11 | `ILlmClient` + usage log + cache | No key → null, no crash; repeated prompt served from cache | unit |
| T12 | Context generation preview/apply + backlog from findings | Preview writes nothing; apply writes 4 files and creates tickets | unit + manual |
| T13 | Skills catalog + review (host/server) | `GET /api/skills` lists 5 skills; review returns checklist + context | manual |
| T14 | Next task with mode guidance | Text differs per mode; empty backlog → gate status | unit |
| T15 | MCP server: tools + `load_skill` prompt at `/mcp` | `tools/list` shows all tools; calls return data | manual (curl / Cursor) |
| T16 | React app: projects, analysis, graph, intake/mode, context, lifecycle, board, team, usage | Full demo flow works in the browser | manual |
| T17 | Runbook, README, evals, demo script | A new person can run it from the README | review |
