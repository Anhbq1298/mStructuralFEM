# Verification

Numerical and persistence regressions.

- Allowed direct project references — API, Application, Solver, Persistence, DesignCodes, xUnit.
- Invariants — Use synthetic inputs with independent expected values and explicit error bounds. Keep environment access in TestHost.
- Entry points — FrameConventions, BrowserParity, NativeFiles.
- Focused check from repository root — `dotnet test mStructural.sln -c Release --filter FullyQualifiedName~FrameConventions`.

Follow the root AGENTS.md for full verification.
