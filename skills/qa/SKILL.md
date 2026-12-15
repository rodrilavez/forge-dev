# QA review

Use before a ticket moves to Done.

## Checklist
- [ ] Every acceptance criterion of the ticket has at least one test (unit or integration).
- [ ] Tests follow Arrange–Act–Assert and test one behavior each, with descriptive names.
- [ ] Edge cases are covered: empty input, null, boundaries, invalid values, duplicates.
- [ ] Error paths are tested, not only the happy path.
- [ ] Tests are deterministic: no real time, network or random values without control.
- [ ] The full test suite passes locally and in CI.
- [ ] Manual test steps are written in the ticket when something cannot be automated.

## How to report
List missing tests as concrete test names, e.g. `Pick_ReturnsNull_WhenOnlyAuthorHasSkill`.
