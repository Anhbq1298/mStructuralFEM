# Architecture

Status: proposal, 19 Dec 2026, written against `Anhbq1298/mStructuralFEM` at commit `e5033bb`. Decisions D1 to D10 are in `MASTER_PROMPT.md` §2; this file does not repeat them.

This file owns: layers, the project map, namespaces, dependency rules, the process boundary and threading. Type-level detail is in [CLASS_MAP.md](CLASS_MAP.md).

## 1. Layers and data flow

```
Hosts            Desktop (WPF) · Viewport · CLI · MCP host · pipe host (D3)
                       │ commands and queries only
API + Application Session · CommandRegistry · queries · AnalysisRunner (injected)
                       │
Domain           PhysicalModel · definitions · assignments · loads · stories
                       │ validation
Meshing          analytical model compiler  ──►  AnalyticalModel (immutable)
                       │
Analysis         Elements ─► Assembly (DofMap) ─► Cases ─► Numerics
                       │
Results          ResultSet (bound to model revision and run)
                       │
Design · Viewport · API · reports · E2K export (physical model only)
```

Rules that follow from the flow:

- The solver never sees physical objects, labels or UI state. It sees `AnalyticalModel`, `DofMap` and matrices.
- Results flow back up only through queries bound to a model revision (as ADR-011 does today).
- E2K export reads the physical model, never the analytical model ([E2K_EXPORT.md](E2K_EXPORT.md)).
- Diagnostics flow back up through the same maps they came down: equation → `DofMap` → analytical node → physical joint and objects ([ILL_CONDITIONING.md](solver/ILL_CONDITIONING.md)).

## 2. Project map

Keep the 17 projects and the solution folders. Add folders inside projects. A new project needs an ADR and is allowed only where `LayerRules` cannot otherwise express a boundary; the one proposed below is the out-of-process client (§5).

| Layer | Project (assembly) | Folder | Today | Target role |
|---|---|---|---|---|
| Hosts | `mStructural.Desktop` | `Presentation/Desktop` | WPF shell, code-built UI | Composition root; registers elements, solver backends, design codes; Views per form (`UI_FORMS_SPEC.md`) |
| Hosts | `mStructural.Viewport` | `Rendering/Viewport` | 3D view | Adds diagnostics highlight and mechanism shape |
| Hosts | `mStructural.Cli` | `App/Cli` | CLI runner | Adds `export-e2k`, `dump-system`, `check-model` |
| API | `mStructural.API` | `API` | ETABS-like object facades | Model facades (P2), result facades and database tables (P9) |
| Application | `mStructural.Application` | `Application` | Commands, Session, queries | Unchanged role; `AnalysisRunner` injected behind an interface |
| Domain | `mStructural.Model` | `Domain` | Physical model, analytical records, truss | Composition refactor (P1); `Building` becomes `AnalyticalModel` in `Domain/Analytical` |
| Domain | `mStructural.Diagnostics`, `mStructural.Units` | `Domain/Diagnostics`, `Domain/Units` | Error codes, units | Unchanged |
| Geometry | `mStructural.Geometry` | `Geometry` | `V3`, `PointCoordinates` | Adds 2D polygon, plane projection and robust predicates used by the mesher |
| Meshing | `mStructural.Meshing` | `Meshing` | `Meshing.Build` (fan triangles) | Analytical compiler and mesher ([MESHING.md](MESHING.md)) |
| Analysis | `mStructural.Elements` | `Analysis/Elements` | `IElementFormulation<T>`, Frame, T3, DKT, MITC3 | `IElement` contract, `ElementCatalog`, Quad4Shell (D10) |
| Analysis | `mStructural.Numerics` | `Analysis/Numerics` | `Sparse`, `OrderedFactor`, `Eigen` | CSC, ordering, solver backends, eigen (solver/README.md) |
| Analysis | `mStructural.Cases` | `Analysis/Cases` | Case records, `ISolver`, `IBuildingSolver` | Case contracts, `IAnalysisCase`, `IAnalysisContext` |
| Analysis | `mStructural.Solver` | `Analysis/AnalysisCases` | `BuildingAnalysis`, `DiaphragmMap`, `Truss` | `Assembly/` (DofMap, assemblers), case strategies, `AnalysisRunner` |
| Results | `mStructural.Results` | `Analysis/Results` | `BuildingResult`, `ResultStore` | `ResultSet`, `ResultDiagnostics` |
| Design | `mStructural.DesignCodes` | `Design/DesignCodes` | `ElasticScreen` | `IDesignCode` plug-ins, Eurocode only (D7) |
| Infrastructure | `mStructural.Persistence` | `Infrastructure/Interop` | E2K reader, project files, migration | `E2k/Import`, `E2k/Export`, `E2k/Schema`, persistence |

## 3. Namespaces

Today namespaces do not match projects (`mStructural.Solver` and `mStructural.Cases` share `Structural.Analysis.AnalysisCases`; `mStructural.Geometry` uses `Structural.Core.Domain`; `mStructural.Numerics` uses `Structural.Core.Numerics`; Persistence uses `Structural.Application.Interop`). ADR-011 says to preserve existing public namespaces, so the rename below happens only if a new ADR supersedes that clause; then in one commit at the start of P8, after the solver split, with `LayerRules` and `docs/Architecture/INDEX.md` updated in the same commit (MASTER rule 14). Without that ADR the mismatch stays and is recorded in `INDEX.md`.

Proposed scheme `Structural.<Layer>.<Module>`, only with that ADR:

| Project | Namespace now | Proposed |
|---|---|---|
| `mStructural.Model` | `Structural.Core.Domain` | `Structural.Core.Domain` (keep) |
| `mStructural.Geometry` | `Structural.Core.Domain` | `Structural.Core.Geometry` |
| `mStructural.Meshing` | `Structural.Analysis.Meshing` | `Structural.Analysis.Meshing` (keep) |
| `mStructural.Elements` | `Structural.Analysis.Elements` | keep |
| `mStructural.Numerics` | `Structural.Core.Numerics` | `Structural.Analysis.Numerics` |
| `mStructural.Cases` | `Structural.Analysis.AnalysisCases` | `Structural.Analysis.Cases` |
| `mStructural.Solver` | `Structural.Analysis.AnalysisCases` | `Structural.Analysis.Solver` |
| `mStructural.Results` | `Structural.Analysis.Results` | keep |
| `mStructural.Persistence` | `Structural.Application.Interop` | `Structural.Infrastructure.Interop` |
| `mStructural.API` | `Structural.Application.StructuralAPI` | `Structural.Application.Api` |

## 4. Dependency rules

Project references today (from the `.csproj` files) are already one-directional. Keep them, and add these `LayerRules` (NetArchTest) checks, each with a failing-case test:

| Rule | Why |
|---|---|
| `Numerics` references nothing in the solution | Solvers stay replaceable and testable on raw matrices |
| `Elements` references `Model` (and `Numerics` for dense helpers) only; never `Cases` or `Solver` | An element knows nothing about cases |
| `Cases` does not reference concrete element types | Cases work through `IElement` |
| Only `Solver` references `Numerics` backends; nothing outside `Numerics` references MKL types or P/Invoke | D2: the backend is a detail |
| `Application` does not reference `Solver`; it gets `IAnalysisRunner` from the host | Composition root decides |
| Types in `…Interop.E2k.Export` do not depend on `Structural.Analysis.*` or `Meshing` | Export reads the physical model only |
| WPF only in `Desktop` and `Viewport` (existing rule) | Headless core |
| The pipe client assembly (§5) references no core assembly | D3: hosts never load the core |

## 5. Process boundary (D3)

- mStructuralFEM runs as its own process. Desktop loads the core in process, as today.
- Other hosts (Grasshopper/MGT, scripts, ETABS-side tools) talk to it over files (`.mstructural`, E2K) or a local JSON channel: a named pipe server inside the app or the CLI, and the MCP host (P2). Both expose the same command and query registries, so the same edit through UI, API, MCP or pipe gives the same snapshot (Phase 8 gate).
- Messages are versioned DTOs: `{ "v": 1, "command": "DrawFrame", "args": {…} }` and query equivalents; units are SI in messages.
- Access: the pipe is local only, created with an ACL that grants the current Windows user only, and refuses remote clients. A client must complete a handshake with a per-session token that the app writes to a file readable only by that user. The app shows when a client is connected, and a setting turns the pipe off (default off until the user enables it). Edits through the pipe go through the same commands, validation, lock and undo as the UI.
- Proposed new project `mStructural.Client` (targets `netstandard2.0` so Rhino 7 and 8 can load it): DTOs and a pipe client only. Needs an ADR because it is a new project.

## 6. Threading and cancellation

- Analysis never runs on the WPF dispatcher (Desktop `AGENTS.md`).
- `CancellationToken` flows through compile, assembly, factorization and recovery. PARDISO cannot stop inside one phase, so cancellation is checked between its phases and between load cases (solver/S3_LINEAR_STATIC.md).
- Native threads: the MKL thread count is an analysis option (default: physical cores); the managed backend is single-threaded until profiling says otherwise.
- Snapshots are immutable, so the UI may read the model while analysis runs on a snapshot.

## 7. Verification of this document

| Check | How |
|---|---|
| Project references match §4 | `tests/Architecture/LayerRules.cs`, one rule per row, each with a deliberately failing fixture |
| Namespaces match §3 after the rename | A `LayerRules` test that every type's namespace starts with its project's namespace |
| No core assembly in the client | Inspect `mStructural.Client` references in a test |
