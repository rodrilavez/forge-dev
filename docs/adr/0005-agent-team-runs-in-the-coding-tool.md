# ADR 0005 — The agent team runs inside the coding tool, coordinated by Forge

Status: accepted · 2026-12-15

## Context
We want a team of AI agents (product, architecture, development, QA, security, review) that follows a professional lifecycle. Forge could run the agents itself by calling an LLM in a loop with file-editing tools, or it could define the agents and let an existing coding tool execute them.

## Decision
Forge generates the agents as subagent files in `.claude/agents/` (a format read by both Claude Code and Cursor) and exposes a `run_agent_team` MCP prompt that orchestrates one ticket. The coding tool executes the agents, with its own sandboxing, diff view and approvals. Every agent coordinates through Forge's MCP tools: tickets, code graph, skills, reviews and gates.

Guardrails encoded in the definitions: the developer can edit files only in Autopilot; reviewer agents are read-only; no agent moves a ticket to Done.

## Consequences
- Real agents today, with no extra infrastructure and no LLM key needed on Forge's side.
- The human keeps the editor's review and undo for every change the agents make.
- Agent quality depends on the coding tool and model the user has. Tool names in the frontmatter follow Claude Code; Cursor ignores the ones it does not use.
- Server-side autonomous agents (Forge running the loop through the LLM API, on an isolated branch, with tests as a gate) remain on the roadmap.
