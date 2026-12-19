# S5. P-Delta: geometric stiffness and the preset P-Delta options

Status: proposal, 19 Dec 2026. Part of the solver folder ([README.md](README.md)). Phase P10. Options: [LOAD_CASE_OPTIONS.md](LOAD_CASE_OPTIONS.md) §2. How linear cases use the result: [S6_STIFFNESS_FROM.md](S6_STIFFNESS_FROM.md).

## 1. Reference

- CSI ARM, chapter *Geometric Nonlinearity*: the P-Delta effect, initial P-Delta analysis, P-Delta forces in the frame element, large displacements.
- ETABS help, *Preset P-Delta Options* (https://docs.csiamerica.com/help-files/etabs/Menus/Define/Preset_P_Delta_Options.htm): automation method None, Non-Iterative – Based on Mass, Iterative – Based on Loads; relative convergence tolerance; load patterns with scale factors.
- CSI Knowledge Base, *P-Delta analysis parameters* (https://web.wiki.csiamerica.com/wiki/spaces/etabs/pages/1474762/P-Delta+analysis+parameters): ETABS uses the same stiffness for all linear static, response-spectrum and linear time-history cases; the mass method is a stick-model approximation suited to one rigid diaphragm per story; the load method works element by element.
- E2K: `PDELTA METHOD "…" TOL …` and `PDELTA LOAD "pattern" FACTOR …` under `$ ANALYSIS OPTIONS`; a linear case that uses it has `INITCOND "PRESET"`.

## 2. Geometric stiffness

`IGeometricElement.GeometricStiffness(preload, kg)` (MASTER §5.1). Frame: the consistent 12 × 12 geometric matrix from the axial force of the preload state (the axial-force term of the CSI ARM frame P-Delta formulation, without large rotations). It captures P-Δ between joints; P-δ along a member needs internal joints, so how much P-δ is captured depends on the compiler's frame subdivision, as in ETABS. Truss: the 6 × 6 string stiffness. Shells: membrane-force geometric stiffness for MITC4 + QM6, later in P10 after the frame form passes its gate; until then shells contribute no Kg and the run log says so. `K_PΔ = K + Kg(P)`.

## 3. Preset P-Delta methods

| Method | Preload | Iteration | Notes |
|---|---|---|---|
| None | | | `K` is used as is |
| Non-iterative, based on mass | Story weight from the mass source: `P_i = g · Σ m` of the stories above | None | Story-level stick model: Kg terms on the diaphragm master lateral DOFs between story i and i−1, `±P_i / h_i`. Needs one rigid diaphragm per story; otherwise the case reports that the method does not apply. This replaces today's `StoryPDeltaRunner`, labelled as an approximation |
| Iterative, based on loads | Linear combination of patterns × scale factors | Solve `K_PΔ(P_k)·u = f`, recompute element axial forces, rebuild Kg, repeat | Converged when the force error relative to the force acting is below the tolerance (CSI Knowledge Base); maximum iterations are an analysis option; non-convergence is an error with the last two residuals |

The converged `K_PΔ` is the model's preset P-Delta stiffness state, factored once and shared by every case that asks for it (S6).

## 4. Checks

- Negative pivot in `K_PΔ`: the preload exceeds a buckling load. Error for every case that uses the state, naming the patterns that produced the preload, with the mechanism shape ([ILL_CONDITIONING.md](ILL_CONDITIONING.md) §5).
- Digits lost in `K_PΔ` in the CSI bands and its eigenvalues below shift: reported against this state, not against each case.
- Iteration history in the log: iteration, residual, largest change of axial force and where.

## 5. Inputs and outputs

- In: K, the preset options, the mass source or the preload patterns, elements that implement `IGeometricElement`.
- Out: the preset P-Delta stiffness state with its factor and diagnostics; the preload axial forces (shown in the log, not as case results).

## 6. Verification

| Check | Pass |
|---|---|
| Kg element | Finite-difference check of Kg against the tangent of internal forces |
| Euler column | First buckling load from `K + λKg` within 0.5 % of the closed form with 8 elements |
| Portal sway | Amplification `1 / (1 − P/P_cr)` against the closed form within 1 % |
| P-Delta equilibrium | Deformed-shape equilibrium of a cantilever column with axial and lateral load |
| ETABS | Same E2K with each method: story drifts within 1 %, base reactions relative 1e-6 |
