# ADR 0003 — Deterministic analysis, optional LLM, host model does the reasoning

Status: accepted · 2026-12-15

## Context
Forge could send the whole repository to an LLM to "understand" it. That is slow, expensive in tokens, and not reproducible.

## Decision
- Analysis, code graph, gates and reviewer assignment are deterministic code with unit tests.
- When Forge is used through MCP, the host model (Claude/Cursor) does the reasoning. Forge gives it small, structured context (a subgraph, a checklist, one ticket) instead of raw files.
- An LLM is optional on the server side, behind `ILlmClient`, for drafting the spec and server-side reviews. Every call is logged and cached by hash. If the LLM is missing or fails, Forge falls back to templates.

## Consequences
- Same input, same output: easy to test and to explain.
- Token use is low and visible.
- Server-side LLM features are best-effort, never a hard dependency.
