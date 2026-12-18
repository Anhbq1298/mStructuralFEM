# Solver

Assemble elements and recover structural response.

- Allowed direct dependencies — Model and Numerics.
- Invariants — Honor cancellation, shared axes and end signs. Verify equilibrium and rigid modes.
- Entry points — Elements, ThinShell, BuildingAnalysis, Truss.
- Focused check from repository root — `dotnet test mStructural.sln -c Release --filter FullyQualifiedName~BuildingChecks`.

Follow the root AGENTS.md for full verification.
