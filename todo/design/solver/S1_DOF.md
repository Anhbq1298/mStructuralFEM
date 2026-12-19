# S1. Degrees of freedom, restraints and constraints

Status: proposal, 19 Dec 2026. Part of the solver folder ([README.md](README.md)). Phase P8 (`../../MASTER_PROMPT.md` §8). Builds `DofMap`; every later S document uses it.

## 1. Reference

- CSI Analysis Reference Manual (CSI ARM), chapter *Joints and Degrees of Freedom*: the six DOFs per joint and the DOF classes (restrained, constrained, active, null, unavailable); the model-wide available DOFs.
- CSI ARM, chapter *Constraints and Welds*: Body, Diaphragm, Plate, Rod, Beam, Equal and Local constraints; the rigid-diaphragm master at the centre of mass.
- ETABS help, *Analysis Options* (active degrees of freedom); E2K keyword `ACTIVEDOF` under `$ ANALYSIS OPTIONS`.

Chapters are cited by title. Before quoting a section number in code or tests, the agent checks it in the CSI ARM shipped with the ETABS version the importer reads (ETABS 22 today). Rule 15 of the master prompt applies: describe the method in our own words, never copy the manual.

## 2. Path of one analysis

```
AnalyticalModel ─► DofMap ─► SystemAssembler (K, M, f per pattern) ─► ILinearSolverFactory.Factor(K)
                                                                         │ FactorDiagnostics
                         case strategies ◄── Solve(F[n×p]) ◄─────────────┘
                              │ u, reactions, recovery
                              ▼
                          ResultSet (+ ResultDiagnostics)
```

## 3. DofMap

`DofMap` turns analytical node DOFs into equation numbers and holds every constraint. It is built once per compilation and is immutable.

### 3.1 DOF classes

| Class (CSI ARM) | Here | Equation |
|---|---|---|
| Unavailable | Excluded by the model's available DOFs (`ACTIVEDOF`, for example a plane frame) | None |
| Restrained | Restraint assigned | None; reaction recovered |
| Constrained | Slave of a constraint | None; recovered from the master |
| Active | Stiffened by at least one attached element (rule below) | One |
| Null | No attached element declares stiffness for it (called inactive elsewhere in this spec) | None (open decision O1) |

Each element kind declares which local DOFs carry stiffness: truss UX, UY, UZ; frame all six, less its end releases (a released end moment removes that rotation at that end; a released torsion or axial force removes it at both ends, because the member then carries none); membrane in-plane translations; plates and shells translations and bending rotations, with no drilling rotation (D10: MITC4 + QM6 has none). A global node DOF that **no attached element can stiffen by its declaration** (for example the drilling rotation of a node touched only by floor shells, or rotations of a truss-only node) is null and gets no equation. This is decided from element declarations, never from numerical values, so a real mechanism is never hidden.

Null DOFs are dropped silently; only a load or a mass on a null DOF is reported, as an error for the case that applies it ([ILL_CONDITIONING.md](ILL_CONDITIONING.md) §2).

Exceptions: a DOF that a constraint uses to drive active DOFs is kept as a generalized DOF even when no element stiffens it directly (a rigid diaphragm master's UX, UY and RZ are kept whenever a slave's UX or UY is active); and a shell node where a frame end connects keeps its drilling rotation active, because the frame declares all six DOFs, and `Quad4Shell` adds its drilling stiffness there (D10).

**Open decision O1 (owner).** CSI ARM calls a DOF null when it has no stiffness and no load, and excludes it; but in CSI's rule a joint's rotational DOFs become active as soon as any element with rotational stiffness connects to it, even when every end is released. So ETABS treats a joint where every attached frame end releases the same rotation (J6 RY in the ill-conditioning demo) as active and flags it as unstable even with no load (CSI Knowledge Base, *Lost digit of accuracy and ill-conditions*: releases can leave a joint DOF orphaned). This spec instead counts releases and drops the DOF silently unless a load or mass reaches it. Until the owner decides, implement both behind one switch, `ReleasedJointDofPolicy` (`DropUnlessLoaded`, the default; `EtabsActive`), test both, and list each such joint in the ETABS comparison report (P9) as an expected difference when the default is used.

### 3.2 Constraints

All constraints are exact transformations `u_full = T·u_reduced`; there is no penalty stiffness (MASTER rule 6).

| Constraint | Transformation |
|---|---|
| Restraint | DOF removed; its reaction recovered from `K_full·u − f` |
| Rigid diaphragm (per story instance) | Master DOFs UX, UY, RZ at the instance's centre of mass; slave node: `ux = UX − RZ·(y − ym)`, `uy = UY + RZ·(x − xm)`; slave in-plane rotation tied to RZ only if the slave has that DOF active |
| Semi-rigid diaphragm | No constraint; membrane stiffness of the floor elements |
| Equal DOF | Listed DOFs of several nodes map to one equation |
| Rigid link / body | Slave six DOFs from master by the rigid-body transform `[I, −[r]×; 0, I]` |

`T` is never formed globally. Each element's matrix is transformed at scatter time: `k_e' = T_eᵀ·k_e·T_e`, where `T_e` is the small block for that element's nodes. Loads use `T_eᵀ·f_e` and results use `T·u`.

### 3.3 Equation map

`DofMap` keeps, for every equation, the list of `(NodeId, DOF, coefficient)` it stands for. Diagnostics use this to name joints ([ILL_CONDITIONING.md](ILL_CONDITIONING.md) §4). Equation numbers are natural (node order); fill-reducing permutation is the solver's business and never leaks out.

## 4. Inputs and outputs

- In: `AnalyticalModel` (nodes, elements with their DOF declarations, restraints, constraints, diaphragm instances), available DOFs.
- Out: `DofMap` (free count, scatter, `Project`, `Expand`, equation map), the null-DOF list for the load and mass check.

## 5. Verification

| Check | Pass |
|---|---|
| Null DOFs | Floor-only nodes get no drilling equation; a mass placed on one is an error for that case |
| `ReleasedJointDofPolicy` | J6 demo: `DropUnlessLoaded` gives no message without load and an error with a moment at J6; `EtabsActive` gives an instability at J6 RY, as ETABS does |
| Diaphragm transform | Rigid floor on 4 columns against the same floor with a very stiff membrane, as a check only: story displacements agree as membrane stiffness grows |
| Constraint exactness | Rigid body and equal DOF models: slave displacements equal `T·u` to 1e-12 relative |
| ETABS | Same E2K in ETABS: number of equations reported by ETABS minus the O1 joints equals ours |
