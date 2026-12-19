# S4. Mass source and modal analysis

Status: proposal, 19 Dec 2026. Part of the solver folder ([README.md](README.md)). Phase P10. Options: [LOAD_CASE_OPTIONS.md](LOAD_CASE_OPTIONS.md) §2 and §3.2.

## 1. Reference

- CSI ARM, chapter *Modal Analysis*: eigenvector and Ritz-vector analysis, shift and cutoff frequencies, convergence tolerance, automatic shifting, static correction modes, mass participation.
- ETABS help, *Mass Source Data* and *Load Case Data – Modal*.
- E2K keywords seen in ETABS 22 files: `MASSSOURCE` with its include flags, `MASSSOURCELOAD`; `LOADCASE … TYPE "Modal - Eigen"` or `"Modal - Ritz"`, `MAXMODES`, `MINMODES`, `EIGENSHIFTFREQ`, `EIGENCUTOFF`, `EIGENTOL`, `ALLOWAUTOFREQSHIFT`, `ACCEL … STATICCORR`.

## 2. Mass source

Element self-mass, additional assigned mass, and specified load patterns with multipliers, each switch as ETABS has it (include elements, added mass, loads; lateral and vertical mass; lump at story levels). Mass from loads uses the patterns' gravity components divided by g. Double counting (self-weight pattern and element mass both on) is an error with both sources named. One mass source is the default; a modal case names the one it uses. Mass on null DOFs is reported per [ILL_CONDITIONING.md](ILL_CONDITIONING.md) §2.

## 3. Eigen

- Problem `K·φ = λ·M·φ` with lumped M (consistent mass later). M may be singular (massless rotations); shift-invert handles that.
- Method: shift-invert subspace iteration or block Lanczos on `(K − σM)⁻¹M` with M-orthogonalization, `σ` from the case's shift frequency (slightly below zero when it is 0). Number of modes between the case's minimum and maximum, no fixed cap.
- Cutoff frequency: modes above it are not computed. Convergence tolerance: relative change of eigenvalue between iterations, the case's `EIGENTOL`.
- **Sturm check:** the negative pivots of `K − σ'M` (PARDISO inertia `iparm(23)`) count eigenvalues below `σ'`. With `σ'` just above the largest computed eigenvalue, the count must equal the number of modes found; otherwise a mode was missed and the solver iterates or reports.
- Per mode: residual `‖K·φ − λ·M·φ‖ / ‖K·φ‖`, M-orthonormality, participating mass ratios per direction, cumulative sum against the case target.
- Stiffness: the case's stiffness state (S6), so a modal case can use the P-Delta stiffness.

## 4. Ritz vectors

Load-dependent Ritz vectors from starting loads (acceleration UX, UY, UZ, RZ or patterns), with static correction where the case asks for it, maximum cycles and target dynamic participation ratios as in ETABS. Behind the same `IEigenSolver`; the option is disabled in the form until it passes its gate.

## 5. Inputs and outputs

- In: K in the case's stiffness state, M from the mass source, the modal case options.
- Out: periods, frequencies, mode shapes, participation factors and mass ratios, per-mode diagnostics, Sturm count.

## 6. Verification

| Check | Pass |
|---|---|
| External algebra | `dump-system`, then SciPy `eigsh` on the same K and M: eigenvalues relative 1e-8 |
| Sturm | Model with 2 repeated frequencies and a requested count that splits them: the count check catches the missing mode |
| Mass | Total mass equals the mass source total to 1e-12 relative |
| ETABS | Same E2K in ETABS: first three periods within 1 %, cumulative mass ratios within 1 % |
