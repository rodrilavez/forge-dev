# Forge — project constitution

Rules every contributor (human or AI agent) follows in this repository. Read this before changing anything.

## What Forge is
An AI Engineering Hub. It connects to a code repository, analyzes it, generates the context files needed for professional AI-assisted development, and guides the project through a lifecycle with gates. It is reachable through a web app (REST API) and through an MCP server, and both call the same services.

## Stack (fixed)
- Backend: ASP.NET Core on .NET 10, C#, minimal API endpoint groups.
- Data: EF Core + SQLite locally. The provider is configured in one place so it can move to SQL Server / Azure SQL.
- MCP: official C# SDK (`ModelContextProtocol.AspNetCore`), Streamable HTTP at `/mcp`, hosted in the same process as the API.
- Frontend: React + TypeScript (Vite), plain CSS, typed fetch client.
- Tests: xUnit.

## Layers and dependency rule
```
Forge.Api            HTTP endpoints, MCP tools/prompts, DI wiring   (front doors)
Forge.Infrastructure EF Core, file system, LLM client, queue, use-case services
Forge.Core           Entities, enums and pure rules (no EF, no HTTP, no I/O)
```
Dependencies point inward only: Api → Infrastructure → Core. Core never references the other two.

## Conventions
- C#: PascalCase types and members, `_camelCase` private fields, one public type per file, nullable enabled.
- TypeScript: camelCase, components in PascalCase files, strict mode.
- Endpoints and MCP tools are thin: validate input, call one service, map the result. No business rules in them.
- Business rules that can be pure (reviewer assignment, phase gates, secret scanning, import parsing, code graph) live in Core and have unit tests.
- DTOs for the API; never return EF entities directly.
- Errors: return `ProblemDetails` (RFC 7807) from the API; MCP tools return a clear text message instead of throwing.

## Security
- No secrets in the repo. The LLM API key comes from user-secrets or the `Llm__ApiKey` environment variable.
- Forge only writes into a target repository after an explicit confirm (`context/apply`), never on preview.
- The analyzer skips `.git`, `node_modules`, `bin`, `obj`, files over 1 MB and binary files.

## Workflow
- Spec-driven: `docs/spec.md` → `docs/architecture.md` + ADRs + `docs/openapi.yaml` → `docs/tasks.md` → code.
- One ticket per commit, conventional commits (`feat:`, `fix:`, `test:`, `docs:`, `chore:`).
- A ticket is done when its acceptance criteria pass and `dotnet test` is green.
