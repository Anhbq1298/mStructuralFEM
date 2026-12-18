# Persistence

Read, convert and save native models.

- Allowed direct dependencies — Model.
- Invariants — Reject unsupported profiles and preserve v1 digests and SI conversions.
- Entry points — NativeBuilding, BuildingText, ProjectFile, ReferenceMesh.
- Focused check from repository root — `dotnet test mStructural.sln -c Release --filter FullyQualifiedName~NativeFiles`.

Follow the root AGENTS.md for full verification.
