# Solver

Analysis execution for trusses, buildings and spectra.

- Allowed direct project references — Cases, Model, Numerics, Elements, Results, Units.
- Invariants — Reuse sparse factors and accept cancellation. Preserve equilibrium and mode checks.
- Entry points — Truss, BuildingAnalysis and Recovery.
- Focused check from repository root — `dotnet test mStructural.sln -c Release --filter FullyQualifiedName~BuildingChecks`.

Follow the root AGENTS.md for full verification.
