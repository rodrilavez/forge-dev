# ADR 0002 — SQLite through EF Core for local development

Status: accepted · 2026-12-15

## Context
The MVP runs on a developer laptop where installing a database server may not be allowed. The target environment later is Azure SQL.

## Decision
Use EF Core with the SQLite provider. The database file (`forge.db`) is created automatically on startup. The provider is chosen in a single place (`AddInfrastructure`).

## Consequences
- Zero installation: SQLite ships inside the NuGet package.
- Moving to Azure SQL means changing the provider and connection string, plus generating migrations; entities and services do not change.
- For the MVP we use `EnsureCreated()` instead of migrations to keep the setup to one command. Before production we switch to migrations.
