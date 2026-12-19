# E2K export to ETABS

Status: proposal, 19 Dec 2026, commit `e5033bb`. Decision D3 and the owner's requirement: **every object, definition and setup exports to an E2K text file that ETABS imports, keeping ETABS conventions.** MASTER rule 3: nothing enters the model that cannot be exported, or listed in the export report with its mapping. UI: Export to ETABS and Export Report (`UI_FORMS_SPEC.md` §7.8).

## 1. Pipeline

Export mirrors import, and both share one schema:

```
Import:  .e2k ─► E2kTokenizer ─► E2kParser ─► SourceCatalog ─► SourceToPhysical ─► PhysicalModel + ImportReport
Export:  PhysicalModel ─► PhysicalToSource ─► SourceCatalog ─► E2kWriter ─► .e2k + ExportReport
                                     shared: E2kSchema (keywords, section order, field order, units)
```

| Stage | Type | Owner | Rule |
|---|---|---|---|
| Semantic mapping | `PhysicalToSource` | Persistence `E2k/Export` | Reads `PhysicalModel` only. Never the analytical model, mesh, virtual joints, compiled loads or results (enforced by `LayerRules`, [ARCHITECTURE.md](ARCHITECTURE.md) §4) |
| Source model | `SourceCatalog`, `SourceRecord` (exist in Model) | Model | Same records the importer produces; export fills them |
| Writer | `E2kWriter` | Persistence `E2k/Export` | Formatting only, no engineering decisions |
| Schema | `E2kSchema` | Persistence `E2k/Schema` | One keyword and section table, replacing the sets in `EtabsCatalog` and `Etabs22` |
| Report | `ExportReport` | Persistence | Exact, Mapped, Not exported, with reasons |
| Command | `ExportE2k` | Application | Called by Desktop, CLI (`export-e2k`) and API |

## 2. Format rules

- **Target version:** the ETABS version the importer reads, ETABS 22 today. The program header records it; supporting another version adds a schema variant, not branches in the mapper.
- **Units:** one unit set per file, written in the controls section; every value converted once from SI at write time.
- **Sections:** written in the order ETABS writes them (stories from top, then grids, diaphragms, materials, sections, properties, points, lines, areas, assignments, loads, patterns, cases, combinations), as listed in `E2kSchema`.
- **Numbers:** invariant culture, shortest round-trip formatting (`"R"`), so import → export → import is exact.
- **Names:** in double quotes as ETABS writes them; a name ETABS cannot accept is renamed and the rename is reported.
- **Text encoding and line endings:** match a file saved by ETABS 22 (pin with a sample file in the tests); a non-ASCII name that cannot be written is reported.
- **Determinism:** objects written in label order within each story, so the same model gives a byte-identical file.

## 3. Conventions to preserve

The keywords named here are ones the importer already reads (`Etabs22`, `EtabsCatalog`); anything else is added to `E2kSchema` from the public ETABS documentation and checked against a file saved by ETABS.

| Item | Rule |
|---|---|
| Labels | Imported objects keep their source label and story. New objects get the next free label per story: points by number, C (column), B (beam), D (brace), F (floor), W (wall), as `docs/Conventions/Labels.md` already says |
| Unique names | Keep the source `UNIQUENAME`/`GUID` when present; otherwise leave them out and let ETABS assign |
| Stories and grids | Names, heights, elevations; grid systems and lines (`STORY`, `GRIDSYSTEM`, `GRID`). Story options the model does not use are passed through (§4) |
| Objects | Plan points plus story; lines and areas by point labels and story (`POINT`, `LINE`, `AREA`, `POINTASSIGN`, `LINEASSIGN`, `AREAASSIGN`). Joints off story levels use the same representation the importer reads; round-trip test R1 covers them |
| Local axes | `docs/Conventions/LocalAxes.md` already matches ETABS defaults (column 2 = +X, beam 2 = +Z, 3 = 1 × 2). Angles written as `ANG` in degrees with the ETABS sign |
| Frame assignments | Section, releases and partial fixity (`RELEASE`), insertion point (`CARDINALPT`), modifiers (`AMOD`, `A2MOD`, `A3MOD`, `JMOD`, `I2MOD`, `I3MOD`, `MMOD`, `WMOD`), output stations (`MAXSTASPC`, `MINNUMSTA`), auto mesh (`AUTOMESH`, `MESHATINTERSECTIONS`), end offsets and rigid zones |
| Area assignments | Property (`SHELLPROP`), modifiers (`F11MOD` … `V23MOD`, `MMOD`, `WMOD`), diaphragm (`DIAPH`), pier and spandrel labels (`PIER`, `SPANDREL`), uniform load set (`UNIFLOADSET`), auto mesh |
| Point assignments | Restraints (`RESTRAINT`), springs, diaphragm |
| Definitions | Materials (`MATERIAL`, `WEIGHTPERVOLUME`), frame sections (`FRAMESECTION`, `CONCRETESECTION`), shell properties (`SHELLPROP`, `MODELINGTYPE`, `SLABTYPE`, `WALLTHICKNESS`), diaphragms (`DIAPHRAGM`, rigid or semi-rigid), pier and spandrel names, functions (`FUNCTION`) |
| Loads | Patterns (`LOADPATTERN`, type, self-weight multiplier), point, line and area loads per pattern (`POINTLOAD`, `LINELOAD`, `AREALOAD`), uniform load sets (`SHELLUNIFORMLOADSET`), gravity direction and sign as ETABS defines them |
| Lateral loads | Wind and seismic pattern definitions (`WIND`, `WINDEXPOSURE`, `SEISMIC`), notional patterns; see §5 for what is mapped |
| Mass and analysis setup | Mass source (`MASSSOURCE`, `MASSSOURCELOAD`), load cases (`LOADCASE`), combinations (`COMBO`) |

## 4. Pass-through

Records the importer could not map are kept in `SourceCatalog` with their owner. A pass-through record can carry a directive that mStructural never validated, so only record types on an allowlist in `E2kSchema` (descriptive data such as groups, design overwrites, rebar definitions) pass through by default; any other type is written only if the user ticks it in the export dialog, and each one is listed in the report. On export:

- owner unchanged since import → the record is written back unchanged and listed as "passed through";
- owner edited or deleted → the record is dropped and listed as "stale source record", never written with outdated values.

## 5. No exact ETABS equivalent

Each item is written as the closest ETABS feature and listed under Mapped, with what may differ.

| Item | Written as | What may differ |
|---|---|---|
| Manual wind diaphragm loads (D8), mass-weighted split to joints (D9) | ETABS user-defined wind loads on diaphragms: Fx, Fy, Mz at the point of application | Rigid diaphragm: same result. Semi-rigid: ETABS distributes by its own rule, not by joint mass |
| Seismic coefficient (EN 1998-1 eq. 4.11) | ETABS user-coefficient seismic pattern, height exponent k = 1, eccentricity ratio | None expected for the linear distribution; ETABS computes W from its own mass source, so mass sources must match |
| Notional loads | ETABS notional load pattern: base pattern(s), ratio φ, direction | Patterns with several base patterns may need one notional pattern each; reported |
| Shell element MITC4 + QM6 (D10) | Shell property type (membrane, shell-thin, shell-thick); E2K stores no element formulation | ETABS uses its own shell element; small differences in displacements and forces |
| General quad-dominant mesh | ETABS default floor meshing with the same maximum size | Different mesh, so local results differ; totals should not |
| Gravity distribution (D4) | Matching ETABS slab load distribution where one exists | Reported where none exists |
| Virtual mesh joints, compiled loads, results, solver options and diagnostics thresholds | Not exported | ETABS rebuilds its own mesh and runs its own analysis |

## 6. Export report

One row per item: Item | Kind | Written as | Note, grouped Exact, Mapped, Passed through, Not exported. Saved next to the E2K with the same name and extension `.export.txt`. The UI shows it after every export; the CLI prints the counts and the path.

## 7. Verification

| Test | Method | Pass |
|---|---|---|
| R1 Round trip | import → export → import, every model in `benchmarks/Models` and the diagnostics models | Equal physical model (semantic comparison, formatting ignored) |
| R2 Determinism | export → import → export | Byte-identical file |
| R3 New objects | Model drawn from scratch, exported and re-imported | Labels follow §3; nothing lost |
| R4 Units | Export in kN·m, N·mm and kN·mm, re-import | Values equal to relative 1e-12 |
| R5 Pass-through | Edit one owner of a passed-through record | That record reported stale and not written; others unchanged |
| R6 Report | Every mapped item of §5 present in a test model | Each appears once with its note |
| R7 ETABS acceptance | On a machine with ETABS 22 (CI has none), by hand or by the ETABS API: open each exported file | Opens without warnings beyond those in the report; object counts, total mass and self-weight equal; base reactions per gravity pattern equal to 1e-6; first three periods within 1 % (frame-only) or 5 % (with shells), differences explained |
| R8 ETABS in the loop | Open the exported file in ETABS, save it as E2K from ETABS, import that file | Equal physical model to the original (the strongest round trip) |

R7 and R8 results are recorded in `docs/Verification` with the ETABS build number.
