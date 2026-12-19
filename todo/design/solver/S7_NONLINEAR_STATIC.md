# S7. Nonlinear static analysis

Status: proposal, 19 Dec 2026. Part of the solver folder ([README.md](README.md)). References to the CSI Analysis Reference Manual (CSI ARM) and the ETABS user manual name the chapter; the phase that implements this file checks each cited behaviour against the current manual and against ETABS on a small model before coding.

## 1. References

- CSI ARM, chapters *Nonlinear Static Analysis* and *Geometric Nonlinearity*.
- ETABS help, *Load Case Data – Nonlinear Static* and *Nonlinear Iteration* (https://docs.csiamerica.com/help-files/etabs/Menus/Define/Load_Cases/Static_Nonlinear_Pushover_Cases/Nonlinear_Iteration.htm): use iteration; maximum constant-stiffness iterations per step; maximum Newton-Raphson iterations per step (both zero lets the program choose); relative convergence tolerance comparing the force error with the force acting on the structure.

## 2. Scope, in order of delivery

This file is P12b (`../../MASTER_PROMPT.md` §8); P12a is [S6_STIFFNESS_FROM.md](S6_STIFFNESS_FROM.md). In order, each with its own gate and verified benchmark (MASTER rule 4):

1. **P12b, first gate:** P-Delta in the tangent stiffness, linear materials, load and displacement control, continue from state.
2. **P12b, second gate:** P-Delta plus large displacements, with corotational frame and shell kinematics.
3. **After P12:** material and contact (tension-only and compression-only frames and springs, gap and hook links, frame hinges with event-to-event stepping), then staged construction (groups added and removed by stage, each stage continuing from the previous one).

## 3. Solution method (CSI ARM, chapter *Nonlinear Static Analysis*)

- Incremental loading in steps; within each step, iterations: constant-stiffness iterations first, then Newton-Raphson with the tangent stiffness, as ETABS does.
- Convergence on the relative unbalanced force: ‖r − f(u)‖ / ‖r‖ below the case tolerance.
- Step control: automatic step reduction when a step fails to converge (null step), up to the maximum null steps; maximum total steps per case.
- Line search optional (ETABS: use line search, max line searches, acceptance tolerance, step factor).
- Event-to-event stepping is for hinges and is part of P12.
- **Load control:** apply the full load pattern combination in steps.
- **Displacement control:** monitored joint DOF drives the step size up to a target displacement; with "use conjugate displacement" or "use monitored displacement" as in ETABS.
- **Initial conditions:** zero (unstressed) or continue from the end of another nonlinear case; loads and state carry over, results add (unlike a linear case on that stiffness, [S6_STIFFNESS_FROM.md](S6_STIFFNESS_FROM.md)).
- **Stopping:** target reached; maximum total steps; maximum null steps; or a stability failure. The case reports which, with the last converged state saved. Its tangent at the last converged step is a stiffness state other cases may use (S6).
- **Results saved:** final state only, or multiple states with minimum and maximum number of saved states.

## 4. Geometric nonlinearity

- **P-Delta:** K_G from current member forces ([S5_PDELTA.md](S5_PDELTA.md) §2), small displacements.
- **P-Delta plus large displacements:** corotational frame and shell formulation; equilibrium in the deformed configuration.

## 5. Diagnostics

Each step factor goes through [ILL_CONDITIONING.md](ILL_CONDITIONING.md). A negative pivot during load control means a limit point (buckling or snap-through) and stops the case with the step, load factor and the mechanism shape; displacement control can pass a limit point, so the log suggests it. Digits lost are reported at the first step and whenever the set of flagged DOFs changes. The case log lists per step: load factor, iterations by type, residual, events and step halvings. Non-convergence reports the last converged step, the unbalanced force norm and the joints with the largest unbalance.

## 6. Verification

| Check | Pass |
|---|---|
| Euler column with small imperfection, P-Delta | Load-displacement curve approaches P_cr |
| Cantilever, large rotation tip moment (elastica) | Closed form within 1 % |
| Lee's frame, displacement control | Published curve |
| Tension-only bracing (after P12) | Compression diagonals carry zero; equal to the frame with them removed |
| Continue from state | A case continued from another equals one case with both load sets applied in sequence |
| 3-story frame gravity P-Delta then lateral | ETABS nonlinear case within 1 % |
