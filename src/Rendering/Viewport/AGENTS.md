# Viewport

Windows projection, picking and scene drawing.

- Allowed direct project references — Model, Results.
- Invariants — Share projection with picking. Keep the viewport independent of desktop layout and dialogs.
- Entry points — Scene, PhysicalViewport and ViewportViewModel.
- Focused check from repository root — `dotnet test mStructural.sln -c Release --filter FullyQualifiedName~LayerRules`.

Follow the root AGENTS.md for full verification.
