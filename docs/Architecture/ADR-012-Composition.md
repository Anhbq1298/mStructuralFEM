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

## Progress

The abstract records are gone. PointObject, FrameObject, LinkObject and AreaObject are sealed and expose IStructuralObject. FloorObject and WallObject are now the Floor and Wall roles of AreaObject. This removes public types, so callers must use AreaObject.Floor and AreaObject.Wall.

AreaObjectConverter keeps the version 2 layout, including property order, because the checksum covers it. PhysicalV2Files reopens three files written before the change and requires identical bytes on save. Validation rejects a diaphragm on a wall and pier or spandrel labels on a floor, which version 2 cannot store.

Definitions now include diaphragms, link properties, grids, groups and section modifiers, with display colours on materials, sections and links. Points carry springs and added mass. Areas carry ten modifiers, an axis angle and the Opening role. Section and object modifiers multiply and are applied once, in Meshing. Definition commands rename a name with all its references and refuse to delete one in use.

New fields are omitted when unset, so existing version 2 checksums hold. AnalysisSupport lists valid data that cannot be analysed yet: joint springs, added mass, openings, directional shell modifiers, rotated shell axes and semi-rigid diaphragms. These models can be saved. Analysis rejects them with MS1203.

Two differences from the class map:

- Identity stays as flat properties behind IStructuralObject. Grouping them in a record would only add a level of access.
- FrameObject and LinkObject stay separate sealed records. A frame assignment therefore cannot attach to a link. Merging them into LineObject waits for the truss merge in MP-P8.

## File version 3

PhysicalSchema writes version 2 unless the model uses a field that version 2 lacks. Both versions open. A version 2 file that contains version 3 fields is rejected, so an old reader never drops them silently.

## Diaphragm names across floors

FloorRules used to reject a name used on more than one level. It now treats each level as a separate rigid body, which is the ETABS convention. Models that were valid before give the same results.

## Loads and cases

PhysicalModel.Loads holds one typed list per load kind. Geometry commands move loads with their objects, so dividing, joining, reversing, splitting, merging and copying keep the total force and moment. Extending or trimming a frame keeps relative load positions, so its resultant changes.

Case options are one record per case kind. NonlinearStaticOptions asks for every step control because the ETABS defaults are not confirmed. The domain records do not replace CaseRegistry yet. That happens with the solver split in MP-P8.

## E2K exchange

E2kExporter writes the physical model and E2kImporter reads it back with a report. BuildingText stays as the strict reader for the regression models. The exporter writes only keywords the repository's readers already know, and these come from synthetic samples. One private model saved by ETABS 22.7 has since confirmed PANEL for walls, Cartesian grids, uniaxial bar materials, ONEWAYLOADDIST, INITCOND, Envelope, iterative P-Delta and the Other pattern type. That model is not in the repository. Lengths, areas and load totals per pattern from the raw text matched the import within 1e-14 relative. A floor with a chosen gravity distribution can be stored without meeting the membrane support rules, because MS1203 stops its analysis. No exported file has been opened in ETABS 22, so checks R7 and R8 of the export design are open.

- Grids, openings, groups, joint springs, joint mass, end offsets, partial fixity, links and colours are reported as not transferred.
- Object stiffness modifiers move to a copy of the section. General sections become an equivalent square with modifiers. Both are reported as mapped.
- Joints off story levels, coincident joints and downward members are rejected.
- The exporter maps the model directly to text. The design's shared SourceCatalog step and the pass-through of imported records are not built yet.

## Regression baseline

Recorded at commit 4803178 with .NET SDK 10.0.202 on Windows x64. The build had no warnings or errors and 126 tests passed (100 Verification, 26 Architecture).

Run scripts/regression.ps1 after a Release build. It compares eight CLI outputs byte for byte with benchmarks/ExpectedResults/Regression. Re-recording needs an ADR that explains the numerical change. Floating-point output can differ on another runtime or processor, so compare on the recording configuration first.

## Finding

The CLI case batch writes cases in a different order on each run, because it serializes an ImmutableDictionary with randomized string hashing. The values are identical. The script sorts the named blocks before comparing. The output order itself is not fixed yet.
