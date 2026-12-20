# C# delivery roadmap

Track implementation against the [architecture baseline](docs/Architecture/Specification.md) and [operation registry](docs/Architecture/Coverage.md). The module migration is documented in [ADR-011](docs/Architecture/ADR-011-Modules.md).

## Phases

The refactor follows [todo/MASTER_PROMPT.md](todo/MASTER_PROMPT.md). Only these phases have numbers. Task IDs use the same numbers with the prefix MP.

| Phase | State |
|---|---|
| MP-P0 Baseline | Complete. [ADR-012](docs/Architecture/ADR-012-Composition.md) |
| MP-P0b UI re-analysis | Complete. [Gap list](docs/UI/INVENTORY.md). Separate approval waived by the owner |
| MP-P1 Model objects | Complete for data, validation, commands and forms |
| MP-P2 Files and I/O | Partial. Version 3 files, E2K export and reported import done. Grids done. Reading checked against one model saved by ETABS 22.7. Pass-through, most load records, API, MCP and pipe hosts open. No exported file has been opened in ETABS 22 |
| MP-P3 Geometry editing | Partial. Commands, checks, filters, forms and window selection done. Shells of any outline and openings done |
| MP-P4 Modelling helpers | Partial. Replicate, extrude, grid drawing, template, stack and similar-story queries and forms done. Snaps, the template form and the ETABS comparison open |
| MP-P5 Loads, cases and combinations | Partial. Data, validation, commands, files and confirmed text records and main forms done. Spectrum, buckling and nonlinear case forms and the ETABS check open. All linear static and modal cases and the combinations run from the editor with every assigned load |
| MP-P6 Forms and viewer | Partial. Define, Edit, Draw, Select and Assign forms, model lock, multiple selection, colour-by and support symbols done. Information forms, template and snap forms, lateral load forms, icons and most previews open |
| MP-P7 Compiler and meshing | Partial. Quad element, automatic mesh, reordered factor, settings form and report done. [ADR-014](docs/Architecture/ADR-014-Meshing.md) has two points for the owner. Settings per object, refinement, equal-displacement constraints and the gmsh comparison open |
| MP-P8 Linear solver | Partial. Solver split, element contract, compiled loads and linear static cases on one factor done. Directional shell modifiers, ill-conditioning report and PARDISO decision open |
| MP-P9 Results | Partial. Reaction, displacement, drift, frame, shell and modal tables with CSV done. Story forces, diagrams, contours and the ETABS comparison open |
| MP-P10 Modal, P-Delta, buckling and spectrum | Partial. Eigen modal cases and both P-Delta presets run. Buckling, spectrum and Ritz cases and the ETABS check open |
| MP-P11 and MP-P12 | Planned |

## Review of 2026-12

An architecture review came before phase MP-P8. Its work is recorded as Review tasks in [tasks.json](tasks.json).

| Topic | State |
|---|---|
| Solver split and element catalog | Done. [ADR-015](docs/Architecture/ADR-015-OneModel.md) |
| One model for trusses and buildings | Done. [ADR-015](docs/Architecture/ADR-015-OneModel.md) |
| Immutable results with object IDs | Done |
| Keys separate from names | Done. [ADR-016](docs/Architecture/ADR-016-KeysAndNames.md) |
| Editor split into ViewModels | Done. [ADR-017](docs/Architecture/ADR-017-EditorViewModels.md) |
| Shared rules of forms, results and files | Done. [ADR-017](docs/Architecture/ADR-017-EditorViewModels.md) |
| Analysis of assigned loads | Done for linear static cases. [ADR-018](docs/Architecture/ADR-018-LoadPath.md) |
| Comparison with ETABS 22 | Open. Needs the program |

## Capabilities

Partial means that at least one workflow exists and scope remains.

| Area | State | Current work and remaining scope |
|---|---|---|
| Solution and layers | Implemented | .NET 10 solution, dependency checks and separate WPF rendering. |
| Data model and commands | Partial | Typed identities, SI units, immutable snapshots, transactions and committed change events. Expand definition registries. |
| Headless API | Partial | Separate headless API with object edits, analysis and revision-bound station queries. Extend assignment and query coverage against the ETABS 22 inventory. |
| Explorer and inspector | Partial | Explorer, property panel and drawing run in ViewModels without a window. Add progress tracking. |
| Viewport | Partial | Viewport picking and drawing. Extend snapping and selection tools. |
| Definitions | Partial | Section and material records. Extend editable definitions. |
| Object edits | Partial | Frame and shell edits. Extend supported assignment types. |
| Loads and cases | Partial | Case registry, combinations and mass settings. Expand case types. |
| Files and history | Partial | Versioned files and undo history. Add editable tables. |
| Meshing | Partial | Meshing and physical links. Extend opening and connectivity support. |
| Linear analysis | Partial | Sparse linear analysis. Add line and area springs. |
| Results | Partial | Reactions, modes, element recovery and static frame force API. Extend contours. |
| ETABS 22 exchange | Partial | ETABS text inspection and synthetic verification. External solver validation pending. |
| Dynamics | Partial | Modal and response spectrum previews. Extend benchmarks. |
| Stability | Partial | Story P-Delta approximation. General nonlinear equilibrium pending. |
| Design | Partial | Elastic screening only. Code design pending. |
| Release | Partial | Publish checks and regression tests. Production qualification pending. |

## Earlier milestones

Work before the master plan is recorded in [tasks.json](tasks.json) as History, Platform and Architecture tasks. Those milestones are closed, and what they left open moved to the phases above.
