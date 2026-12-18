# Desktop

WPF host for modeling and results.

- Allowed direct dependencies — Application.
- Invariants — Keep dialogs in views and solve off the dispatcher. Capture both themes and verify focus.
- Entry points — App, Shell, BuildingWindow, Scene.
- Focused check from repository root — `dotnet test mStructural.sln -c Release --filter FullyQualifiedName~LayerRules`.

Follow the root AGENTS.md for full verification.
