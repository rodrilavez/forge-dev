# ADR 0001 — Host the MCP server inside the ASP.NET Core API

Status: accepted · 2026-12-15

## Context
Forge must be reachable from a web app and from AI clients (Claude, Cursor) through MCP. We could run the MCP server as a separate process that calls the REST API, or host it in the same ASP.NET Core app.

## Decision
Host MCP in the same process with `ModelContextProtocol.AspNetCore` (`AddMcpServer().WithHttpTransport()`, `app.MapMcp("/mcp")`). MCP tools call the same services as the REST endpoints.

## Consequences
- One deployable, one configuration, one database connection. Simpler to run locally and to deploy later.
- No business logic is duplicated: REST and MCP are two thin adapters.
- If MCP traffic ever needs to scale separately, the tools can move to their own service because they only depend on service interfaces.
