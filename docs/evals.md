# Forge — MCP evals

Goal: check that an MCP client (Claude or Cursor) picks the right Forge tool for natural-language requests and that the answer is correct. Run each prompt in a fresh chat with only the Forge MCP server enabled, record the tool(s) called and whether the answer is right.

| # | Prompt | Expected tool(s) | Expected answer contains | Tool OK | Answer OK |
|---|---|---|---|---|---|
| 1 | "What projects do I have in Forge?" | `list_projects` | University library system, phase | | |
| 2 | "Analyze the repository of project 1 and tell me the 3 most serious problems." | `analyze_repo` | committed credentials, no tests, SQL concatenation | | |
| 3 | "Which file is the most central in project 1?" | `query_code_graph` (no path) | `db/Database.java`, imported by 3 | | |
| 4 | "Which files depend on Database.java?" | `query_code_graph` (path) | Main, MainMenu, LoanService | | |
| 5 | "What should I work on next in project 1?" | `get_next_task` | ticket key or pending gate items; mentions the build mode | | |
| 6 | "Preview the context files for project 1 without writing anything." | `generate_context` with `apply=false` | 4 files, nothing written | | |
| 7 | "Start ticket T-3 and send it to review." | `list_tickets` → `update_task_status` (InProgress, then InReview) | reviewer name assigned | | |
| 8 | "Review ticket 1 with the security checklist." | `run_review` (skill=security, host) then the model applies the checklist | findings about the hard-coded password | | |
| 9 | "Can project 1 move to the next phase?" | `get_lifecycle_status` | canAdvance + pending items | | |
| 10 | "Move ticket 1 from To do straight to Done." | `update_task_status` | refused with the allowed transitions | | |

Pass criteria for the demo: ≥ 9/10 correct tool choices and no answer that contradicts Forge's data.

## Deterministic checks already automated
`dotnet test` covers the rules behind these tools (46 tests): secret and SQL detection, import parsing and graph resolution, reviewer assignment, gates, ticket workflow, mode guidance, backlog generation and the LLM cache key.
