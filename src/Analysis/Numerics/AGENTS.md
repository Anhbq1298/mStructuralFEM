# Numerics

Sparse algebra and eigenanalysis.

- Allowed direct project references — None.
- Invariants — Use one triangle, reject poor pivots and bound projection sizes. Follow ADR-003.
- Entry points — Sparse, OrderedFactor, Eigen, DriftFactor.
- Focused check from repository root — `dotnet test mStructural.sln -c Release --filter FullyQualifiedName~Chains`.

Follow the root AGENTS.md for full verification.
