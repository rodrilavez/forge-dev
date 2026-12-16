# Forge — 5-minute demo script

Start from a clean state: `rm -rf data/ && dotnet run --project src/Forge.Api`, open http://localhost:5080.

| Time | Screen | Say | Do |
|---|---|---|---|
| 0:00 | — | "AI assistants write code fast, but without specs, tests or reviews you get code nobody can explain. Forge sets up the professional lifecycle a big tech team uses, for any repo." | |
| 0:30 | Lifecycle | "This is an old university project: half finished, no tests. It starts in Discovery; the gate says what's missing." | Show the phase bar and gate. |
| 1:00 | Intake & mode | "Before code: who is it for and what is the one job. And I choose Guided: I write the code, the AI explains first." | Fill intake, save, Guided. |
| 1:30 | Analysis | "Deterministic analysis, zero tokens. It found a committed password, SQL injection, UI talking to the database, no tests." | Analyze. Click `Database.java` in the graph: "imported by 3 files — this is what an agent reads instead of the whole repo." |
| 2:30 | Lifecycle | "Discovery gate passed automatically." | Advance to Spec. |
| 2:45 | Context files | "Forge writes CLAUDE.md, spec, architecture and tasks into the repo, and the backlog from the findings." | Apply; show CLAUDE.md tab. |
| 3:15 | Sprint board | "Tickets are on the board. When I request review, Forge picks the reviewer: right skill, not the author, least loaded." | Start T-1 → Request review → show "Ana García". Open Checklist. |
| 4:00 | Cursor / Claude | "Same brain, second door: MCP. And the agent team Forge generated lives in the repo." | Show `.claude/agents/`. Run the `run_agent_team` prompt: the lead calls `get_next_task`, the architect uses `query_code_graph`, and the ticket ends in InReview with a reviewer assigned. |
| 4:30 | Review | "Last stage: before vs after. The leaked password is resolved, the rest is still open, and the release checks say it's not ready to ship yet." | Run final analysis, show the verdict and Resolved column. |
| 4:50 | MCP & tokens | "Every LLM call is logged and cached. Roadmap: Jira, Azure, model router with budgets." | |

Backup if MCP client is not available: run the `curl` from `docs/runbook.md` showing `tools/list` and a `tools/call`.
