# Ill-conditioning and instability detection

Status: proposal, 19 Dec 2026, commit `e5033bb`. Owner requirement with D2: PARDISO must still let the user debug a model like the ETABS analysis log does, so that when members lose degrees of freedom the joint, DOF and objects are named. Solver settings referred to here are in [SOLVER.md](SOLVER.md) §5–6. UI: Analysis Log and Diagnostics form (`UI_FORMS_SPEC.md` §7.5).

## 1. Three stages

| Stage | When | Catches |
|---|---|---|
| A. Model check | Before assembly, cheap, local | Errors visible from topology and assignments alone |
| B. Factor diagonal | During factorization, both backends | Global mechanisms and loss of accuracy |
| C. Mechanism shape | After a zero or negative pivot | Where the mechanism really is, and whether it is local (one joint) or global |

A case reports the worst status found: OK, Warning, Error, Local mechanism or Instability (§5). Only a global mechanism is called instability.

## 2. Stage A: model check (`ModelChecker`)

Principle: structural sense first, numbers to confirm it. A finding is reported only when it changes a result or a decision. A DOF or a member that carries nothing and is asked to carry nothing is dropped silently, with no warning and no log line.

Each finding names joint label and story (or object label), DOF and objects, and has a code from `docs/Conventions/ErrorCodes.md`.

| Check | Rule | Severity |
|---|---|---|
| Joint with no element | All its DOFs are inactive ([SOLVER.md](SOLVER.md) §2.1) | Not reported; Error in a case that puts load or mass on it (next row) |
| Load or mass on an inactive DOF | A load pattern in the case, or the mass source, acts on a DOF that has no equation | Error for that case: joint, DOF, the load pattern or mass source and its value, and the released or missing members |
| Released joint rotation | At a joint, every attached frame end releases the same rotation (or torsion), and no shell, spring or restraint stiffens it | Not reported: the DOF is inactive ([SOLVER.md](SOLVER.md) §2.1 counts releases), gets no equation and changes nothing. Error only in a case that puts load or mass on it |
| Member released at both ends | Axial at both ends; torsion at both ends; moment and shear of the same plane at both ends (for example M3 and V2) | Not reported by itself; any joint DOF left without stiffness is handled by the rows above. Error in a case that loads the member in a direction it no longer carries (for example a distributed load on a beam released for M3 and V2 at both ends) |
| Zero stiffness definitions | E, A or thickness ≤ 0; all modifiers of a stiffness term zero | Error |
| Zero-length frame, degenerate area | Length or area below tolerance | Error |
| Near-duplicate joints | Closer than tolerance and not merged | Warning |
| Frame crossing a shell without a shared node | Possible missing connection | Warning |

Stage A cannot prove a structure stable; it only finds what can be seen locally. A frame with pinned bases and pin-ended beams passes Stage A and fails Stage B.

## 3. Stage B: digits lost from the factor diagonal

For each equation i, with `K_ii` the diagonal before factorization and `D_ii` the pivot after it:

```
digits lost  d_i = log10( K_ii / D_ii )
```

This is a heuristic indicator of where the matrix is close to singular, not a forward-error estimate of the solution. Double precision carries about 15.9 significant digits, and a large `d_i` says that equation's pivot lost most of them; how much that affects the solution depends on the load. The threshold is calibrated on the verification models (§7), and the equilibrium residual (`design/SOLVER.md` §7) is checked as well. If `K_ii = 0` for an active equation, `d_i` is infinite and the status is Instability.

| Pivot state | Condition | Status |
|---|---|---|
| Normal | `d_i ≤ limit` | OK, not listed |
| Small | `d_i > limit` | Warning: the joint and DOF are reported as ill-conditioned |
| Zero or perturbed | the backend had to replace the pivot (PARDISO `iparm(14)` counts them; the managed backend records them, [SOLVER.md](SOLVER.md) §6) | Zero stiffness at that DOF; Stage C (§5) decides Local mechanism or Instability |
| Negative | `D_ii < 0` (PARDISO inertia `iparm(23)`) | Instability (global); in a case with geometric stiffness, "load exceeds a buckling load" |

Default: `limit = 10` (under about 6 digits left), an analysis option. There is one threshold, as in ETABS: a DOF is either reported or not. The current `OrderedFactor` stops at `D_ii ≤ 1e-12·K_ii`, i.e. 12 digits; that limit is replaced by this threshold and the factorization no longer stops at the first bad pivot.

Conditions that make the measure valid, and are therefore required: no scaling and no matching in PARDISO (`iparm(11) = iparm(13) = 0`), 1×1 pivots for `Static` and `Diagnostics` (`iparm(21) = 0`), and the diagonal read through `pardiso_getdiag` in original equation order (pinned by test, [SOLVER.md](SOLVER.md) §5).

ETABS reports a similar loss-of-accuracy measure in its analysis log. The numbers are not expected to match digit for digit; the verification (§7) compares **which joints and DOFs are flagged and with what status**.

## 4. Mapping an equation back to the model

```
equation i ─► DofMap entries (NodeId, DOF, coefficient)
           ─► AnalyticalNode ─► PhysicalOwner
           ─► label shown to the user
```

| Equation stands for | Shown as |
|---|---|
| A physical joint DOF | `J6 (Story1) UX`, plus every object connected to J6 |
| A virtual mesh joint | `F3 mesh node at (2.40, 1.20) on Story2, UZ`, plus F3 and the elements around it |
| A rigid diaphragm master DOF | `Diaphragm D1 @ Story2, UX`, plus the objects of that diaphragm instance |
| An equal-DOF or body constraint | The constraint name and its first two joints |

DOFs are always reported in global axes, matching `docs/Conventions/SignConventions.md`.

## 5. Stage C: mechanism shape

The flagged equation is where a mechanism shows up last in the elimination order, not necessarily its cause. For each zero, perturbed or negative pivot i:

1. Solve once with the existing (perturbed) factor: `x = K̃⁻¹·e_i`. The tiny pivot makes `x` dominated by the near-null vector.
2. Normalize; confirm with the Rayleigh quotient `xᵀKx / xᵀx` below `1e-6·d_max` (`d_max` the largest diagonal of K). The threshold sits above the pivot perturbation (1e-8 relative) and far below any real stiffness. If the check fails, compute the near-null vector directly with a few steps of inverse iteration on `K + εI`, and say which method gave the shape.
3. With several flagged equations, solve them as one block, orthogonalize, and merge shapes that are nearly parallel (|cos| > 0.99).
4. Expand to all joints with `T·x` and list the joints with the largest movement.
5. Classify. Take the joints whose movement is at least 10% of the largest. If that is one joint, and it is not a support or a diaphragm master, the result is a **local mechanism**: the log names the joint, the DOF and the connected members, in the same form as ETABS's joint-level warning ("zero stiffness at J12 UY, members B3 B4"). If the shape moves two or more joints, a story, a diaphragm master or the whole structure (a rigid-body mode from missing supports), it is a **global mechanism** and the case status is Instability.

The viewport shows each shape as a deformed shape. For the pinned portal of §7 the flagged equation is one top joint UX, but the shape shows the whole frame swaying, which is the real cause.

| Case status | Results |
|---|---|
| OK | Stored |
| Warning | Stored; warning shown with the results |
| Error | Stored but marked unreliable; excluded from design checks unless the user accepts them in the log |
| Local mechanism | Not stored as results (ADR-003: no factor with a replaced pivot gives results); the log names the joint, DOF and members |
| Instability | Not stored as results; the log and mechanism shapes are |

## 6. Report

Text log (Export Log, CLI and API return the same content; JSON for the API):

```
ANALYSIS LOG   mStructural <version>   Model ThreeStory   Run 12   2026-12-19 12:30
MODEL CHECK    errors 0   warnings 1
  W  <code>  J14 and J15 (Story2) are 3 mm apart and not merged
FACTORIZATION  case DEAD   backend PARDISO (oneMKL <version>)   equations 58
  perturbed pivots 1   negative pivots 0   limit > 10 digits
  EQ   JOINT  STORY   DOF  DIGITS  PIVOT      OBJECTS
  41   J6     Story1  UX   15.8    perturbed  C1 C2 C3 B1 B2
  13   J4     Story1  UZ   11.4    small      C1
MECHANISM 1    global, joints moving most: J4 J5 J6 (UX), rigid sway of Story1
STATUS         DEAD  INSTABILITY  (results not stored)
```

## 7. Verification

Each model is a small file in `tests/Verification/Models/Diagnostics`, run on both backends, and exported to E2K ([E2K_EXPORT.md](E2K_EXPORT.md)) so the same model can be run in ETABS and its analysis log compared.

| Model | Expected |
|---|---|
| V1 Two-bay portal, pinned bases, beams pinned at both ends | Stage A clean; Stage B Instability at a top joint UX; mechanism = sway of all three columns |
| V2 Joint drawn but not connected | Nothing reported; with a point load on it, Error for that case naming the joint, DOF and load pattern |
| V3 Cantilever along X with torsion released at the support end | The member carries no torsion, so free-end RX is inactive and dropped silently; with a torque at the free end, Error for that case; never Instability |
| V4 Column with axial modifier 1e12 | Ill-conditioned at its top joint UZ (more than 10 digits lost) |
| V5 Rigid diaphragm on columns pinned at both ends, no walls | Instability named as `Diaphragm D1 @ Story, UX` and `UY` |
| V6 Floor of shells only | Nothing reported for drilling rotations (inactive, dropped silently) |
| V7 Regular 3-story frame (`ThreeStory.e2k`) | No warnings (false-positive check) |
| V8 Frame with P-Delta preload above the first buckling load | Negative pivot reported as exceeding a buckling load |
| V9 Joint where every member is released for the same moment | Nothing reported and the case runs; with a moment applied at that joint, Error for that case naming joint, DOF, load and released members; never Instability |
| V10 Joint held only by two collinear truss members | Stage B zero pivot at the transverse DOF; Stage C shape moves that joint only, reported as Local mechanism |

Pass: both backends flag the same equations with the same status; the joints and DOFs match ETABS's warnings for the same E2K, or each difference is explained in `docs/Verification`.
