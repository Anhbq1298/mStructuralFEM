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
| Phase 0 baseline: build, test, record regression outputs | Claude, small/fast | Mechanical | §8 Phase 0 |
| Phase 1 split `BuildingAnalysis` (pure move, byte-equal) | Plan and first extraction: Claude, most capable. Remaining moves: Claude, mid | The first cut sets the seams; the rest repeats it | §8 Phase 1, `design/CLASS_MAP.md` §5 and §7, `design/SOLVER.md` §2–3 |
| Phase 2 domain composition, schema v3 migration | Claude, most capable | Cross-cutting refactor through commands, API, persistence | §3, §6.1–6.5, `design/ARCHITECTURE.md`, `design/CLASS_MAP.md` §1–3 |
| Phase 3 element contract and truss merge (D1) | Contract and merge: Claude, most capable. Wrapping existing elements: Claude, mid. Element contract tests: Codex | Contract is load-bearing; tests are well specified | §5.1, `design/CLASS_MAP.md` §5 |
| Phase 4 loads, cases, model check | Claude, mid | Specified in detail | §5.3, §6.6, `design/ILL_CONDITIONING.md` §2 |
| Phase 4b gravity distribution and load sets | Claude, mid | | §6.6, D4 |
| Phase 5 compiler: edge graph, robust predicates | Claude, most capable | Geometry robustness is easy to get subtly wrong | `design/MESHING.md` §2–3.5, §3.9 |
| Phase 5 mapped mesher, frame subdivision, quality metrics | Claude, mid. Property tests: Codex | Well defined once the edge graph exists | `design/MESHING.md` §3.6–3.7, §5, §7 |
| Phase 5b lateral diaphragm loads (D8, D9) | Claude, mid | Formulas given | §6.6, `design/MESHING.md` §3.8 |
| Phase 5c MITC4 + QM6 element (D10) | Claude, most capable | Numerical formulation, locking behaviour | §2 D10, §5.1, `design/MESHING.md` §7 |
| Phase 5c general mesher (frontal-Delaunay, Blossom-Quad matching, cleanup, optimisation, repair loop) | Claude, most capable. Benchmark runs: Codex | Algorithmic | `design/MESHING.md` §3.6 |
| Phase 6 PARDISO binding, diagnostics, eigen with Sturm check | Claude, most capable | Native interop and numerical diagnostics | `design/SOLVER.md`, `design/ILL_CONDITIONING.md` |
| Phase 6 sparse storage, AMD, parity and `dump-system` tests | Claude, mid. Parity and SciPy tests: Codex | Specified | `design/SOLVER.md` §3, §6, §9–10 |
| Phase 7 geometric stiffness, buckling, RSA | Claude, most capable | Numerical formulation | §8 Phase 7, `design/SOLVER.md` §8 |
| Phase 8 API facades, tables, MCP and pipe hosts | Claude, mid. Client DTOs: Codex | Repetitive, specified | §8 Phase 8, `design/ARCHITECTURE.md` §5 |
| Phase 9 Eurocode design plug-ins | Clause interpretation and review: Claude, most capable. Implementation: Claude, mid | Code clauses need care; code is routine | §8 Phase 9 |
| Phase 10 nonlinear | Claude, most capable | Hardest numerics | §8 Phase 10 |
| E2K importer refactor, exporter core, round-trip harness | Claude, mid | Specified | `design/E2K_EXPORT.md` |
| E2K writers per record family | Codex, in parallel | Isolated, each with a round-trip test | `design/E2K_EXPORT.md` §2–3 and the one family |
| UI shared bases and the first form of each family | Claude, mid, reviewed by Claude, most capable | Sets the pattern | `design/UI_FORMS_SPEC.md` §2–4 |
| Further forms in a family | Claude, small/fast or Codex, copying the first form | Template work | `design/UI_FORMS_SPEC.md` §3 and that form's §7 entry only |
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
| D10 | Quad shell element for the general mesher: **MITC4** for bending and transverse shear (thin and thick, no shear locking) with a bilinear membrane enhanced by **incompatible modes (QM6-type)** so walls do not lock in in-plane bending; drilling stiffness only at nodes where a frame end connects (the frame makes that rotation an active DOF, `design/SOLVER.md` §2.1). T3/DKT/MITC3 stay as the triangle fallback. | **Decided** (owner, 19 Dec 2026) |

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

Keep the current 17 projects, solution folders and `LayerRules`. Do not add projects, move projects or split the test projects for appearance; add folders inside existing projects. A new project is allowed only where `LayerRules` cannot otherwise express a required boundary, and it needs an ADR; the one planned is the out-of-process client `mStructural.Client` (Phase 8). The project map, namespaces, dependency rules, process boundary and threading are in `design/ARCHITECTURE.md`. Every key type, its owner project, its identity and what it replaces (including the current divergences, such as the 300-line `BuildingAnalysis.Solve`) are in `design/CLASS_MAP.md`.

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

public interface IGeometricElement : IElement   // Phase 7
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

PARDISO (oneMKL) is the production backend and a managed LDLᵀ the reference (D2); both report the same diagnostics. ADR-003 (no automatic stabilization) stays in force for results: a factor with any perturbed or replaced pivot never produces results. Using pivot perturbation only to finish a factorization for diagnostics is a change to ADR-003's wording, recorded as an amendment to that ADR in Phase 4 before the code lands. Details: `design/SOLVER.md` (DofMap, constraints, assembly, PARDISO settings, eigen and Sturm check) and `design/ILL_CONDITIONING.md` (model check, digits lost, mapping to joints, mechanism shape, analysis log).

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

`Meshing` becomes the analytical compiler: points, then edges, then regions, so every shared edge is meshed once and neighbours conform without edge constraints; mapped meshes for 4-sided regions and a quality-optimised all-quad mesher for the rest (Phase 5c, with the D10 element) that improves its own mesh until every element meets the quality targets; deterministic numbering. Full design and verification: `design/MESHING.md`.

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

Each domain phase is paired with the solver step that lets its new data reach the solver. **Regression gate for Phases 1 to 5:** the outputs listed in 8.0 must stay byte-for-byte identical unless the phase explicitly changes numerical behaviour, in which case the change needs an ADR and new independent expectations.

### Phase 0: Baseline (no code changes)

- Run build and tests and record results.
- Record regression outputs: CLI on `benchmarks/Models/ThreeStory.e2k`, `Phase6.cases.json`, `Spectrum.json`, `Pyramid.mstruct`, plus the existing ADR-011 comparison files. Store them under `benchmarks/ExpectedResults`.
- Produce the audit as **additions to existing documents**, not new parallel ones: existing-to-target class mapping and divergences in a new `docs/Architecture/ADR-012-Composition.md`; status rows in `Coverage.md`; phases in `tasks.json` and `ROADMAP.md`.

### Phase 1: Split the solver monolith (pure move)

- In scope: extract `DofMap` (absorbing `DiaphragmMap`), `SystemAssembler`, `LoadAssembler`, `StaticRunner`, `ModalRunner`, `StoryPDeltaRunner`, `StabilityRunner` and recovery from `BuildingAnalysis.Solve`. Behaviour unchanged.
- Out of scope: new elements, new loads, numerics changes.
- Gate: regression byte-equal; `BuildingAnalysis` is a thin adapter.

### Phase 2: Domain composition

- In scope: `ObjectIdentity` and metadata components; sealed `PointObject`, `LineObject`, `AreaObject` without `StructuralObject`, `LineObject` or `AreaObject` base classes; unified `AreaObject` replacing `FloorObject`/`WallObject`; roles as assignments; schema v3 with an explicit migration from v2 (keep v1 digests per `AGENTS.md`); update commands, API, ViewModels and the source inspector to the new shapes.
- Out of scope: new assignment kinds (springs, mass, constraints beyond what exists).
- Gate: v2 files migrate and round-trip; Meshing still emits the same analytical snapshot; regression byte-equal.

### Phase 3: Shared definitions and the new element contract

- In scope: generalized frame section properties consumed by the solver; `IElement`, `IElementFactory`, `ElementCatalog`; wrap Frame3D, T3, DKT, MITC3; add lumped `Mass` with identical results; **D1 truss merge** (truss element kind, `.mstruct` adapter, remove `ISolver`/`Structure` after the gate).
- Out of scope: Kg, consistent mass, new section shapes beyond rectangle and the existing general section.
- Gate: element contract tests for all kinds; regression byte-equal; truss benchmark results unchanged.

### Phase 4: Load architecture and case strategies

- In scope: the ADR-003 amendment (§5.4); the model check, `FactorDiagnostics` and mapping back to joints (§5.4) on the managed backend; load assignment repository; point loads, frame uniform and point loads, area uniform loads; `FloorLoadNPerM` replaced by compiled `ElementLoad`; self-weight once per physical object; `MassSource` used by modal; `IAnalysisCase` strategies and `AnalysisRunner` replacing `AnalysisRequest`; combinations over `ResultSet`.
- Out of scope: trapezoidal and partial loads, temperature, pressure, prescribed displacements, lateral diaphragm loads (Phase 5b), automatic wind and seismic generators.
- Gate: load conservation (sum of reactions equals sum of loads); existing cases reproduce the baseline.

### Phase 4b: Shell gravity distribution and uniform load sets

- In scope: gravity distribution type on shell sections (D4) with direct FE loading and the existing ADR-008 rectangular transfer as one-way/two-way; uniform load set definitions and references; the compilation path in §6.6; double-application checks.
- Out of scope: tributary algorithms for general polygons until a verified algorithm exists.
- Gate: total force and moment preserved per pattern for direct, one-way and two-way; changing a shared section changes analytical loads without changing assigned values; set loads and direct loads add.

### Phase 5: Analytical compiler

- In scope: object-to-element mapping with parametric positions; frame subdivision (intermediate joints, intersections, segments, maximum length); end offsets and rigid zones; constraint compiler for diaphragm and equal DOF; validation of analytical connectivity; the bottom-up edge graph (`design/MESHING.md` §3) with structured (mapped) meshing of 4-sided regions and cookie-cut at beams, walls and points. Until the D10 quad element exists (Phase 5c), each mapped quad is split along its shorter diagonal into two triangles for the existing T3, DKT and MITC3 elements, and regions that do not qualify for a mapped mesh get a constrained Delaunay triangle mesh from the size field (`design/MESHING.md` §3.6, steps 2.1–2.2).
- Out of scope: auto edge constraints (conforming edges make them unnecessary for native meshes); quad elements and the general all-quad mesher (Phase 5c).
- Gate: mesh-independent load transfer; split-member results aggregate back to the physical object.

### Phase 5b: Manual lateral loads on diaphragms (D8)

- In scope: wind diaphragm forces, seismic coefficient (EN 1998-1 linear distribution), notional equivalent horizontal forces; compilation to physical and virtual diaphragm joints with the rule in §6.6; story weights and gravity from the mass source and patterns.
- Out of scope: automatic EN 1991-1-4 and EN 1998-1 generators; modal-shape distribution until modal results feed it.
- Gate: per story and pattern, Σf_i equals the assigned Fx, Fy and the moment about any point equals the assigned Mz plus F × arm, to 1e-9 relative; rigid-diaphragm response equal to applying the resultant at the point of application.

### Phase 5c: Quad shell element and general mesher

- In scope: the D10 quad element (MITC4 bending and shear, QM6-type membrane) as `ElementKind` Quad4Shell, with element contract tests (patch tests, rigid-body modes, locking checks for thin plates and in-plane wall bending); the general quality-optimised all-quad mesher for any region including openings (`design/MESHING.md` §3.6 item 2: frontal-Delaunay, Blossom-Quad matching, topological cleanup, optimisation, automatic repair loop); quality summary.
- Gate: MacNeal-Harder and Scordelis-Lo benchmarks within pass bands written into `docs/Verification` before the phase starts, each from a cited independent reference (Scordelis-Lo: 0.3024 at the midside of the free edge, within 2 % on a 16 × 16 mesh); a cantilever wall in in-plane bending converges without locking; mesh refinement converges monotonically on the plate benchmarks; meshes are conforming and deterministic.

### Phase 6: Numerics scale and PARDISO backend (D2)

- In scope: compressed sparse storage from triplets (upper triangle, row-wise, `design/SOLVER.md` §3), AMD ordering for the managed backend, shift-invert Lanczos or subspace iteration with Sturm check (the inertia from PARDISO gives the Sturm count), optional load-dependent Ritz vectors, profiling; `PardisoSolverFactory` (§5.4) with backend parity tests.
- Gate: agreed DOF count and run time (owner to set); results match Phase 5 within stated tolerances; on the diagnostic models below both backends flag the same joints and DOFs with the same status.

### Phase 7: Geometric analysis

- In scope: `IGeometricElement` for frames; element-level P-Delta from a preload case, keeping the story-mass method as a labelled approximation; linear buckling; RSA with CQC/SRSS and 100/30 directional combination.
- Gate: Euler and portal sway against closed-form; P-Delta equilibrium.

### Phase 8: API facades and database tables

- In scope: ETABS-style facades (`PointObj`, `FrameObj`, `AreaObj`, `PropMaterial`, `PropFrame`, `PropArea`, `Diaphragm`, `LoadPatterns`, `LoadCases`, `RespCombo`, `DatabaseTables`, `Analyze`, `Results`) over the same commands as WPF; read-only `DatabaseTables` projections first (definitions, assignments, loads, results, each limited to capabilities that exist), editable tables through validated commands next; CSV export (text cells that start with `=`, `+`, `-` or `@` are written as text so spreadsheets do not evaluate them; numbers stay numbers); MCP host over the command and query registries; an out-of-process JSON channel (named pipe) for Grasshopper/MGT over the same registries (D3), with a small client library (`mStructural.Client`, new project with its ADR) that has no reference to core assemblies; the pipe is restricted to the current user (`design/ARCHITECTURE.md` §5).
- Gate: the same edit through UI, API and MCP yields the same snapshot and results.

### Presentation track (runs alongside, see `design/UI_FORMS_SPEC.md` §6)

Forms are not a late phase. Shared dialog infrastructure starts after Phase 2; each form lands in the same phase as the command and solver capability behind it. No form is built for a capability that does not exist yet.

### Phase 9: Design plug-ins

- `IDesignCode` reading `ResultSet` through combinations. Eurocode only (D7): EN 1992-1-1 and EN 1993-1-1 with the National Annex as a parameter, Singapore first. Other codes are a later extension behind `IDesignCode`. Reuse the PMM logic proven in MBColumn. Reports export JSON for MCalcCanvas.

### Phase 10: Nonlinear

- Newton-Raphson and arc-length, tension/compression-only members and springs, frame hinges, staged construction. Each only with a verified benchmark.

### Import (alongside Phases 2 to 5)

Refactor the E2K importer into tokenizer → parser → source model → semantic mapping → physical model → validation → import report. Preserve and report every unsupported record by engineering significance. Never claim ETABS equivalence from matching geometry.

### Export to ETABS (D3, alongside Phases 2 to 9)

Physical model → semantic mapping → E2K writer → export report, sharing one schema with the importer, reading the physical model only. Each phase that adds a definition, assignment, load or case adds its writer and round-trip test in the same phase (rule 3). Conventions, the mapping of items with no exact ETABS equivalent, and the round-trip and ETABS acceptance tests: `design/E2K_EXPORT.md`.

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
14. ADR-011 says to preserve existing public namespaces. Rename namespaces only if a new ADR supersedes that clause; then do it in one dedicated commit after Phase 3, with `LayerRules` updated in the same commit. Without that ADR, keep the namespaces and record the mismatch in `docs/Architecture/INDEX.md`.
15. Do not touch `archive/`, legacy or web distributions, or restricted samples. Never copy proprietary manuals or models. Use the public CSI documentation (ETABS help and the ETABS API reference) to understand controls, defaults and semantics, then describe them in your own words; document every intentional difference from ETABS.

---

## 10. Report expected at each phase boundary

- What changed, by project.
- Gate evidence: test counts, regression comparison result, tolerances used.
- New or updated ADR and documentation.
- Limitations and anything deferred.
- Any conflict found between this prompt and the repository's own documents.
