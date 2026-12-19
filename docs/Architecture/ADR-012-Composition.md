# ADR-012 Domain composition and refactoring baseline

Accepted for phase MP-P1 of [the master plan](../../todo/MASTER_PROMPT.md). Supersedes the object inheritance paragraph of [ADR-004](ADR-004-PhysicalAnalytical.md).

## Decision

PointObject, LineObject and AreaObject become independent sealed records composed of identity, geometry or topology, a typed property reference, assignments and metadata. IStructuralObject exposes identity for queries and holds no behaviour. Beam, column, brace, floor and wall are roles. ObjectId stays the only persistent identifier.

Version 1 and version 2 files stay readable and their digests are checked against their original encoding. Version 3 arrives in MP-P2.

## Divergences at the baseline

| Today | Target | Phase |
|---|---|---|
| StructuralObject, LineObject and AreaObject are abstract records | Three sealed records | MP-P1 |
| FloorObject and WallObject are types | Role assignment on AreaObject | MP-P1 |
| MembraneScale and BendingScale | Independent shell modifiers | MP-P1 |
| Diaphragm is free text on points and floors | Shared definition with a typed ID | MP-P1 |
| No grids, joint springs, joint mass or display colours | Definitions and assignments | MP-P1 |
| LoadPattern is the only load concept | Load repository, cases and combinations as data | MP-P5 |
| Session.Publish and AnalyzeAsync clear Output | Keep the last result and mark it stale | MP-P8 |
| BuildingAnalysis.Solve owns numbering, assembly, cases and recovery | DofMap, assemblers and runners | MP-P8 |

[The class map](../../todo/design/CLASS_MAP.md) has the full list.

## Regression baseline

Recorded at commit 4803178 with .NET SDK 10.0.202 on Windows x64. The build had no warnings or errors and 126 tests passed (100 Verification, 26 Architecture).

Run scripts/regression.ps1 after a Release build. It compares eight CLI outputs byte for byte with benchmarks/ExpectedResults/Regression. Re-recording needs an ADR that explains the numerical change. Floating-point output can differ on another runtime or processor, so compare on the recording configuration first.

## Finding

The CLI case batch writes cases in a different order on each run, because it serializes an ImmutableDictionary with randomized string hashing. The values are identical. The script sorts the named blocks before comparing. The output order itself is not fixed yet.
