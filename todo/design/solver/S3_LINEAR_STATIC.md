# S3. Linear static analysis and the linear solvers

Status: proposal, 19 Dec 2026. Phase P8. Decision D2: PARDISO (Intel oneMKL) for production, a managed LDLᵀ as reference. Part of the solver folder ([README.md](README.md)). Interfaces: `../../MASTER_PROMPT.md` §5.3–5.4. Stiffness state: [S6_STIFFNESS_FROM.md](S6_STIFFNESS_FROM.md). Diagnostics: [ILL_CONDITIONING.md](ILL_CONDITIONING.md).

## 1. Reference

- CSI ARM, chapter *Load Cases*: linear static cases as a scaled sum of load patterns; superposition; the stiffness used by linear cases.
- CSI ARM, chapter *Linear Static Analysis*: equilibrium `K·u = r`, solution per load pattern, reactions.
- ETABS help, *Load Case Data – Linear Static*: fields in [LOAD_CASE_OPTIONS.md](LOAD_CASE_OPTIONS.md) §3.1.
- Intel oneMKL Developer Reference, *PARDISO* and `pardiso_getdiag`.

## 2. Static cases

- All load patterns are solved in one multi-RHS call; a linear static case is a linear combination of pattern solutions, so no case refactors K. One factor serves every case that uses the same stiffness state (S6).
- Checks per case: equilibrium `‖K·u − f‖ / ‖f‖` (warning above 1e-8), Σ reactions + Σ applied loads = 0 per direction, and the moment balance about the origin.

## 3. Linear solver contract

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

`FactorOptions`: purpose (`Static`, `ShiftedEigen`, `Diagnostics`), thread count, digits-lost bands (defaults 6 and 11 as in CSI's standard solver, [ILL_CONDITIONING.md](ILL_CONDITIONING.md) §3). A factor is reused for every load pattern and every case that shares the same stiffness.

## 4. PARDISO backend (`PardisoSolverFactory`)

- **Binding.** P/Invoke to the oneMKL single dynamic library from Intel's redistributable NuGet package for win-x64, LP64 interface (32-bit indices; enough below 2³¹ non-zeros, otherwise `pardiso_64`). Pin the oneMKL version in `Directory.Packages.props`; check its licence terms before the first release. Nothing outside `mStructural.Numerics` references MKL.
- **Matrix type.** `mtype = -2`, real symmetric indefinite, also for matrices expected to be positive definite. A positive-definite-only factorization stops at the first bad pivot; the indefinite one finishes and reports every bad pivot, which the diagnostics need.
- **Phases.** 11 analysis (ordering, symbolic), 22 numerical factorization, 33 solve (all right-hand sides in one call, `nrhs = p`), −1 release. Cancellation is checked between phases and between cases, because a phase cannot be interrupted.
- **Settings** (one-based numbering as in the oneMKL reference; the C# array index is one less):

| `iparm` | Value | Why |
|---|---|---|
| 1 | 1 | Use the values below, not defaults |
| 2 | 2 (or 3, parallel METIS) | Nested dissection ordering |
| 10 | 8 | Pivot perturbation 1e-8; perturbed pivots are counted in the log and classified local or global ([ILL_CONDITIONING.md](ILL_CONDITIONING.md) §3, §5), never accepted as a result |
| 11, 13 | 0, 0 | No scaling, no matching, so the factor diagonal relates to the unscaled K for digits lost |
| 21 | 0 for `Static` and `Diagnostics`; 1 for `ShiftedEigen` | 1×1 pivots give one pivot per equation for digits lost; Bunch–Kaufman (1×1 and 2×2) for the indefinite `K − σM` |
| 24 | 0 if the pinned version needs classic factorization for diagonal access | Test `GetDiagOrder` (below) decides |
| 27 | 1 in Debug builds | Matrix checker |
| 35 | 1 | Zero-based indices |
| 56 | 1 | Turns on diagonal and pivot access for `pardiso_getdiag` |

- **Outputs read after phase 22.** `iparm(14)` perturbed pivots (the log's zero or perturbed pivot count), `iparm(18)` non-zeros in the factor, `iparm(15–17)` memory, `iparm(22)` and `iparm(23)` inertia (positive and negative pivots; available for `mtype = -2`; the negative count is the log's "number of eigenvalues below shift"), and `pardiso_getdiag` for the diagonal before and after factorization. `error` codes map to diagnostics (`-2` out of memory, `-3` ordering failure, others as solver errors with the code).
- **Facts to pin by test, not by memory:** whether `pardiso_getdiag` returns entries in original equation order (test `GetDiagOrder`: diagonal matrix with distinct values in a scrambled ordering), and whether perturbed pivots appear in the inertia counts (test `PerturbedInertia`: a known singular matrix).

## 5. Managed reference backend (`ManagedLdltSolverFactory`)

Evolves `OrderedFactor` (left-looking LDLᵀ in a supplied order):

- Ordering: AMD (approximate minimum degree), in place of natural or supplied order.
- No pivoting, because a correctly built K is symmetric positive definite after constraints.
- Today `OrderedFactor` throws on the first pivot ≤ 1e-12 of its original diagonal. The reference backend instead records every pivot with its original diagonal, replaces a zero, negative or tiny pivot by `1e-8·max(|K_ii|, d_max)`, where `d_max` is the largest diagonal entry of K (so a zero diagonal still gets a nonzero pivot), so the factorization can finish, and reports the equation. Results of a factor with any replaced pivot are not used. Because ADR-003 forbids automatic stabilization in its current wording, this needs the amendment named in `../../MASTER_PROMPT.md` §5.4 before it is coded.
- Single-threaded; it exists to be readable and to cross-check PARDISO, not to be fast.

## 6. Export for outside verification

`mstructural dump-system <model> --case <name>` writes K, M and f in Matrix Market format plus `equations.csv` (equation → joint label, story, DOF; text cells starting with `=`, `+`, `-` or `@` are written as text so a spreadsheet does not evaluate them). Anyone can then solve the same system in SciPy, MATLAB or Octave and compare u, eigenvalues and condition estimates with mStructural without trusting its code.

## 7. Inputs and outputs

- In: `K` in the stiffness state the case names (S6), load vectors per pattern, the case's pattern and scale table.
- Out: displacements, reactions and element forces per case; `FactorDiagnostics`; `ResultDiagnostics` (equilibrium residual, smallest pivot).

## 8. Verification

| Check | Pass |
|---|---|
| Backend parity | Every model in `benchmarks/Models` and the verification suite solved with both backends: displacements relative 1e-9; same diagnostics |
| External algebra | `dump-system`, then SciPy `spsolve` on the same matrices: u relative 1e-9 |
| Load conservation | Σ reactions = Σ loads per pattern and case |
| ETABS | 3-story frame and the benchmark models through E2K: base reactions relative 1e-6, story drifts within 1 %; differences explained |
| Pin-by-test facts | `GetDiagOrder`, `PerturbedInertia` (§4): behaviour recorded in the ADR |
