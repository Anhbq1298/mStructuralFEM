# Persistence

Versioned documents, E2K conversion and project IO.

- Allowed direct project references — Application, Model, Meshing, Units.
- Invariants — Preserve v1 digests, v2 identities and explicit SI conversions. Reject unsupported records.
- Entry points — NativeBuilding, BuildingText, ProjectFile and ReferenceMesh.
- Focused check from repository root — `dotnet test mStructural.sln -c Release --filter FullyQualifiedName~NativeFiles`.

Follow the root AGENTS.md for full verification.
