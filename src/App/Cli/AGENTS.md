# Cli

Command-line conversion and analysis host.

- Allowed direct project references — Application, Persistence, Solver, DesignCodes.
- Invariants — Use shared services. Reject unknown switches and protect inputs from output writes.
- Entry points — Program.cs.
- Focused check from repository root — `dotnet test mStructural.sln -c Release --filter FullyQualifiedName~LayerRules`.

Follow the root AGENTS.md for full verification.
