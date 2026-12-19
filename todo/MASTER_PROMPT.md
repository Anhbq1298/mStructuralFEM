# mStructuralFEM: master refactoring prompt for the coding agent

Version 3, 19 Dec 2026. Written against `Anhbq1298/mStructuralFEM` at commit `e5033bb`.
This merges the owner's two specifications (core architecture, and ETABS-inspired WPF forms) with the architecture review of the current repository.
It is a target and a phase plan, not a list of implemented features.

**This is the only file a coding agent reads first.** Everything else is in the `design/` folder next to it and is read on demand, as the routing table in §0.1 says: `design/UI_FORMS_SPEC.md` (forms, dialogs, previews) and one design document per subject (architecture, class map, meshing, solver, ill-conditioning, E2K export), indexed in `design/README.md`. This file owns the decisions, principles, contracts, domain target, phases and rules; the design files do not repeat them, and this file does not repeat theirs.

---

## 0. How to use this prompt

1. Before editing, read the repository's root `AGENTS.md` and the `AGENTS.md` nearest the code you change. Open `ROADMAP.md`, `tasks.json`, `docs/Architecture/INDEX.md`, `docs/Architecture/Specification.md` and the ADRs only where the task touches them. Where this prompt and those files disagree, **stop and report the conflict** rather than picking one silently.
2. Work one phase at a time (section 8). Stop at each phase boundary and report evidence, regressions and limitations.
3. Do not start a phase until the previous phase's gate passes.
4. This folder lives in the repository at `todo/` (so `todo/MASTER_PROMPT.md` and `todo/design/`). Paths that start with `design/` are in this folder; paths that start with `docs/`, `src/`, `tests/` or `benchmarks/` are repository paths.
5. Keep the existing completion gates: `dotnet build mStructural.sln -c Release` and `dotnet test mStructural.sln -c Release`, zero warnings and errors.

### 0.1 Agent routing and context (token efficiency)

Pick the agent by what the task needs, and load only the context listed for it. Tiers, not model names, so the table does not go stale: **Claude, most capable tier**; **Claude, mid tier**; **Claude, small/fast tier**; **Codex** (well-specified, isolated tasks that can run in parallel).

| Task | Agent | Why | Load (besides §0, §0.1, §2, §9) |
|---|---|---|---|
| Phase gate review, ADRs, conflicts between this file and repo docs | Claude, most capable | Judgement across the whole design | Phase section, its design doc, the diff, the §10 report |
| P0 baseline: build, test, record regression outputs | Claude, small/fast | Mechanical | §8 P0 |
| P0b UI re-analysis: read the main window and the load pattern, load case and combination forms, gap list against ETABS and the spec, mockups | Claude, mid, reviewed by Claude, most capable | Judgement against ETABS behaviour | §8 P0b, `design/UI_FORMS_SPEC.md` §5 and §7.5, `design/solver/LOAD_CASE_OPTIONS.md`, `design/ICONS.md` |
| P1a–P1c model objects and definitions (points, grids, stories; frames; shells) | Claude, most capable (sets the domain shape) | Cross-cutting | §3, §6.1–6.5, `design/ARCHITECTURE.md`, `design/CLASS_MAP.md` §1–3 |
| P2a–P2c schema v3, save/open, E2K import refactor, exporter core and round trip | Claude, mid | Specified | §8 P2, `design/E2K_EXPORT.md` |
| P2 onward: E2K writers per record family | Codex, in parallel | Isolated, each with a round-trip test | `design/E2K_EXPORT.md` §2–3 and the one family |
| P3a–P3d geometry editing commands (points, frames, shells, common) | First command of each kind: Claude, mid. The rest: Claude, small/fast or Codex | Template work once the first is right | §8 P3 |
| P4 modelling helpers | Claude, mid | ETABS behaviour must be matched exactly | §8 P4 |
| P5a–P5c loads, mass source and lateral loads, cases and combinations (data) | Claude, mid | Specified | §6.6, `design/solver/LOAD_CASE_OPTIONS.md` |
| P6 UI shared bases and the first form of each family; viewer styling | Claude, mid, reviewed by Claude, most capable | Sets the pattern | `design/UI_FORMS_SPEC.md` §2–5 |
| P6 icons: convert `design/icons/` to WPF `DrawingImage` resources | Codex | Mechanical, conventions given | `design/ICONS.md` §1 |
| P6 further forms in a family | Claude, small/fast or Codex, copying the first form | Template work | `design/UI_FORMS_SPEC.md` §3 and that form's §7 entry only |
| P7a–P7b compiler, edge graph, robust predicates | Claude, most capable | Geometry robustness | `design/MESHING.md` §2–3.5, §3.9 |
| P7a–P7b mapped mesher, frame subdivision, quality metrics | Claude, mid. Property tests: Codex | Well defined | `design/MESHING.md` §3.6–3.7, §5, §7 |
| P7c MITC4 + QM6 element and general mesher | Claude, most capable. Benchmark runs: Codex | Numerical and algorithmic | §2 D10, `design/MESHING.md` §3.6, §7 |
| P8a–P8b solver split (pure move), DOFs and constraints, element contract and stiffness | Plan and first extraction: Claude, most capable. Remaining moves: Claude, mid | The first cut sets the seams | §8 P8, `design/CLASS_MAP.md` §5 and §7, `design/solver/S1_DOF.md`, `design/solver/S2_STIFFNESS.md` |
| P8c PARDISO binding, ill-conditioning (CSI bands, eigenvalues below shift), solver debug panel | Claude, most capable | Native interop and numerical diagnostics | `design/solver/S3_LINEAR_STATIC.md`, `design/solver/ILL_CONDITIONING.md` |
| P8b–P8c sparse storage, AMD, parity and `dump-system` tests | Claude, mid. Parity and SciPy tests: Codex | Specified | `design/solver/S2_STIFFNESS.md` §9, `design/solver/S3_LINEAR_STATIC.md` |
| P9 output extraction, tables, CSV, diagrams | Claude, mid. Table DTOs: Codex | Repetitive, specified | §8 P9, `design/ARCHITECTURE.md` §5 |
| P10a–P10d modal, P-Delta, buckling, RSA | Claude, most capable | Numerical formulation | `design/solver/S4_MODAL.md`, `design/solver/S5_PDELTA.md`, `design/solver/S8_BUCKLING_RSA.md` |
| P11 Eurocode design plug-ins | Clause interpretation and review: Claude, most capable. Implementation: Claude, mid | Code clauses need care | §8 P11 |
| P12a–P12b stiffness from a nonlinear case, nonlinear static | Claude, most capable | Hardest numerics | `design/solver/S6_STIFFNESS_FROM.md`, `design/solver/S7_NONLINEAR_STATIC.md` |
| Namespace rename commit (rule 14) | Claude, small/fast, then build and `LayerRules` | Mechanical | `design/ARCHITECTURE.md` §3 |
| Docs sync: `Coverage.md`, `tasks.json`, `ROADMAP.md` | Claude, small/fast | Mechanical | §10 report of the phase |
| A numerical test fails and the cause is unclear | Claude, most capable | Diagnosis | The failing test, its design doc section |

Context rules:

1. Read only this file's §0, §0.1, §2 and §9, then the row's Load column and the nearest `AGENTS.md` in the repository. Do not read every design file or the whole repository up front.
2. One row (or one phase) per session. Start the next session from the previous §10 report and the git diff, not from the previous transcript.
3. Cite sections instead of pasting design text into prompts or code comments.
4. A Codex task gets: the exact section, the files it may touch, and the test that must pass. It does not edit across projects. Its result is reviewed by Claude, mid tier or above, before merge.
5. Escalate to Claude, most capable when a contract has to change, two documents disagree, or a numerical result is not understood.

---

## 1. Objective

Turn mStructuralFEM into a native WPF, modular, object-based structural analysis platform whose modelling concepts follow the publicly documented CSI ETABS object model and workflows, implemented with strongly typed composition in C#/.NET 10 and WPF.

The aim is an architecture that later accepts RSA, true P-Delta, thick and layered shells, links, nonlinear analysis and code design **without changing the core again**.

Engineering correctness, data consistency and architectural stability come before feature count. Do not replicate ETABS internals or undocumented defaults.

---

## 2. Decisions

| # | Decision | Status |
|---|---|---|
| D1 | Truss and building workflows share **one analytical model and one element contract**. Truss becomes an element kind (3 DOF per node). `ISolver`, `Structure` and the truss `Result` are removed once the merge passes its regression gate. `.mstruct` files are read through an adapter. | **Decided** (owner, 19 Dec 2026) |
| D2 | Linear solver backend: **PARDISO (Intel oneMKL)** for production, behind `ILinearSolverFactory`, with a managed sparse LDLᵀ kept as the reference backend for small models and tests. Ill-conditioning and instability diagnostics must work the same on both backends (§5.4). | **Decided** (owner, 19 Dec 2026) |
| D3 | Interop is **out of process**: mStructuralFEM runs as its own application, and Grasshopper/MGT and other hosts talk to it through files (`.mstructural`, E2K) or a local JSON channel (named pipe or the MCP host) over the serializable command and query registries. Core assemblies are never loaded into a host. **Every object, definition and setup that ETABS can represent must export to an E2K text file that ETABS imports with ETABS conventions intact**; anything ETABS cannot represent (for example solver backend and diagnostic thresholds) is listed in the export report (Export below). | **Decided** (owner, 19 Dec 2026) |
| D4 | Gravity load distribution (direct FE loading, one-way, two-way) is a property of the **shell section**, not of any load assignment or uniform load set. Defaults: membrane slab selectable; shell thin, shell thick and walls use direct FE loading. The existing ADR-008 transfer of membrane gravity to perimeter beams becomes the first one-way/two-way implementation. | **Decided** (owner's forms specification) |
| D5 | Composition applies to the structural domain. The presentation layer may use **shallow** inheritance for dialog lifecycle (see `design/UI_FORMS_SPEC.md` §2). | **Decided** (owner's forms specification) |
| D6 | After a successful analysis the model is **locked** for engineering edits. Unlocking is explicit and marks results stale; results are never deleted silently. The lock is checked in the command commit path, under the same lock that publishes results, so an edit from a dialog that was already open cannot slip in after a run completes. Implement on top of the existing revision mechanism (ADR-011) and record the change in an ADR. | **Decided** (owner's forms specification) |
| D7 | **Eurocode only** for now (EN 1990, EN 1991, EN 1992, EN 1993, EN 1998), with the National Annex as a parameter (Singapore and CEN recommended values first). No other code appears in the UI, catalogues, combinations or generators. Other codes are a future extension point behind `IDesignCode` and the load generator interfaces, not options. | **Decided** (owner, 19 Dec 2026) |
| D8 | Lateral loads are assigned **manually per diaphragm** (wind forces, seismic coefficient, notional forces) and act in **global** directions. The compiler turns each story-diaphragm force into nodal forces on every analytical joint of that diaphragm, physical and virtual (shell-mesh and frame-mesh nodes). Automatic EN 1991-1-4 and EN 1998-1 generators stay later and optional. | **Decided** (owner, 19 Dec 2026) |
| D9 | A diaphragm force is split among its joints **mass-weighted** (w_i = lumped mass of joint i from the mass source), for wind, seismic and notional alike. For rigid diaphragms any weighting gives the same response; the rule matters for semi-rigid ones. | **Decided** (owner, 19 Dec 2026) |
| D10 | Quad shell element for the general mesher: **MITC4** for bending and transverse shear (thin and thick, no shear locking) with a bilinear membrane enhanced by **incompatible modes (QM6-type)** so walls do not lock in in-plane bending; drilling stiffness only at nodes where a frame end connects (the frame makes that rotation an active DOF, `design/solver/S1_DOF.md`). T3/DKT/MITC3 stay as the triangle fallback. | **Decided** (owner, 19 Dec 2026) |

---

## 3. Principles

These restate and extend ARCH-001 to ARCH-015 in `Specification.md`. They are not new rules on top of them.

### 3.1 Composition over inheritance

Today the domain uses inheritance:

```
StructuralObject (abstract record)
 ├── PointObject (sealed)
 ├── LineObject (abstract)
 │    ├── FrameObject (sealed)
 │    └── LinkObject (sealed)
 └── AreaObject (abstract, JSON-polymorphic)
      ├── FloorObject (sealed)
      └── WallObject (sealed)
```

The target is three independent sealed records built from typed components:

```
PointObject  = ObjectIdentity + PointGeometry + PointAssignments + ObjectMetadata
LineObject   = ObjectIdentity + LineTopology + LinePropertyRef + LineAssignments + ObjectMetadata
AreaObject   = ObjectIdentity + SurfaceTopology + AreaPropertyRef + AreaAssignments + ObjectMetadata
```

- A minimal `IStructuralObject` interface for identity and querying is allowed. No abstract base class sharing behaviour.
- Engineering role (beam, column, brace, slab, wall...) is an assignment with automatic detection and user override, not a type. Role is also independent of formulation: Beam/Column/Brace are roles, Euler-Bernoulli/Timoshenko/Truss are formulations; Slab/Wall/Ramp are roles, Membrane/Shell Thin/Shell Thick are formulations.
- What a line object *is* (frame, truss, cable, link) follows from its property reference, not from a subclass. Type the property reference so that frame-only assignments cannot attach to a link.
- No dictionary-based ECS. Use sealed records, immutable collections, typed IDs, typed assignment components and explicit validation.

### 3.2 Independent concepts

Keep these separable so that changing one does not force changes in the others: geometry, topology, engineering role, material, section, object assignment, load assignment, analytical formulation, discretization, analysis results, design results, presentation state.

### 3.3 Layer flow

```
Physical model (Domain)
  → validation
  → analytical model compiler (Meshing)
  → AnalyticalModel (immutable snapshot)
  → element formulations (Analysis/Elements)
  → assembly + constraints (DofMap)
  → case strategies + numerics
  → ResultSet (revision-bound)
  → design, viewport, API, reports
```

The solver never depends on WPF, rendering, user interaction or physical editing.

---

## 4. Target architecture mapped onto the existing solution

Keep the current 17 projects, solution folders and `LayerRules`. Do not add projects, move projects or split the test projects for appearance; add folders inside existing projects. A new project is allowed only where `LayerRules` cannot otherwise express a required boundary, and it needs an ADR; the one planned is the out-of-process client `mStructural.Client` (P2). The project map, namespaces, dependency rules, process boundary and threading are in `design/ARCHITECTURE.md`. Every key type, its owner project, its identity and what it replaces (including the current divergences, such as the 300-line `BuildingAnalysis.Solve`) are in `design/CLASS_MAP.md`.

---

## 5. Core contracts

Names are indicative. Keep SI units, immutable snapshots and cancellation everywhere.

### 5.1 Elements

```csharp
public interface IElement
{
    ElementId Id { get; }
    PhysicalOwner Owner { get; }                // physical object ID + parametric position
    ReadOnlySpan<NodeDof> Dofs { get; }         // no hard-coded 3 or 6 DOF
    void Stiffness(Span<double> k);             // dense n×n, global axes
    void Mass(MassOptions options, Span<double> m);
    void EquivalentLoads(ElementLoad load, Span<double> f);
    ElementResponse Recover(ReadOnlySpan<double> u, ElementLoad? load);
}

public interface IGeometricElement : IElement   // P10
{
    void GeometricStiffness(ElementResponse preload, Span<double> kg);
}

public interface IElementFactory
{
    ElementKind Kind { get; }                   // Frame3D, Truss, T3Membrane, DKT, MITC3
    IElement Create(AnalyticalElement record, AnalyticalModel model);
}
```

`ElementCatalog` maps `ElementKind → IElementFactory` and is filled at the composition root. Adding an element must not touch the solver. One interface call per element is fine; do not dispatch per matrix entry and do not allocate in assembly loops.

### 5.2 Assembly and constraints

```csharp
public sealed class DofMap                       // restraints, diaphragms, equal DOF, rigid links
{
    public int FreeCount { get; }
    public void Scatter(ReadOnlySpan<NodeDof> dofs, ReadOnlySpan<double> ke, ITripletSink k);
    public double[] Project(double[] full);      // F → TᵀF
    public double[] Expand(double[] reduced);    // a → Ta
}

public interface ISystemAssembler
{
    SparseMatrix Stiffness(AnalyticalModel m, DofMap d, CancellationToken t);
    SparseMatrix Mass(AnalyticalModel m, DofMap d, MassSource s, CancellationToken t);
    double[] Loads(AnalyticalModel m, DofMap d, LoadPatternId p, CancellationToken t);
}
```

Physical object IDs are never matrix indices.

### 5.3 Cases

```csharp
public interface IAnalysisCase
{
    CaseId Id { get; }
    IReadOnlyList<CaseId> DependsOn { get; }     // e.g. P-Delta depends on a gravity case
    CaseResult Run(IAnalysisContext context, CancellationToken t);
}
```

`IAnalysisContext` exposes the model, `DofMap`, assembler, `ILinearSolverFactory`, `IEigenSolver`, earlier case results and progress. `AnalysisRunner` orders cases by `DependsOn` and reuses factors.

### 5.4 Numerics and diagnostics (D2)

```csharp
public interface ILinearSolverFactory { ILinearFactor Factor(SparseMatrix k, FactorOptions o, CancellationToken t); }
public interface ILinearFactor : IDisposable { void Solve(ReadOnlySpan<double> b, Span<double> x, int rhsCount); FactorDiagnostics Diagnostics { get; } }
public interface IEigenSolver { Eigenpair[] Lowest(SparseMatrix k, SparseMatrix m, int count, CancellationToken t); }
```

PARDISO (oneMKL) is the production backend and a managed LDLᵀ the reference (D2); both report the same diagnostics. ADR-003 (no automatic stabilization) stays in force for results: a factor with any perturbed or replaced pivot never produces results. Using pivot perturbation only to finish a factorization for diagnostics is a change to ADR-003's wording, recorded as an amendment to that ADR in P8 before the code lands. Details: `design/solver/README.md` (DofMap, constraints, assembly, PARDISO settings, eigen and Sturm check) and `design/solver/ILL_CONDITIONING.md` (model check, digits lost, mapping to joints, mechanism shape, analysis log).

### 5.5 Results

`ResultSet` is immutable and bound to the model revision and analysis run. It holds node, element, object (via the object-to-element map) and global results per case and step or mode. Combinations and envelopes are computed on query and never assumed simultaneous. When the model changes, results are stale and the UI must say so. The session keeps the last published `ResultSet` with the revision it was computed for, marks it stale after an edit, and keeps it while a new run is pending, cancelled or failed; only a successful run replaces it. Today `Session.Publish` and `Session.AnalyzeAsync` set `Output = null`, which this changes. Averaged shell results never overwrite raw results.

---

## 6. Domain model target

The full component lists in the owner's specification are the **target catalogue**. Only the items listed for a phase in section 8 are built in that phase. Do not create placeholder types for later items.

### 6.1 Identity and metadata

- `ObjectIdentity(ObjectId Id, string UniqueName, string Label, StoryId? Story)`. The existing typed `ObjectId` is the persistent identifier; do not add a second GUID.
- Metadata (groups, tags, source application and source ID, import provenance, notes, created and modified info) lives in a separate component.
- IDs stay stable across geometry edits, reassignment, remeshing, save and reopen, undo and redo. Labels and indices are never identifiers.

### 6.2 Point

Geometry (global XYZ in m, coordinate system, story), assignments (restraints per DOF with presets as helper functions, springs, local axes, mass, diaphragm, constraints). Connectivity is derived from topology, never stored twice (keep `PointConnectivity` derived). Active DOFs are decided by the compiler, not the point.

### 6.3 Line

Topology (I, J; straight two-point only for now), typed property reference, assignments (role, local axes, insertion point, end offsets, end releases and partial fixity, modifiers, mesh settings, output stations, design). Existing `FrameAssignments` (`EndReleases`, `EndFixity`, `EndLengthOffsets`, `OutputStations`, `FrameFactors`) are the starting point. Releases use condensation, never small stiffness values. Physical length stays unchanged when offsets are assigned. Output stations do not become mesh nodes unless the formulation needs them.

### 6.4 Area

Unified `AreaObject` replacing `FloorObject` and `WallObject`. Ordered boundary, role, typed section reference, local axes, independent modifiers (membrane f11, f22, f12; bending m11, m22, m12; shear v13, v23; mass; weight) replacing the two scales, diaphragm, pier and spandrel labels (labels, not subclasses), mesh settings, at most one uniform load set reference. Openings contribute no stiffness, mass or self-weight. Shell modelling type (membrane, thin, thick) and gravity load distribution (D4) come from the section; changing either on a shared section affects all its objects at the next compilation without touching their load values.

Diaphragms are shared definitions (rigid or semi-rigid) referenced from points and from areas. The compiler reconciles explicit point membership with shell-derived membership, reports conflicts, keeps separate instances per elevation (a shared name never ties two stories together), constrains only in-plane motion for rigid diaphragms and uses the real membrane stiffness for semi-rigid ones.

### 6.5 Definitions

Materials and sections are shared, referenced by typed IDs, never copied into objects. Renaming a definition never breaks its assignments; deleting a referenced definition requires the user to replace or remove every reference first, so no dangling IDs exist. Section-level modifiers and object-level modifiers are distinct and combine by a documented policy, applied once. Frame sections supply generalized properties (A, Asy, Asz, J, Iyy, Izz, and later Iyz, centroid, shear centre). Rectangle is one way to compute them. Changing section geometry invalidates derived properties. Keep design parameters separate from constitutive properties. Keep density in kg/m³ and weight in N/m³ distinct.

### 6.6 Loads

`LoadPattern`, `LoadAssignment`, `LoadCase` and `LoadCombination` are separate concepts. Load assignments live in one model-level repository as typed records per kind (point force, point displacement, frame point, frame distributed, shell uniform...), each with a stable assignment ID, target object ID, pattern ID, coordinate system, direction, magnitude and source metadata; no universal load class with nullable fields. Self-weight is generated once per physical object, not per analytical sub-element. `MassSource` is independent from gravity combinations and guards against double counting.

Assignment scope: Add, Replace and Delete act only on the selected objects, the selected pattern and the one load type of the command. Deleting distributed frame loads never deletes concentrated frame loads; deleting direct shell uniform loads never removes a uniform load set reference; deleting point forces never deletes prescribed displacements.

Uniform load sets are shared definitions of (load pattern, value) rows acting in the gravity direction, one row per pattern. An area holds at most one set reference. Set loads and direct shell uniform loads add together.

Compilation path for shell gravity loads: direct loads + set loads → section distribution policy (D4) → either consistent FE loads or loads on supporting members, never both for the same load. Total force, total moment, pattern identity and source object are preserved. Generated analytical loads are never written back as physical assignments. Lateral pressure and thermal loads are never routed through gravity distribution.

Lateral diaphragm loads (D8): per load pattern, a story diaphragm carries global Fx, Fy, Mz at a point of application (centre of mass, geometric centre or user X, Y). The compiler finds every analytical joint of that diaphragm instance (physical joints and virtual mesh joints), weights them by their lumped mass w_i (D9), and applies f_i = (w_i/Σw)·F + M·w_i·(−dy_i, dx_i)/Σ w_j·r_j², where (dx, dy) are measured from the weighted centroid and M = Mz + the moment of F about that centroid from the point of application. Total force and moment are preserved exactly; this is a gate test. Forces on joints restrained in the loaded direction are reported, not dropped silently. A diaphragm instance with no joints at that story is an error, and so is Σw = 0 (no mass at its joints), or Σ w_j·r_j² = 0 while M ≠ 0 (all mass at one point); no nodal load is produced then. Seismic coefficient: F_b = C × W with W from the mass source, story forces F_i = F_b·z_i·m_i/Σ z_j·m_j (EN 1998-1, 4.3.3.2.3), accidental eccentricity ±e = ratio × L as Mz. Notional: H_i = φ × story gravity of the chosen patterns, φ = φ0·αh·αm (EN 1993-1-1, 5.3.2; EN 1992-1-1, 5.2).

---

### 6.7 Meshing

`Meshing` becomes the analytical compiler: points, then edges, then regions, so every shared edge is meshed once and neighbours conform without edge constraints; mapped meshes for 4-sided regions and a quality-optimised all-quad mesher for the rest (P7, with the D10 element) that improves its own mesh until every element meets the quality targets; deterministic numbering. Full design and verification: `design/MESHING.md`.

## 7. Verification

Keep `tests/Verification` and `tests/Architecture` as the only test projects for now; use folders inside them.

| Level | Required checks |
|---|---|
| Element contract | Symmetry; correct number of rigid-body modes (K·r = 0); patch tests; invariance under rotation of axes; Kg against finite differences when added |
| Analytical benchmarks | Cantilever, simply supported, fixed-fixed, Timoshenko shear, torsion, releases, partial fixity, offsets, distributed loads, Euler buckling, plate and thick-plate benchmarks, mesh convergence, distorted meshes |
| Global | Force and moment equilibrium, base reaction consistency, mass and self-weight conservation, modal orthogonality and residuals, P-Delta equilibrium, RSA combination |
| ETABS comparison | Story shear, periods, mass participation, base reactions on synthetic or cleaned models only. ETABS agreement alone is not proof of correctness |
| Regression | Byte-for-byte JSON equality for existing outputs, as done in ADR-011 |
| Architecture | Extend `LayerRules`: Elements must not reference Cases; Cases must not reference concrete element types; no WPF outside Desktop and Viewport |

Each case returns `ResultDiagnostics` (equilibrium residual, modal error, smallest pivot) as data that UI and reports can show.

---

## 8. Phase plan

Easy to hard: first the objects the user models with, their files and the editing and modelling tools (P1–P6), then turning them into an analytical model and solving it (P7–P12). Each phase, and each sub-phase (P1a, P1b…), has a gate; do not start the next one until it passes. **Regression gate up to P8:** the outputs recorded in P0 stay byte-for-byte identical unless a phase explicitly changes numerical behaviour, which needs an ADR and new independent expectations. Solver details are in `design/solver/README.md`.

Design files written before this plan use the old phase names. They map as follows:

| Old name | New phase |
|---|---|
| Phase 0 | P0 |
| Phase 2 domain composition | P1, schema v3 in P2 |
| Import, Export to ETABS | P2, then every later phase adds its records |
| Phase 4 loads and cases, Phase 4b, Phase 5b | P5 (data), P8 (compiled loads and model check) |
| Presentation track | P6 |
| Phase 5, 5c compiler, mesher, quad element | P7 |
| Phase 1 solver split, Phase 3 element contract, Phase 6 PARDISO | P8 |
| Phase 7 geometric analysis | P10 |
| Phase 8 API facades and tables | P2 (model facades, MCP, pipe), P9 (result facades and tables) |
| Phase 9 design | P11 |
| Phase 10 nonlinear | P12 |

### P0: Baseline (no code changes)

- Build, run tests, record results.
- Record regression outputs: CLI on `benchmarks/Models/ThreeStory.e2k`, `Phase6.cases.json`, `Spectrum.json`, `Pyramid.mstruct`, plus the ADR-011 comparison files, under `benchmarks/ExpectedResults`.
- Audit as additions to existing documents: class mapping and divergences in `docs/Architecture/ADR-012-Composition.md`; status rows in `Coverage.md`; phases in `tasks.json` and `ROADMAP.md`; the U0 inventory of existing UI (`design/UI_FORMS_SPEC.md` §9).
- Gate: build and tests green; outputs stored.

### P0b: UI re-analysis (owner approval before P1)

- Read the current main window and the existing Define Load Patterns, Load Cases and Load Combinations forms in the repository; compare them with ETABS and with `design/UI_FORMS_SPEC.md` §5 and §7.5 (all load case options of `design/solver/LOAD_CASE_OPTIONS.md`).
- Output: a gap list (missing, different from ETABS, different from the spec) and mockups of the main window and the three forms, in `docs/UI` as additions to the U0 inventory, not a parallel spec. The icon set of `design/ICONS.md` is used in the mockups.
- Gate: the owner approves the gap list and mockups; `design/UI_FORMS_SPEC.md` is updated to match before P1 starts.

### P1: Model objects

Sub-phases, each with its gate: **P1a** points, grids and stories (similar-story flags); **P1b** frames, materials and frame sections; **P1c** shells (floor, wall, opening) and shell sections.

- In scope: `ObjectIdentity` and metadata components; sealed `PointObject`, `LineObject` (frame) and `AreaObject` (floor, wall, opening) without base classes; roles as assignments (beam, column, brace; floor, wall); point assignments (restraints, springs, joint mass, diaphragm); frame assignments (section, local axes, releases and partial fixity, end offsets, insertion point, modifiers); shell assignments (section, local axes, modifiers, diaphragm, pier and spandrel labels); materials, frame sections, shell sections, link properties, each with a Display Color; groups; grids; stories with similar-story flags.
- Out of scope: loads, analysis.
- Gate: objects and definitions create, read and validate through commands; existing analysis still runs through an adapter (regression byte-equal).

### P2: Files and I/O

Sub-phases: **P2a** native save and open (schema v3, migration from v2); **P2b** E2K import; **P2c** E2K export and the ETABS round trip; the API, MCP and pipe hosts land with P2a and grow with every later phase.

- In scope: schema v3 with migration from v2 (keep v1 digests per `AGENTS.md`); save and open; E2K import refactored (tokenizer → parser → source model → semantic mapping → physical model → validation → import report); E2K export (`design/E2K_EXPORT.md`) for every object and definition from P1; ETABS round trip.
- Also in scope: ETABS-style model facades (`PointObj`, `FrameObj`, `AreaObj`, `PropMaterial`, `PropFrame`, `PropArea`, `Diaphragm`, `GridSys`, `Story`) over the same commands as WPF; read-only `DatabaseTables` for definitions and assignments; the MCP host and the current-user named pipe for Grasshopper/MGT with `mStructural.Client` (new project with its ADR, `design/ARCHITECTURE.md` §5). Each later phase adds its facade methods with its commands.
- Gate: v2 files migrate and round-trip; ETABS opens the exported E2K and re-exports it with no loss for the P1 records; import report lists every unsupported record; the same edit through UI, API and MCP yields the same snapshot.

### P3: Geometry editing

Sub-phases: **P3a** points; **P3b** frames; **P3c** shells; **P3d** common (undo and redo, selection, connectivity and geometry checks). P3d's undo and selection infrastructure is built first inside P3a and completed in P3d.

- **Point:** add, move, merge within tolerance, align to a line or coordinate, edit coordinates.
- **Frame:** divide (by count, at intersections, at points), join collinear frames, extend and trim, change insertion point and end offsets, reverse local axes.
- **Shell:** add or remove vertices, split by a line, merge, chamfer corners, add an opening, divide into a mesh of objects.
- **Common:** select (window, crossing, by property, by group, by story), undo and redo for every command, connectivity and geometry checks (duplicates, zero length, degenerate areas).
- Gate: every command is undoable and round-trips through save and E2K; the same edit through UI and API gives the same model.

### P4: Modelling helpers (ETABS-style)

- **Quick draw:** beams, columns, braces, floors and walls by clicking a grid bay or grid line.
- **Draw:** by grid intersection, or with snaps to points, ends, middles, intersections, perpendicular and lines.
- **Replicate:** linear, radial, mirror, and to other stories, with or without assignments.
- **Similar stories:** one draw or edit applies to every story marked similar, as in ETABS.
- **Extrude:** points to frames, frames to shells.
- **Templates:** quick new model with grids, stories and a structural system, like the ETABS new-model templates.
- **Auto stack selection:** select an element and those directly below it.
- **Duplicate rule:** when replicate, paste or quick draw would place an object on an existing one of the same type at the same location, the existing object and its assignments are kept and the copy is dropped; the command reports how many were skipped.
- Gate: each helper gives the same model as ETABS for a scripted sequence on the same grid (compared through E2K).

### P5: Loads, cases and combinations (data only)

Sub-phases: **P5a** load patterns and load assignments (point, frame, area; uniform load sets; gravity distribution type D4); **P5b** mass source and manual lateral loads on diaphragms (D8); **P5c** load cases with all their options, the preset P-Delta options and combinations.

- In scope: load patterns; point, frame and area loads; shell gravity distribution and uniform load sets (D4); manual lateral loads on diaphragms (D8); mass source; load cases of every type with all their options (`design/solver/LOAD_CASE_OPTIONS.md`), including the P-Delta preset and nonlinear static parameters; combinations; all of it exported to and imported from E2K.
- Out of scope: running anything new; automatic wind and seismic generators.
- Gate: every field round-trips through save and E2K; ETABS opens the export with the same cases and options; Add, Replace and Delete act only on their own scope (§6.6).

### P6: UI and viewer (alongside P1–P5)

- Forms and dialogs per `design/UI_FORMS_SPEC.md`; each form lands with the command behind it, none ahead of its capability.
- 3D and plan viewer styling, colour-by options and user colours per `design/UI_FORMS_SPEC.md` §5.1; restraint symbols; thin lines while modelling.
- Gate: form acceptance criteria (`design/UI_FORMS_SPEC.md` §8).

### P7: Analytical compiler and meshing

Sub-phases: **P7a** frames (object-to-element mapping, subdivision, end offsets and rigid zones) and constraints (diaphragm, equal DOF); **P7b** edge graph and mapped meshing with cookie-cut and flat-slab partition lines; **P7c** the general all-quad mesher and the D10 element (MITC4 + QM6).

- In scope: object-to-element mapping, frame subdivision, end offsets and rigid zones, constraints (diaphragm, equal DOF), the bottom-up edge graph with mapped meshing, the D10 quad element (MITC4 + QM6) and the general all-quad mesher with its repair loop; membrane floors not meshed (`design/MESHING.md`).
- Gate: mesh-independent load transfer; MacNeal-Harder and Scordelis-Lo within their pass bands; conforming, deterministic meshes; mesh against gmsh on the same geometry.

### P8: Linear solver (S1–S3)

Sub-phases: **P8a** S1 DOFs and constraints, starting with the pure move below; **P8b** S2 element stiffness and assembly; **P8c** S3 solvers, linear static cases, ill-conditioning and the solver debug panel.

- Start with the pure move of `BuildingAnalysis.Solve` into `DofMap`, `SystemAssembler`, `LoadAssembler`, `StaticRunner`, `ModalRunner` and recovery (byte-equal).
- Then the element contract (`IElement`, `ElementCatalog`, D1 truss merge), S1 DOFs and constraints, S2 stiffness and assembly, S3 PARDISO and managed backends, linear static cases, compiled loads (gravity distribution D4 with load sets, diaphragm lateral loads D8 and D9, self-weight once per physical object), model check and ill-conditioning (`design/solver/S1_DOF.md`, `S2_STIFFNESS.md`, `S3_LINEAR_STATIC.md`, `ILL_CONDITIONING.md`). The ADR-003 amendment (§5.4) is recorded before pivot replacement is coded. `ReleasedJointDofPolicy` implements both sides of open decision O1 (`design/solver/S1_DOF.md` §3.1).
- Gate: backend parity; load conservation, with total force and moment of compiled gravity and diaphragm loads preserved to 1e-9 relative; closed-form frames; the diagnostic models of `design/solver/ILL_CONDITIONING.md` §7 flag the same joints and DOFs on both backends; 3-story frame against ETABS through E2K (reactions relative 1e-6).

### P9: Output extraction

- In scope: joint displacements and reactions, frame forces and moments along the member, shell forces and stresses, story forces and drifts, results aggregated back to physical objects; result tables (ETABS `DatabaseTables` style) and CSV export with formula-safe text cells; diagrams and contours in the viewer.
- Also in scope: the comparison harness: export to E2K, run in ETABS, read ETABS's result tables, compare and report each difference with its cause; expected differences (for example open decision O1) listed as such.
- Gate: every result table compared with the same table from ETABS on the verification models; differences explained in `docs/Verification`.

### P10: Modal, P-Delta, buckling, response spectrum (S4, S5, S8)

Sub-phases: **P10a** mass source and modal (S4); **P10b** P-Delta preset and geometric stiffness (S5) with the shared stiffness state (S6); **P10c** linear buckling (S8 §2); **P10d** response spectrum (S8 §3).

- Mass source and modal (eigen, Ritz, Sturm check); P-Delta preset and geometric stiffness, with today's story-mass P-Delta kept as the labelled non-iterative mass method; the preset P-Delta stiffness state shared by every case that uses it (`design/solver/S6_STIFFNESS_FROM.md`); linear buckling; response spectrum with EN 1998-1 spectra.
- Gate: closed-form and ETABS checks in each S file.

### P11: Eurocode design

- `IDesignCode` reading results through combinations; EN 1992-1-1 and EN 1993-1-1 with the National Annex as a parameter, Singapore first (D7); PMM logic from MBColumn; reports as JSON for MCalcCanvas.
- Gate: hand checks and MBColumn parity on column PMM.

### P12: Nonlinear static (S6, S7)

- **P12a** stiffness from the end of a nonlinear case for linear, modal, buckling and response-spectrum cases (S6), with dependency ordering and the superposition warning.
- **P12b** nonlinear static with Newton-Raphson (S7): geometric nonlinearity (P-Delta, then P-Delta plus large displacements), load and displacement control, continue from state, saved states.
- Later, after P12 and each only with a verified benchmark: material nonlinearity (hinges, tension- and compression-only members, nonlinear links, event-to-event stepping) and staged construction.
- Gate: benchmarks in `design/solver/S7_NONLINEAR_STATIC.md` and `S6_STIFFNESS_FROM.md`.

### Export to ETABS (every phase)

Each phase that adds a definition, assignment, load or case adds its E2K writer and round-trip test in the same phase (rule 3). Conventions and acceptance tests: `design/E2K_EXPORT.md`.

---

## 9. Rules

1. No big-bang rewrite. Small commits, each independently testable.
2. Preserve verified behaviour. A numerical change needs an ADR and new independent expectations.
3. Nothing enters the model that cannot be exported to E2K or listed in the export report with its mapping (D3).
4. No fake or placeholder implementations. Unsupported input gets an explicit diagnostic, never a silent linear fallback.
5. Do not create types for target-catalogue items before their phase.
6. No arbitrary stiffness to hide singularities.
7. No engineering logic in ViewModels, code-behind or rendering.
8. No duplicated material or section data in objects.
9. Physical objects and analytical elements have independent IDs.
10. Results are immutable after publication and never shown as current when stale.
11. Units, local axes and sign conventions follow `docs/Conventions`.
12. One status scale: the one in `Coverage.md` (Planned, Implemented, Integrated, Verified for the stated check), whose columns already separate domain, API, UI and persistence, and solver evidence. Add rows for forms there; do not introduce a second scale.
13. Update `Specification.md`, `INDEX.md`, `Coverage.md`, `tasks.json`, `ROADMAP.md` and the relevant ADR at the end of each phase. Do not create parallel master documents. Keep module `AGENTS.md` files short: responsibility, allowed dependencies, contracts, conventions, tests, limitations.
14. ADR-011 says to preserve existing public namespaces. Rename namespaces only if a new ADR supersedes that clause; then do it in one dedicated commit at the start of P8, after the solver split, with `LayerRules` updated in the same commit. Without that ADR, keep the namespaces and record the mismatch in `docs/Architecture/INDEX.md`.
15. Do not touch `archive/`, legacy or web distributions, or restricted samples. Never copy proprietary manuals or models. Use the public CSI documentation (ETABS help and the ETABS API reference) to understand controls, defaults and semantics, then describe them in your own words; document every intentional difference from ETABS.

---

## 10. Report expected at each phase boundary

- What changed, by project.
- Gate evidence: test counts, regression comparison result, tolerances used.
- New or updated ADR and documentation.
- Limitations and anything deferred.
- Any conflict found between this prompt and the repository's own documents.
