# S6. Which stiffness a case uses

Status: proposal, 19 Dec 2026. Part of the solver folder ([README.md](README.md)). Phases P8c (unstressed only), P10b (preset P-Delta), P12a (end of a nonlinear case).

## 1. Reference

- CSI ARM, chapter *Load Cases*: linear cases use the stiffness of the unstressed structure or of the end of a nonlinear case; loads of that nonlinear case are not included in the linear results; superposition holds only among cases that use the same stiffness.
- ETABS help, *Load Case Data – Linear Static* and *– Modal*: stiffness to use (zero initial conditions, unstressed state; or stiffness at the end of a nonlinear case); for P-Delta, use the preset P-Delta settings, or "Use Nonlinear Case (Loads at End of Case NOT Included)".
- E2K: `INITCOND` on a load case: `"PRESET"` for the preset P-Delta state, a case name for the end of that nonlinear case, and the unstressed value. The exact spelling of the unstressed value is pinned by a round-trip test against ETABS 22 before the writer emits it.

## 2. Stiffness states

| State | Source | Phase |
|---|---|---|
| Unstressed | `K` from S2 | P8c |
| Preset P-Delta | `K + Kg` from S5 | P10b |
| End of nonlinear case N | Tangent stiffness at the last step of N, including its geometric stiffness and nonlinear state (S7) | P12a; until material nonlinearity exists (after P12), only nonlinear cases with linear materials, the common ETABS use: gravity P-Delta first, then lateral |

`AnalysisRunner` groups cases by state: each state is factored once, and its cases share that factor. A state depends on its source case (`IAnalysisCase.DependsOn`), so runs are ordered and a stale source makes its dependents stale.

## 3. Rules

- Results of a linear case on a non-unstressed state exclude the loads of the source nonlinear case (CSI ARM rule); the result header says which state was used.
- Combinations warn when they add linear cases that use different stiffness states, because superposition does not hold between them.
- Modal, buckling and response-spectrum cases take a state the same way.

## 4. Verification

| Check | Pass |
|---|---|
| Sharing | Ten linear cases on one state factor once (counted in the log) |
| Ordering | A case on the state of nonlinear case N runs after N, and is stale when N is |
| Equivalence | A linear lateral case on the end of a gravity P-Delta nonlinear case equals the iterative preset with the same gravity loads, drifts to 1e-6 |
| ETABS | Same E2K: a linear lateral case on the preset P-Delta state gives the same drifts as ETABS within 1 % |
