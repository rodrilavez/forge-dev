# Backend review

Use for API, service and data-access changes.

## Checklist
- [ ] Endpoints are thin: validate, call one service, map to a DTO. No business rules in controllers.
- [ ] The change matches the API contract (OpenAPI): routes, status codes, request and response shapes.
- [ ] Correct HTTP semantics: 201 for create, 202 for queued work, 404 for missing, 409 for conflicts, 400 for validation.
- [ ] Errors use ProblemDetails.
- [ ] Database: no N+1 queries, indexes for new lookups, transactions where several writes must succeed together.
- [ ] Async all the way; no `.Result` or `.Wait()`.
- [ ] Dependencies are injected through interfaces so the logic can be unit tested.
- [ ] Names are clear and methods do one thing.

## How to report
Point to the method, explain the risk, propose the fix.
