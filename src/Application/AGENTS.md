# Application

Command execution, sessions and analysis queries.

- Allowed direct project references — Persistence, Solver, DesignCodes, Meshing.
- Invariants — Validate before publication. Keep stale output out of the current revision.
- Entry points — Session, CommandRegistry, Workspace and BuildingStudy.
- Focused check from repository root — `dotnet test mStructural.sln -c Release --filter FullyQualifiedName~SessionChecks`.

Follow the root AGENTS.md for full verification.
