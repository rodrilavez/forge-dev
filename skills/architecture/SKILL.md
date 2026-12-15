# Architecture review

Use for new modules, new dependencies or changes that cross layers.

## Checklist
- [ ] The dependency rule holds: Api → Infrastructure → Core; Core has no I/O.
- [ ] The change fits an existing decision (ADR) or comes with a new ADR explaining the trade-off.
- [ ] External systems are behind an interface (queue, LLM, tracker) so they can be swapped.
- [ ] Configuration lives in one place and is environment-specific.
- [ ] Failure modes are handled: what happens if the database, the LLM or the file system fails?
- [ ] The design is the simplest one that meets the spec; no speculative abstractions.

## How to report
Describe the concern at the level of components and data flow, then the recommended change.
