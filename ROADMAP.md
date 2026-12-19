# C# delivery roadmap

Track implementation against the [architecture baseline](docs/Architecture/Specification.md) and [operation registry](docs/Architecture/Coverage.md). The module migration is documented in [ADR-011](docs/Architecture/ADR-011-Modules.md).

These P00 through P16 labels map existing work into the expanded specification. Historical Platform milestones below keep their original numbering. Partial means at least one workflow exists and scope remains.

| Phase | State | Current work and remaining scope |
|---|---|---|
| P00 | Implemented | .NET 10 solution, dependency checks and separate WPF rendering. Complete MVVM separation remains in P03. |
| P01 | Partial | Typed identities, SI units, immutable snapshots, transactions and committed change events. Expand definition registries. |
| P02 | Partial | Separate headless API with object edits, analysis and revision-bound station queries. Extend assignment and query coverage against the ETABS 22 inventory. |
| P03 | Partial | WPF inspector and explorer. Expand ViewModels and add progress tracking. |
| P04 | Partial | Viewport picking and drawing. Extend snapping and selection tools. |
| P05 | Partial | Section and material records. Extend editable definitions. |
| P06 | Partial | Frame and shell edits. Extend supported assignment types. |
| P07 | Partial | Case registry, combinations and mass settings. Expand distributed loads and case editing. |
| P08 | Partial | Versioned files and undo history. Add editable tables. |
| P09 | Partial | Meshing and physical links. Extend opening and connectivity support. |
| P10 | Partial | Sparse linear analysis. Expand load and element coverage. |
| P11 | Partial | Reactions, modes, element recovery and static frame force API. Extend contours. |
| P12 | Partial | ETABS text inspection and synthetic verification. External solver validation pending. |
| P13 | Partial | Modal and response spectrum previews. Extend benchmarks. |
| P14 | Partial | Story P-Delta approximation. General nonlinear equilibrium pending. |
| P15 | Partial | Elastic screening only. Code design pending. |
| P16 | Partial | Publish checks and regression tests. Production qualification pending. |

# Master plan phases

The refactor follows [todo/MASTER_PROMPT.md](todo/MASTER_PROMPT.md). These phases carry an MP prefix, because P0 to P12 there differ from the milestones below.

| Phase | State |
|---|---|
| MP-P0 Baseline | Complete. [ADR-012](docs/Architecture/ADR-012-Composition.md) |
| MP-P0b UI re-analysis | Complete. [Gap list](docs/UI/INVENTORY.md). Separate approval waived by the owner |
| MP-P1 Model objects | Complete for data, validation, commands and forms |
| MP-P2 Files and I/O | Partial. Version 3 files, E2K export and reported import done. Grids done. Reading checked against one model saved by ETABS 22.7. Pass-through, most load records, API, MCP and pipe hosts open. No exported file has been opened in ETABS 22 |
| MP-P3 Geometry editing | Partial. Commands, checks, filters, forms and window selection done. Areas over four corners open |
| MP-P4 Modelling helpers | Partial. Replicate, extrude, grid drawing, template, stack and similar-story queries and forms done. Snaps, the template form and the ETABS comparison open |
| MP-P5 Loads, cases and combinations | Partial. Data, validation, commands, files and confirmed text records and main forms done. Diaphragm load forms and the ETABS check open. Nothing here is analysed yet |
| MP-P6 Forms and viewer | Partial. Define, Edit, Draw, Select and Assign forms, model lock, multiple selection, colour-by and support symbols done. Information forms, template and snap forms, lateral load forms, icons and most previews open |
| MP-P7 Compiler and meshing | Partial. Quad element, automatic mesh, reordered factor, settings form and report done. [ADR-014](docs/Architecture/ADR-014-Meshing.md) has two points for the owner. Settings per object, refinement, equal-displacement constraints and the gmsh comparison open |
| MP-P8 to MP-P12 | Planned |

# Native milestones

- P0 Foundation (reviewed) Reference inventory. Some licenses unresolved, excluded from runtime
- P1 Desktop (partial) Truss editor and separate read-only building results window. Multi-edit, system theme, search, migration and accessibility audit pending
- P2 Linear static (partial) Rectangular 3D frames, modifiers, local axes and paired I-end moment releases. Offsets, other releases and general loading pending
- P3 Buildings (partial) Native .mstructural snapshot and full-model gravity and modal regression against three reference paths. Shared mesh, load and mass preparation. Two near-zero linear base MZ exceptions. No general ETABS importer or iterative P-Delta.
- P4 Surfaces (partial) T3 membranes and thin DKT triangles on prepared meshes. Thick shells, general independent meshing, constraints and convergence studies pending
- P5 Advanced analysis (partial) Story mass P-Delta, sway stability multiplier and directional spectrum preview. Member buckling, iterative geometric analysis, wind and seismic generators and directional combination pending
- P6 Design (partial) Elastic end stress screening against user limit. No code-based steel, concrete or composite design
- P7 Release (partial) Local publish, ordered sparse factorization, low-rank drift correction and regression checks. No installer, broad profiling, clean-machine audit or release approval
