# Architecture

Enforce direct and compiled dependency boundaries.

- Allowed direct dependencies — Desktop, Cli, NetArchTest.Rules and xUnit.
- Invariants — Check the project graph and compiled assemblies. Permit dialogs only in Desktop views.
- Entry points — LayerRules.
- Focused check from repository root — `dotnet test mStructural.sln -c Release --filter FullyQualifiedName~LayerRules`.

Follow the root AGENTS.md for full verification.
