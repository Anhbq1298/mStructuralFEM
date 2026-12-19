# Ill-conditioning and instability detection

Status: proposal, 19 Dec 2026, commit `e5033bb`. Phases P8 (Stages A to C on linear static), then each later phase adds its checks (§8). Owner requirement with D2: PARDISO must still let the user debug a model like the ETABS analysis log does, so that when members lose degrees of freedom the joint and DOF are named with their coordinates. Solver settings referred to here are in [S3_LINEAR_STATIC.md](S3_LINEAR_STATIC.md) §4–5. UI: analysis log and solver debug panel (`../UI_FORMS_SPEC.md` §7.6).

Reference: ETABS help and CSI Knowledge Base on the analysis log and instability messages (loss of accuracy reported per equation, with joint and DOF); CSI ARM, chapter *Joints and Degrees of Freedom* (null DOFs).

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
| Joint with no element | All its DOFs are null ([S1_DOF.md](S1_DOF.md) §3.1) | Not reported; Error in a case that puts load or mass on it (next row) |
| Load or mass on a null DOF | A load pattern in the case, or the mass source, acts on a DOF that has no equation | Error for that case: joint, DOF, the load pattern or mass source and its value, and the released or missing members |
| Released joint rotation | At a joint, every attached frame end releases the same rotation (or torsion), and no shell, spring or restraint stiffens it | Not reported: the DOF is null ([S1_DOF.md](S1_DOF.md) §3.1 counts releases; open decision O1), gets no equation and changes nothing. Error only in a case that puts load or mass on it |
| Member released at both ends | Axial at both ends; torsion at both ends; moment and shear of the same plane at both ends (for example M3 and V2) | Not reported by itself; any joint DOF left without stiffness is handled by the rows above. Error in a case that loads the member in a direction it no longer carries (for example a distributed load on a beam released for M3 and V2 at both ends) |
| Zero stiffness definitions | E, A or thickness ≤ 0; all modifiers of a stiffness term zero | Error |
| Zero-length frame, degenerate area | Length or area below tolerance | Error |
| Near-duplicate joints | Closer than tolerance and not merged | Warning |
| Frame crossing a shell without a shared node | Possible missing connection | Warning |

Stage A cannot prove a structure stable; it only finds what can be seen locally. A frame with pinned bases and pin-ended beams passes Stage A and fails Stage B.

## 3. Stage B: digits lost and pivots (CSI bands)

For each equation i, with `K_ii` the diagonal before factorization and `D_ii` the pivot after it:

```
digits lost  d_i = log10( K_ii / D_ii )
```

This is the measure ETABS prints in its analysis log (CSI Knowledge Base, *Lost digit of accuracy and Ill-Conditions*, https://web.wiki.csiamerica.com/wiki/spaces/etabs/pages/1474683/Lost+digit+of+accuracy+and+Ill-Conditions). It shows where the matrix is close to singular; it is not a forward-error estimate of the solution. Double precision carries about 15.9 significant digits. The equilibrium residual ([S3_LINEAR_STATIC.md](S3_LINEAR_STATIC.md) §2) is checked as well.

The bands follow CSI's standard solver (owner's decision):

| Digits lost | Listed as |
|---|---|
| `d_i < 6` | Not listed |
| `6 ≤ d_i ≤ 11` | Information |
| `d_i > 11` | Warning: possible instability |

A pivot that the backend had to replace (zero or perturbed; PARDISO `iparm(14)` counts them, the managed backend records them, [S3_LINEAR_STATIC.md](S3_LINEAR_STATIC.md) §5) gets no separate definition: its digits lost are computed from the magnitude of the pivot found before replacement, so it falls in the top band like any other; when that pivot is exactly zero, the row shows `> 15.9` (all digits lost), a computed bound, not a placeholder.

**Pivots.** Besides the table, every factorization reports, as CSI's log does:

- the number of eigenvalues below the shift, that is the number of negative pivots (PARDISO inertia `iparm(23)`; the managed backend counts them). For a static stiffness it should be 0. A non-zero count means instability, a severe ill-condition, or, with geometric stiffness, a load above a buckling load;
- the number of zero or perturbed pivots.

Either count above 0 makes the case status Instability unless Stage C classifies the mechanism as local (§5).

The bands are analysis options with the CSI values as defaults. The current `OrderedFactor` stops at `D_ii ≤ 1e-12·K_ii`, i.e. 12 digits; the bands replace that limit and the factorization no longer stops at the first bad pivot.

Conditions that make the measure valid, and are therefore required: no scaling and no matching in PARDISO (`iparm(11) = iparm(13) = 0`), 1×1 pivots for `Static` and `Diagnostics` (`iparm(21) = 0`), and the diagonal read through `pardiso_getdiag` in original equation order (pinned by test, [S3_LINEAR_STATIC.md](S3_LINEAR_STATIC.md) §4).

The numbers are not expected to match ETABS digit for digit; the verification (§7) compares **which joints and DOFs are listed, in which band**, and the eigenvalues-below-shift count.

## 4. Mapping an equation back to the model

```
equation i ─► DofMap entries (NodeId, DOF, coefficient)
           ─► AnalyticalNode ─► PhysicalOwner
           ─► label shown to the user
```

| Equation stands for | Shown as |
|---|---|
| A physical joint DOF | `J6`, DOF `UX`, and the joint's X, Y, Z |
| A virtual mesh joint | Its generated label (for example `F3~12`, the 12th mesh node of F3), DOF, and X, Y, Z |
| A rigid diaphragm master DOF | `D1@Story2`, DOF `UX`, and the X, Y, Z of the master point |
| An equal-DOF or body constraint | The constraint name, DOF, and the X, Y, Z of its first joint |

DOFs are always reported in global axes, matching `docs/Conventions/SignConventions.md`. The log gives no cause and lists no connected objects (owner's decision): joint, DOF, X, Y, Z and digits lost are enough to find the place in the model, and the exported text can be searched. Selecting a row in the panel highlights the joint in the viewport.

## 5. Stage C: mechanism shape

The flagged equation is where a mechanism shows up last in the elimination order, not necessarily its cause. For each zero, perturbed or negative pivot i:

1. Solve once with the existing (perturbed) factor: `x = K̃⁻¹·e_i`. The tiny pivot makes `x` dominated by the near-null vector.
2. Normalize; confirm with the Rayleigh quotient `xᵀKx / xᵀx` below `1e-6·d_max` (`d_max` the largest diagonal of K). The threshold sits above the pivot perturbation (1e-8 relative) and far below any real stiffness. If the check fails, compute the near-null vector directly with a few steps of inverse iteration on `K + εI`, and say which method gave the shape.
3. With several flagged equations, solve them as one block, orthogonalize, and merge shapes that are nearly parallel (|cos| > 0.99).
4. Expand to all joints with `T·x` and list the joints with the largest movement.
5. Classify. Take the joints whose movement is at least 10% of the largest. If that is one joint, and it is not a support or a diaphragm master, the result is a **local mechanism** at that joint and DOF. If the shape moves two or more joints, a story, a diaphragm master or the whole structure (a rigid-body mode from missing supports), it is a **global mechanism** and the case status is Instability.

The shape is drawn in the viewport on request (*Show mechanism shape*); it is not written into the log as a cause. For the pinned portal of §7 the listed equation is one top joint UX, but the shape shows the whole frame swaying.

| Case status | Results |
|---|---|
| OK | Stored |
| Warning | Stored; warning shown with the results |
| Error | Stored but marked unreliable; excluded from design checks unless the user accepts them in the log |
| Local mechanism | Not stored as results (ADR-003: no factor with a replaced pivot gives results); the log lists the joint and DOF |
| Instability | Not stored as results; the log and mechanism shapes are |

## 6. Report

The same text is shown in the solver debug panel (`../UI_FORMS_SPEC.md` §7.6), written by *Export .LOG* as plain text, returned by the CLI and the API (JSON for the API), and copied by *Copy text*, so it can be searched by joint or DOF when troubleshooting:

```
ANALYSIS LOG   mStructural <version>   Model ThreeStory   Run 12   2026-12-19 12:30
MODEL CHECK    errors 0   warnings 1
  W  <code>  J14 and J15 (Story2) are 3 mm apart and not merged
CASE DEAD      backend PARDISO (oneMKL <version>)
ELEMENT FORMATION   frames 412   shells 1036
NUMBER OF EQUATIONS 1284
DIGITS OF ACCURACY LOST   (below 6 not listed; 6 to 11 information; above 11 possible instability)
  J14   UX   x=18.000  y=8.000  z=3.500   lost  7.1
  J9    UZ   x=12.000  y=8.000  z=3.500   lost 12.8   POSSIBLE INSTABILITY
NUMBER OF EIGENVALUES BELOW SHIFT = 0
NUMBER OF ZERO OR PERTURBED PIVOTS = 0
STATUS         DEAD  WARNING
ANALYSIS COMPLETE   0.42 s
```

## 7. Verification

Each model is a small file in `tests/Verification/Models/Diagnostics`, run on both backends, and exported to E2K ([E2K_EXPORT.md](../E2K_EXPORT.md)) so the same model can be run in ETABS and its analysis log compared.

| Model | Expected |
|---|---|
| V1 Two-bay portal, pinned bases, beams pinned at both ends | Stage A clean; a top joint UX listed above 11 digits, a zero or perturbed pivot counted, case Instability; mechanism shape = sway of all three columns |
| V2 Joint drawn but not connected | Nothing reported; with a point load on it, Error for that case naming the joint, DOF and load pattern |
| V3 Cantilever along X with torsion released at the support end | The member carries no torsion, so free-end RX is inactive and dropped silently; with a torque at the free end, Error for that case; never Instability |
| V4 Column with axial modifier 1e12 | Its top joint UZ listed with more than 11 digits lost: possible instability |
| V5 Rigid diaphragm on columns pinned at both ends, no walls | Instability named as `Diaphragm D1 @ Story, UX` and `UY` |
| V6 Floor of shells only | Nothing reported for drilling rotations (inactive, dropped silently) |
| V7 Regular 3-story frame (`ThreeStory.e2k`) | No warnings (false-positive check) |
| V8 Frame with P-Delta preload above the first buckling load | Eigenvalues below shift ≥ 1, reported as a load above a buckling load |
| V9 Joint where every member is released for the same moment | Nothing reported and the case runs; with a moment applied at that joint, Error for that case naming joint, DOF, load and released members; never Instability. ETABS flags this joint even without load (open decision O1): an expected difference in the comparison |
| V10 Joint held only by two collinear truss members | Stage B zero pivot at the transverse DOF; Stage C shape moves that joint only, reported as Local mechanism |

Pass: both backends list the same equations in the same bands, with the same eigenvalues-below-shift count; the joints, DOFs and bands match ETABS's log for the same E2K, or each difference is explained in `docs/Verification`.

## 8. Checks per analysis phase

| Phase | Document | What is checked | Reported as |
|---|---|---|---|
| Model check | §2 | Loads or mass on null DOFs, zero stiffness definitions, degenerate geometry, near-duplicate joints, possible missing connections | Per case where a load is involved |
| Stiffness and assembly | [S2_STIFFNESS.md](S2_STIFFNESS.md) | NaN or infinity, non-finite diagonal, element contract failures (a condensed release that is not positive semidefinite) | Error naming the element and its object |
| Linear static | [S3_LINEAR_STATIC.md](S3_LINEAR_STATIC.md) | Stages B and C on K (CSI bands, eigenvalues below shift); equilibrium residual | This document §3–6 |
| Modal | [S4_MODAL.md](S4_MODAL.md) | Sturm count; mode residuals; mass on null DOFs | Warning per missed or unconverged mode |
| Preset P-Delta | [S5_PDELTA.md](S5_PDELTA.md) | Stages B and C on `K + Kg`; negative pivot = preload above a buckling load; iteration not converged | Against the P-Delta state, once, not per case |
| Nonlinear static | [S7_NONLINEAR_STATIC.md](S7_NONLINEAR_STATIC.md) | Tangent inertia per step (limit or bifurcation point), digits lost when the flagged set changes, step halvings and null steps | Per step in the case log |
| Buckling and RSA | [S8_BUCKLING_RSA.md](S8_BUCKLING_RSA.md) | Sturm count on `K + σ·Kg`; modal case diagnostics carried into RSA | Per case |

## 9. Open decision O1 (owner)

ETABS treats any DOF of a joint with a connected element as active, so it reports a joint whose members all release the same moment as unstable, even with no load. This spec drops that DOF as null and reports it only when a load or mass acts on it. Both behaviours sit behind `ReleasedJointDofPolicy` ([S1_DOF.md](S1_DOF.md) §3.1): `DropUnlessLoaded` (default) and `EtabsActive`. Until the owner chooses, keep the default, test both, and list each such joint in the ETABS comparison as an expected difference.
