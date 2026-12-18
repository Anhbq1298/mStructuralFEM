# Desktop

Windows desktop and editor host.

- Allowed direct project references — API, Application, Persistence, Solver, Viewport.
- Invariants — Keep dialogs in views and analysis off the dispatcher. Capture both themes and verify focus.
- Entry points — App, Shell, PhysicalEditor and BuildingWindow.
- Focused check from repository root — `dotnet test mStructural.sln -c Release --filter FullyQualifiedName~LayerRules`.

Follow the root AGENTS.md for full verification.
