# ADR 0004 — In-process queue for analysis, seams for external systems

Status: accepted · 2026-12-15

## Context
Analyzing a large repository can take seconds; an HTTP request should not block on it. Later, Forge should sync with Jira and run on Azure.

## Decision
- Analysis requests go through `IAnalysisQueue`, implemented with `System.Threading.Channels.Channel<Guid>` and consumed by a `BackgroundService`. The API returns `202 Accepted` with a job id.
- External trackers are behind an interface (`ITrackerAdapter`, roadmap). The MVP keeps tickets in Forge's own database.

## Consequences
- This is the producer/consumer messaging pattern with no extra infrastructure. Jobs in the channel are lost if the process restarts (acceptable locally; jobs stay visible as Queued and can be re-requested).
- On Azure the same interface would be implemented with Azure Service Bus, giving durability and retries.
- A `JiraTrackerAdapter` would map Ticket ↔ Jira issue (key, summary, status, assignee) without touching the services.
