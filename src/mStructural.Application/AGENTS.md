# Application

Coordinate editable snapshots and analyses.

- Allowed direct dependencies — Solver and Persistence.
- Invariants — Invalidate stale output on edits and keep long computations cancellable.
- Entry points — Workspace, BuildingStudy.
- Focused check from repository root — `dotnet test mStructural.sln -c Release --filter FullyQualifiedName~Checks.History`.

Follow the root AGENTS.md for full verification.
