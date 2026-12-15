# Forge — Runbook

## Start
```bash
cd web && npm install && npm run build && cd ..   # only after UI changes
dotnet run --project src/Forge.Api                 # http://localhost:5080
```
Health check: `curl http://localhost:5080/api/health` → `{"status":"ok"}`.

## Where things live
| What | Where |
|---|---|
| Database | `data/forge.db` (SQLite, created on start) |
| Demo repo working copy | `data/repos/uni-library-system` (copied from `samples/` on first start) |
| Skills | `skills/<name>/SKILL.md` |
| Config | `src/Forge.Api/appsettings.json`; secrets via user-secrets or env vars (`Llm__ApiKey`) |
| API docs | `docs/openapi.yaml` (contract) and `/openapi/v1.json` (generated at runtime) |

## Reset the demo
Stop the app, then:
```bash
rm -rf data/
dotnet run --project src/Forge.Api
```
The database, demo project, team and sprint are recreated and the sample repo is copied again.

## Start clean (real use, no demo data)
The demo project, team and sprint are created only when `Forge:SeedDemo` is true (default, handy for presentations). For real use:
```bash
rm -rf data/                                            # removes the demo database (your repos are untouched)
dotnet user-secrets --project src/Forge.Api set "Forge:SeedDemo" "false"
dotnet run --project src/Forge.Api
```
Then register your repository by its absolute path, add yourself in **Team**, and create a sprint on the board.
Before **Apply** in Context files, commit or create a branch in your repository: Forge writes `CLAUDE.md` and `docs/*.md` into it.

## Connect an MCP client
- Cursor: `.cursor/mcp.json` → `{ "mcpServers": { "forge": { "url": "http://localhost:5080/mcp" } } }`
- Claude Code: `claude mcp add --transport http forge http://localhost:5080/mcp`
- Manual check:
  ```bash
  curl -s http://localhost:5080/mcp -H 'content-type: application/json' \
    -H 'accept: application/json, text/event-stream' \
    -d '{"jsonrpc":"2.0","id":1,"method":"tools/list"}'
  ```

## Troubleshooting
| Symptom | Cause | Fix |
|---|---|---|
| Port 5080 in use | Another instance running | Stop it, or change `applicationUrl` in `Properties/launchSettings.json` |
| Web page is blank / 404 on `/` | Web app not built | `cd web && npm run build` |
| "Folder does not exist" on register | Path is relative or wrong | Use the absolute path of the repository |
| Analysis stays `Queued` | App restarted while queued (in-memory queue) | Run the analysis again |
| "Spec from template" even with a key | Intake not answered, or LLM call failed | Answer the intake; check logs for `LLM call ... failed` |
| MCP client cannot connect | API not running or wrong URL | Check `/api/health`; URL must end in `/mcp` |
| Gate item cannot be ticked | It is automatic | Trigger its event (intake, analysis, context, tickets) |

## Logs
Console output of `dotnet run`. EF Core and ASP.NET Core are at Warning; Forge services log warnings for LLM fallbacks and errors for failed analysis jobs.
