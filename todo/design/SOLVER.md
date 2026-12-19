# Solver: DOFs, assembly, linear solvers and eigen

Status: proposal, 19 Dec 2026, commit `e5033bb`. Decision D2: PARDISO (Intel oneMKL) for production, a managed LDLᵀ as reference. Interfaces: `MASTER_PROMPT.md` §5.2–5.4. Diagnostics of singular and ill-conditioned systems: [ILL_CONDITIONING.md](ILL_CONDITIONING.md).

## 1. Path of one analysis

```
AnalyticalModel ─► DofMap ─► SystemAssembler (K, M, f per pattern) ─► ILinearSolverFactory.Factor(K)
                                                                         │ FactorDiagnostics
                         case strategies ◄── Solve(F[n×p]) ◄─────────────┘
                              │ u, reactions, recovery
                              ▼
                          ResultSet (+ ResultDiagnostics)
```

## 2. DofMap

`DofMap` turns analytical node DOFs into equation numbers and holds every constraint. It is built once per compilation and is immutable.

### 2.1 Active DOFs

Each element kind declares which local DOFs carry stiffness: truss UX, UY, UZ; frame all six, less its end releases (a released end moment removes that rotation at that end; a released torsion or axial force removes it at both ends, because the member then carries none); membrane in-plane translations; plates and shells translations and bending rotations, with no drilling rotation (D10: MITC4 + QM6 has none). A global node DOF that **no attached element can stiffen by its declaration** (for example the drilling rotation of a node touched only by floor shells, or rotations of a truss-only node) is inactive and gets no equation. This is decided from element declarations, never from numerical values, so a real mechanism is never hidden. Inactive DOFs are dropped silently; only a load or a mass on an inactive DOF is reported, as an error for the case that applies it (`ILL_CONDITIONING.md` §2). Exceptions: a DOF that a constraint uses to drive active DOFs is kept as a generalized DOF even when no element stiffens it directly (a rigid diaphragm master's UX, UY and RZ are kept whenever a slave's UX or UY is active); and a shell node where a frame end connects keeps its drilling rotation active, because the frame declares all six DOFs, and `Quad4Shell` adds its drilling stiffness there (D10).

### 2.2 Constraints

All constraints are exact transformations `u_full = T·u_reduced`; there is no penalty stiffness (MASTER rule 6).

| Constraint | Transformation |
|---|---|
| Restraint | DOF removed; its reaction recovered from `K_full·u − f` |
| Rigid diaphragm (per story instance) | Master DOFs UX, UY, RZ at the instance's centre of mass; slave node: `ux = UX − RZ·(y − ym)`, `uy = UY + RZ·(x − xm)`; slave in-plane rotation tied to RZ only if the slave has that DOF active |
| Semi-rigid diaphragm | No constraint; membrane stiffness of the floor elements |
| Equal DOF | Listed DOFs of several nodes map to one equation |
| Rigid link / body | Slave six DOFs from master by the rigid-body transform `[I, −[r]×; 0, I]` |

`T` is never formed globally. Each element's matrix is transformed at scatter time: `k_e' = T_eᵀ·k_e·T_e`, where `T_e` is the small block for that element's nodes. Loads use `T_eᵀ·f_e` and results use `T·u`.

### 2.3 Equation map

`DofMap` keeps, for every equation, the list of `(NodeId, DOF, coefficient)` it stands for. Diagnostics use this to name joints ([ILL_CONDITIONING.md](ILL_CONDITIONING.md) §4). Equation numbers are natural (node order); fill-reducing permutation is the solver's business and never leaks out.

## 3. Assembly

- Elements write into thread-local triplet buffers `(row, col, value, elementId)`, upper triangle only.
- Merge: sort by `(row, col, elementId)` and sum in that order. Summing in a fixed order keeps the matrix bit-identical between runs and thread counts, which the regression gate needs.
- Storage: `SparseMatrix` is symmetric, upper triangle stored row-wise (CSR), zero-based, sorted columns. That is the layout PARDISO takes. Row i of the upper triangle holds K_ij for j ≥ i, which equals column i of the lower triangle by symmetry; the managed left-looking LDLᵀ reads it that way (today's `OrderedFactor` already takes upper rows and builds its lower lists from them), so neither backend converts. A test factors the same matrix through both and compares.
- Checks after assembly: no NaN or infinity, every stored diagonal entry finite, symmetry by construction.

## 4. Linear solver contract

```csharp
public interface ILinearSolverFactory
{
    string Name { get; }                                   // recorded in results
    ILinearFactor Factor(SparseMatrix k, FactorOptions o, CancellationToken t);
}

public interface ILinearFactor : IDisposable
{
    int Size { get; }
    void Solve(ReadOnlySpan<double> b, Span<double> x, int rhsCount);   // column-major n × rhsCount
    FactorDiagnostics Diagnostics { get; }                  // ILL_CONDITIONING.md §3
    (int Positive, int Negative, int Zero) Inertia { get; }
}
```

`FactorOptions`: purpose (`Static`, `ShiftedEigen`, `Diagnostics`), thread count, digits-lost threshold (default 10, `ILL_CONDITIONING.md` §3). A factor is reused for every load pattern and every case that shares the same stiffness.

## 5. PARDISO backend (`PardisoSolverFactory`)

- **Binding.** P/Invoke to the oneMKL single dynamic library from Intel's redistributable NuGet package for win-x64, LP64 interface (32-bit indices; enough below 2³¹ non-zeros, otherwise `pardiso_64`). Pin the oneMKL version in `Directory.Packages.props`; check its licence terms before the first release. Nothing outside `mStructural.Numerics` references MKL.
- **Matrix type.** `mtype = -2`, real symmetric indefinite, also for matrices expected to be positive definite. A positive-definite-only factorization stops at the first bad pivot; the indefinite one finishes and reports every bad pivot, which the diagnostics need.
- **Phases.** 11 analysis (ordering, symbolic), 22 numerical factorization, 33 solve (all right-hand sides in one call, `nrhs = p`), −1 release. Cancellation is checked between phases and between cases, because a phase cannot be interrupted.
- **Settings** (one-based numbering as in the oneMKL reference; the C# array index is one less):

| `iparm` | Value | Why |
|---|---|---|
| 1 | 1 | Use the values below, not defaults |
| 2 | 2 (or 3, parallel METIS) | Nested dissection ordering |
| 10 | 8 | Pivot perturbation 1e-8; any perturbation is reported as a mechanism, local or global (`ILL_CONDITIONING.md` §5), never accepted as a result |
| 11, 13 | 0, 0 | No scaling, no matching, so the factor diagonal relates to the unscaled K for digits lost |
| 21 | 0 for `Static` and `Diagnostics`; 1 for `ShiftedEigen` | 1×1 pivots give one pivot per equation for digits lost; Bunch–Kaufman (1×1 and 2×2) for the indefinite `K − σM` |
| 24 | 0 if the pinned version needs classic factorization for diagonal access | Test `GetDiagOrder` (below) decides |
| 27 | 1 in Debug builds | Matrix checker |
| 35 | 1 | Zero-based indices |
| 56 | 1 | Turns on diagonal and pivot access for `pardiso_getdiag` |

- **Outputs read after phase 22.** `iparm(14)` perturbed pivots, `iparm(18)` non-zeros in the factor, `iparm(15–17)` memory, `iparm(22)` and `iparm(23)` inertia (positive and negative pivots; available for `mtype = -2`), and `pardiso_getdiag` for the diagonal before and after factorization. `error` codes map to diagnostics (`-2` out of memory, `-3` ordering failure, others as solver errors with the code).
- **Facts to pin by test, not by memory:** whether `pardiso_getdiag` returns entries in original equation order (test `GetDiagOrder`: diagonal matrix with distinct values in a scrambled ordering), and whether perturbed pivots appear in the inertia counts (test `PerturbedInertia`: a known singular matrix).

## 6. Managed reference backend (`ManagedLdltSolverFactory`)

Evolves `OrderedFactor` (left-looking LDLᵀ in a supplied order):

- Ordering: AMD (approximate minimum degree), in place of natural or supplied order (Phase 6).
- No pivoting, because a correctly built K is symmetric positive definite after constraints.
- Today `OrderedFactor` throws on the first pivot ≤ 1e-12 of its original diagonal. The reference backend instead records every pivot with its original diagonal, replaces a zero, negative or tiny pivot by `1e-8·max(|K_ii|, d_max)`, where `d_max` is the largest diagonal entry of K (so a zero diagonal still gets a nonzero pivot), so the factorization can finish, and reports the equation. Results of a factor with any replaced pivot are not used. Because ADR-003 forbids automatic stabilization in its current wording, this needs the amendment named in `MASTER_PROMPT.md` §5.4 before it is coded.
- Single-threaded; it exists to be readable and to cross-check PARDISO, not to be fast.

## 7. Static cases

- All load patterns are solved in one multi-RHS call; a linear static case is a linear combination of pattern solutions, so no case refactors K.
- Checks per case: equilibrium `‖K·u − f‖ / ‖f‖` (warning above 1e-8), Σ reactions + Σ applied loads = 0 per direction, and the moment balance about the origin.

## 8. Eigen

- Problem `K·φ = λ·M·φ` with lumped M (consistent mass later). M may be singular (massless rotations); shift-invert handles that.
- Method: shift-invert subspace iteration or block Lanczos on `(K − σM)⁻¹M` with M-orthogonalization, `σ` slightly below zero for the first run. Number of modes no longer capped at 32.
- **Sturm check:** the negative pivots of `K − σ'M` (PARDISO inertia `iparm(23)`) count eigenvalues below `σ'`. With `σ'` just above the largest computed eigenvalue, the count must equal the number of modes found; otherwise a mode was missed and the solver iterates or reports.
- Per mode: residual `‖K·φ − λ·M·φ‖ / ‖K·φ‖`, M-orthonormality, participating mass ratios per direction, cumulative sum against the case target.
- Load-dependent Ritz vectors: optional later, behind the same `IEigenSolver`.

## 9. Export for outside verification

`mstructural dump-system <model> --case <name>` writes K, M and f in Matrix Market format plus `equations.csv` (equation → joint label, story, DOF; text cells starting with `=`, `+`, `-` or `@` are written as text so a spreadsheet does not evaluate them). Anyone can then solve the same system in SciPy, MATLAB or Octave and compare u, eigenvalues and condition estimates with mStructural without trusting its code.

## 10. Verification

| Check | Method | Pass |
|---|---|---|
| Backend parity | Every model in `benchmarks/Models` and the verification suite solved with both backends | Displacements relative 1e-9; same diagnostics |
| External algebra | `dump-system`, then SciPy `spsolve` and `eigsh` on the same matrices | u relative 1e-9; eigenvalues relative 1e-8 |
| Diaphragm transform | Rigid floor on 4 columns vs the same floor with a very stiff membrane, as a check only | Story displacements agree as membrane stiffness grows |
| Inactive DOFs | Floor-only nodes have no drilling equation; a mass placed on one is an error | As stated |
| Sturm | Model with 2 repeated frequencies and a requested count that splits them | Count check catches the missing mode |
| Determinism | Assemble with 1 and 8 threads | Bit-identical K |
| Frames vs references | Cantilever, fixed-fixed, portal, Timoshenko beam vs closed form; 3-story frame vs SAP2000 or ETABS (same E2K) | Closed form relative 1e-9; ETABS: base reactions relative 1e-6, first three periods within 1 %, story drifts within 1 %; differences explained |
| Pin-by-test facts | `GetDiagOrder`, `PerturbedInertia` (§5) | Behaviour recorded in the ADR |
