# Results

Immutable record contracts shared by analysis and design.

- Allowed direct project references — Model.
- Invariants — Keep array order consistent with the solver snapshot. Never mutate published arrays.
- Entry points — Result, BuildingResult, Study and Mode.
- Focused check from repository root — `dotnet test mStructural.sln -c Release --filter FullyQualifiedName~BrowserParity`.

Follow the root AGENTS.md for full verification.
