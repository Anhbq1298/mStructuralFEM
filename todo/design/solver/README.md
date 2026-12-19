# Solver documents

Status: proposal, 19 Dec 2026. Replaces the former `design/SOLVER.md` (split into S1–S4) and moves `ILL_CONDITIONING.md` here. Decision D2 (PARDISO production backend, managed LDLᵀ reference) and the interfaces in `../../MASTER_PROMPT.md` §5.2–5.4 still hold. Each file follows the CSI Analysis Reference Manual and the ETABS user manual and names how it is verified against ETABS.

| File | Owns | Phase (`../../MASTER_PROMPT.md` §8) |
|---|---|---|
| [S1_DOF.md](S1_DOF.md) | DofMap, active/null DOFs, restraints, constraints, diaphragms | P8 |
| [S2_STIFFNESS.md](S2_STIFFNESS.md) | Frame, shell, link stiffness; releases, offsets, modifiers; assembly | P8 |
| [S3_LINEAR_STATIC.md](S3_LINEAR_STATIC.md) | Solver contract, PARDISO and managed backends, linear static, `dump-system` | P8 |
| [S4_MODAL.md](S4_MODAL.md) | Mass source, eigen and Ritz, Sturm check | P10 |
| [S5_PDELTA.md](S5_PDELTA.md) | P-Delta preset, geometric stiffness | P10 |
| [S6_STIFFNESS_FROM.md](S6_STIFFNESS_FROM.md) | Which stiffness a case uses: unstressed, preset P-Delta, end of a nonlinear case | P8, P10, P12 |
| [S7_NONLINEAR_STATIC.md](S7_NONLINEAR_STATIC.md) | Newton-Raphson, load and displacement control, geometric nonlinearity | P12 |
| [S8_BUCKLING_RSA.md](S8_BUCKLING_RSA.md) | Linear buckling, response spectrum | P10 |
| [ILL_CONDITIONING.md](ILL_CONDITIONING.md) | Model check, digits lost, mechanism shape, log; used by every phase above | P8 onward |
| [LOAD_CASE_OPTIONS.md](LOAD_CASE_OPTIONS.md) | Load case fields mapped to ETABS and E2K | P5 (data), P8–P12 (behaviour) |

Open decision: released-joint DOFs, ETABS-active or dropped unless loaded ([S1_DOF.md](S1_DOF.md) §3.1, switch `ReleasedJointDofPolicy`).
