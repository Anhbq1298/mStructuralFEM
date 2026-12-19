# Class map

Status: proposal, 19 Dec 2026, commit `e5033bb`. Signatures of the core contracts are in `MASTER_PROMPT.md` §5; this file says **who owns each type, what kind of type it is, how it is identified and what it replaces**. Project and namespace rules are in [ARCHITECTURE.md](ARCHITECTURE.md).

## 1. Conventions for every type

| Topic | Rule |
|---|---|
| Kind | Data is `sealed record` (or `readonly record struct` for small values). Behaviour with state is `sealed class`. Contracts are `interface`. No abstract base classes in Domain or Analysis (MASTER §3.1). |
| Immutability | Domain and analytical snapshots use `ImmutableArray`/`ImmutableDictionary`; edits go through commands that return a new snapshot. Solver work arrays are private and never escape. |
| Identity | Typed IDs as `readonly record struct` wrapping an `int` or `Guid`, one per concept. Physical IDs (`ObjectId`) and analytical IDs (`NodeId`, `ElementId`) are different types and never interchange. Matrix equation numbers are plain `int` and live only inside `DofMap` and `Numerics`. |
| Labels | Labels and unique names are data, never identifiers (`docs/Conventions/Labels.md`). |
| Units | SI inside; conversion only at UI, import and export edges (ADR-002). |
| Errors | Expected engineering problems are `Diagnostic` records with a code from `docs/Conventions/ErrorCodes.md`, not exceptions. Exceptions are for bugs and I/O. |

## 2. Identity types

| Type | Owner project | Identifies | Stable across |
|---|---|---|---|
| `ObjectId` (exists) | Model | Physical point, line, area | Edit, remesh, save, undo |
| `MaterialId`, `FrameSectionId`, `ShellSectionId`, `LoadPatternId`, `StoryId` (exist) | Model | Shared definitions | Rename |
| `DiaphragmId`, `LoadSetId`, `LoadCaseId`, `ComboId`, `MassSourceId` | Model | New shared definitions | Rename |
| `LoadAssignmentId` | Model | One load assignment row | Edit |
| `NodeId`, `ElementId` | Model (`Domain/Analytical`) | Analytical node and element | One compilation only |
| `RunId` | Results | One analysis run | Never reused |
| `PhysicalOwner(ObjectId, ParametricPosition)` | Model | Back-reference from node or element to its physical object | One compilation |

## 3. Domain (`mStructural.Model`)

| Target type | Kind | Replaces or extends | Notes |
|---|---|---|---|
| `PhysicalModel` | record | exists | Root snapshot; holds objects, definitions, assignments, load repository, stories, grids |
| `PointObject`, `LineObject`, `AreaObject` | sealed record | `StructuralObject`, `LineObject`, `FrameObject`, `LinkObject`, `AreaObject`, `FloorObject`, `WallObject` | Composition: identity + geometry/topology + property ref + assignments + metadata (MASTER §3.1). P1 |
| `ObjectIdentity`, `ObjectMetadata` | record | fields spread over objects today | P1 |
| `PointAssignments` | record | exists (struct) | Restraints, springs, local axes, mass, diaphragm |
| `LineAssignments` | record | `FrameAssignments`, `EndReleases`, `EndFixity`, `EndLengthOffsets`, `OutputStations`, `FrameFactors` (exist) | Adds insertion point, frame auto mesh |
| `AreaAssignments` | record | exists (struct), `MembraneScale`, `BendingScale` | Nine independent modifiers, shell auto mesh, pier and spandrel labels, load set ref |
| `FrameSection` + `SectionProperties` | record | `RectangleSection`, `GeneralSection` | Generalized properties; rectangle computes them. P1 (definition), consumed by the solver in P8 |
| `ShellSection` | record | exists | Modelling type, gravity distribution (D4) |
| `Diaphragm` | record | `RigidDiaphragm` (analytical) | Shared definition, rigid or semi-rigid |
| `LoadRepository` | record | loads spread over objects; `Frame.FloorLoadNPerM` | Typed rows per kind (MASTER §6.6). P5 data, P8 cases |
| `UniformLoadSet` | record | new | P5 data, P8 compiled |
| `DiaphragmLateralLoad`, `SeismicCoefficientLoad`, `NotionalLoad` | record | new | D8. P5 data, P8 compiled |
| `FrameAutoMesh`, `ShellAutoMesh`, `MeshSettings` | record | imported only as `SourceFrame.AutoMesh`; the mesher ignores it | [MESHING.md](MESHING.md). P7 |
| `AnalyticalModel` | record | `Building` (`Nodes`, `Frames`, `Panels`, `Input`, `Members`, `Diaphragms`) | Nodes, element records, constraints, compiled loads, owner maps |
| `AnalyticalNode`, `AnalyticalElement`, `AnalyticalConstraint`, `ElementLoad` | record | `FloorNode`, `Frame`, `WallTriangle`, `JointLoad` | `ElementLoad` replaces `FloorLoadNPerM` |
| `Truss` types | removed | `Structure`, truss `Bar`/`Joint` | D1: truss is an element kind |

## 4. Meshing (`mStructural.Meshing`)

| Target type | Kind | Replaces | Notes |
|---|---|---|---|
| `AnalyticalCompiler` | sealed class | `Meshing.Build` | Physical model → `AnalyticalModel` + `CompileReport` |
| `PointCollector`, `EdgeGraph`, `EdgeDiscretizer`, `RegionBuilder` | sealed class | inside `Meshing.Build` | Bottom-up pipeline |
| `IRegionMesher` with `MappedMesher`, `GeneralQuadMesher`, `ScaffoldQuadMesher` (fallback), `TriangleMesher` | interface + sealed class | fan triangulation | Selected per region by the area's auto-mesh setting ([MESHING.md](MESHING.md) §3.6) |
| `FrontalDelaunay`, `PerfectMatching`, `QuadCleanup`, `MeshOptimizer`, `MeshRepairLoop` | sealed class | new | Steps of the general mesher; each unit-tested alone |
| `SizeField` | sealed class | new | Element size at a point |
| `MeshQuality` | record | new | Per-element metrics, histograms, share meeting targets |
| `LoadCompiler`, `DiaphragmLoadDistributor` | sealed class | `FloorRules`, story load code in `BuildingAnalysis` | D4, D8, D9 |

## 5. Analysis

| Target type | Kind | Owner | Replaces | Notes |
|---|---|---|---|---|
| `IElement`, `IGeometricElement`, `IElementFactory` | interface | Elements | `IElementFormulation<T>`, `ISurfaceFormulation` | MASTER §5.1 |
| `ElementCatalog` | sealed class | Elements | `ElementRegistry` (fixed slots) | `ElementKind → IElementFactory`, filled at composition root |
| `Frame3D`, `Truss2Node`, `T3Membrane`, `Dkt`, `Mitc3`, `Quad4Shell` | sealed class | Elements | `FrameFormulation`, `TriangleFormulation`, `ThinShell`, `Mitc3` | `Quad4Shell` = MITC4 + QM6 (D10), P7 |
| `DofMap` | sealed class | Solver (`Assembly/`) | DOF numbering in `BuildingAnalysis`, `DiaphragmMap` | `solver/S1_DOF.md` |
| `SystemAssembler`, `LoadAssembler` | sealed class | Solver | inside `BuildingAnalysis.Solve` | |
| `IAnalysisCase`, `IAnalysisContext` | interface | Cases | `IAnalysisCase.Execute`, `AnalysisRequest` | MASTER §5.3 |
| `LinearStaticCase`, `ModalCase`, `PDeltaCase`, `BucklingCase`, `ResponseSpectrumCase` | sealed record + strategy class | Cases + Solver | records exist; strategy code inside `BuildingAnalysis` | Data P5, run P8 to P12 |
| `LoadCaseDefinition`, one options record per case kind, `PDeltaOptions`, `CaseStiffness` | sealed record | Model | `AnalysisRequest` flags | [solver/LOAD_CASE_OPTIONS.md](solver/LOAD_CASE_OPTIONS.md). P5 |
| `ReleasedJointDofPolicy` | enum (analysis option) | Solver | new | Open decision O1, [solver/S1_DOF.md](solver/S1_DOF.md) §3.1. P8 |
| `AnalysisRunner` | sealed class | Solver | `BuildingAnalysis` as entry point | Orders by `DependsOn`, reuses factors |
| `ModelChecker` | sealed class | Solver | parts of `PhysicalValidation` | [ILL_CONDITIONING.md](solver/ILL_CONDITIONING.md) §2 |
| `SparseMatrix` | sealed class | Numerics | `Sparse` (dictionary per row) | Symmetric, upper triangle row-wise (CSR), `solver/S2_STIFFNESS.md` |
| `ILinearSolverFactory`, `ILinearFactor` | interface | Numerics | `ILinearFactor` (exists, `Solve` only) | Adds diagnostics and multi-RHS |
| `ManagedLdltSolverFactory` | sealed class | Numerics | `OrderedFactor` | Reference backend; stops throwing on small pivots, reports instead |
| `PardisoSolverFactory` | sealed class | Numerics | new | D2 |
| `IEigenSolver`, `SubspaceEigenSolver` / `LanczosEigenSolver` | interface + sealed class | Numerics | `Eigen` (≤ 32 modes) | Sturm check from inertia |
| `FactorDiagnostics`, `EquationDiagnostic` | record | Numerics | smallest-pivot exception text | |
| `ResultSet`, `ResultDiagnostics` | record | Results | `BuildingResult`, `ResultStore` | Bound to `RunId` and model revision |

## 6. Infrastructure (`mStructural.Persistence`)

| Target type | Kind | Replaces | Notes |
|---|---|---|---|
| `E2kSchema` | static class | keyword sets in `EtabsCatalog`, `Etabs22` | One keyword table shared by reader and writer |
| `E2kTokenizer`, `E2kParser` | sealed class | `BuildingText`, `NativeBuilding.ReadSourceRecords` | Import side |
| `SourceCatalog`, `SourceRecord` (exist, in Model) | record | | Shared by import and export |
| `SourceToPhysical`, `PhysicalToSource` | sealed class | inside `BuildingText`, `EtabsCatalog` | Semantic mapping, both directions |
| `E2kWriter` | sealed class | new | [E2K_EXPORT.md](E2K_EXPORT.md) |
| `ImportReport`, `ExportReport` | record | `CatalogReport` | |

## 7. Divergences in the current code this map fixes

| Problem today | Where | Fixed by |
|---|---|---|
| `BuildingAnalysis.Solve` (~300 lines) does DOF numbering, assembly, self-weight, floor-load fixed-end moments, story P-Delta, stability, equilibrium, modal and frame recovery | `Analysis/AnalysisCases/BuildingAnalysis.cs` | `DofMap`, assemblers, case strategies, `AnalysisRunner` (P8) |
| Element contract returns stiffness only | `IElementFormulation.cs` | `IElement` (P8) |
| `ElementRegistry` fixed slots; DOF width hard-coded to 3 or 6 | `ElementRegistry.cs`, `BuildingAnalysis.Add` | `ElementCatalog`, `NodeDof` |
| Analytical frame is `Width × Depth` plus `UsesGeneralSection` | `Domain/Analytical/Frame.cs` | `SectionProperties` |
| `AnalysisRequest` is a bag of flags; floor load hidden in `Frame.FloorLoadNPerM`; `LoadPattern` never reaches the solver | `Analysis/Cases`, `Domain/Loads` | `LoadRepository`, `ElementLoad`, case strategies (P5 data, P8 cases) |
| Two solver paths, truss and building | `ISolver`/`Structure`, `IBuildingSolver` | D1 merge (P8) |
| P-Delta is a story-mass approximation | `BuildingAnalysis`, `DriftFactor` | `IGeometricElement` (P10) |
| Area modifiers are two scales | `AreaObject.MembraneScale`, `BendingScale` | Nine modifiers |
| Dictionary-per-row sparse; natural or supplied ordering; eigen ≤ 32 modes | `Sparse.cs`, `Eigen.cs` | CSR upper triangle, AMD/METIS, PARDISO, Lanczos (P8) |
| `OrderedFactor` throws on the first pivot below 1e-12 of its original diagonal | `OrderedFactor.cs` | Report every flagged equation ([ILL_CONDITIONING.md](solver/ILL_CONDITIONING.md)) |
| Fan triangulation from the first corner, no subdivision | `Meshing.Build` | [MESHING.md](MESHING.md) (P7) |

## 8. Verification of this document

- Each row with "Replaces" names a type that exists at `e5033bb`; a test in `tests/Architecture` lists the removed types and fails if any is still present after its phase.
- `Coverage.md` gets one row per target type with its status (MASTER rule 13).
