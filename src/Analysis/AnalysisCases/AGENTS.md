# Solver

Analysis execution for every model. Assembly, Procedures and Recovery do the work.

- Allowed direct project references — Cases, Model, Numerics, Elements, Results, Units.
- Invariants — Reuse sparse factors and accept cancellation. Preserve equilibrium and mode checks.
- Entry points — BuildingAnalysis, SystemAssembler, StaticProcedure and ModalProcedure.
- Focused check from repository root — `dotnet test mStructural.sln -c Release --filter FullyQualifiedName~BuildingChecks`.

Follow the root AGENTS.md for full verification.
