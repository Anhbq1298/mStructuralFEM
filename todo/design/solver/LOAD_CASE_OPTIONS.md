# Load case options, mapped to ETABS and E2K

Status: proposal, 19 Dec 2026. Part of the solver folder ([README.md](README.md)). Data in P5 (defined, saved, exported, imported); each option is enabled for analysis in the phase that implements it (column *Runs from*). Until then the form shows it disabled with its reason, and the data still round-trips through E2K (D3). UI: `../UI_FORMS_SPEC.md` §7.5.

## 1. Reference

- CSI ARM, chapters *Load Cases*, *Modal Analysis*, *Geometric Nonlinearity*, *Nonlinear Static Analysis*, *Linear Buckling Analysis*, *Response-Spectrum Analysis*.
- ETABS help, *Load Case Data* forms per type; *Preset P-Delta Options*; *Mass Source Data*; *Nonlinear Iteration*.
- E2K keywords: the ones marked **seen** appear in ETABS 22 files we have read; the ones marked **pin** are not confirmed yet, and the writer must not emit them until a round-trip test against a file saved by ETABS 22 fixes their spelling (`../E2K_EXPORT.md` §7). Defaults are ETABS's, read from ETABS 22 when that test is written; this document does not guess them.

## 2. Model-level analysis options

| Field | ETABS | E2K | Values | Runs from |
|---|---|---|---|---|
| Available DOFs | Analysis Options, active degrees of freedom | `ACTIVEDOF "UX UY UZ RX RY RZ"` (seen) | Subset of the six | P8 |
| Mass source | Define > Mass Source: element self-mass, additional mass, specified load patterns with multipliers, lateral and vertical mass, lump at story levels | `MASSSOURCE "name" INCLUDEELEMENTS … INCLUDEADDEDMASS … INCLUDELOADS … INCLUDELATERALMASS … INCLUDEVERTICALMASS …`, `MASSSOURCELOAD "name" "pattern" factor` (seen) | As ETABS | P5 data, P10 modal |
| Preset P-Delta method | Define > P-Delta Options, automation method | `PDELTA METHOD "…"` (seen: `"ITERATIVE"`; others pin) | None, non-iterative based on mass, iterative based on loads | P10 |
| Preset P-Delta tolerance | Relative convergence tolerance | `PDELTA … TOL x` (seen) | > 0 | P10 |
| Preset P-Delta load | Load pattern and scale factor table | `PDELTA LOAD "pattern" FACTOR f` (seen) | Patterns × factors | P10 |
| Preset P-Delta maximum iterations | Analysis option | pin | Integer | P10 |

## 3. Load cases

Every case has a name, a type and a design type flag as ETABS has it; E2K `LOADCASE "name" TYPE "…"` (seen: `"Linear Static"`, `"Modal - Eigen"`, `"Modal - Ritz"`, `"Response Spectrum"`; nonlinear, buckling: pin).

### 3.1 Linear static

| Field | ETABS | E2K | Values | Runs from |
|---|---|---|---|---|
| Stiffness to use | Zero initial conditions, or stiffness at end of a nonlinear case; P-Delta from preset settings | `INITCOND` (seen: `"PRESET"`; unstressed value and case name: pin) | Unstressed, preset P-Delta, end of nonlinear case N ([S6](S6_STIFFNESS_FROM.md)) | P8c, P10b, P12a |
| Loads applied | Load type (pattern or acceleration), name, scale factor | `LOADPAT "p" SF s`, `ACCEL "UX" SF s` (seen) | Table | P8 |
| Mass source | For acceleration loads | pin | Mass source | P10 |

### 3.2 Modal

| Field | ETABS | E2K | Values | Runs from |
|---|---|---|---|---|
| Type | Eigen or Ritz | `TYPE "Modal - Eigen"`, `"Modal - Ritz"` (seen) | | P10 (Ritz after its gate) |
| Stiffness to use | As 3.1 | `INITCOND` | As 3.1 | P10 |
| Mass source | | pin | | P10 |
| Number of modes | Maximum, minimum | `MAXMODES`, `MINMODES` (seen) | Integers | P10 |
| Eigen parameters | Frequency shift, cutoff, convergence tolerance, automatic shifting | `EIGENSHIFTFREQ`, `EIGENCUTOFF`, `EIGENTOL`, `ALLOWAUTOFREQSHIFT` (seen) | | P10 |
| Ritz starting loads | Acceleration UX, UY, UZ, RZ or patterns, with static correction; maximum cycles; target dynamic participation ratios | `ACCEL "UX" STATICCORR "YES"` (seen); others pin | | Ritz gate |

### 3.3 Nonlinear static

| Field | ETABS | E2K | Values | Runs from |
|---|---|---|---|---|
| Initial conditions | Zero, or continue from state at end of nonlinear case (its loads included) | `INITCOND` (pin) | Zero, case N | P12b |
| Geometric nonlinearity | None, P-Delta, P-Delta plus large displacements | pin | | P12b |
| Loads applied | As 3.1 | `LOADPAT`, `ACCEL` | | P12b |
| Mass source | | pin | | P12b |
| Load application | Full load; or displacement control with the monitored joint and DOF (or generalized displacement), target value, conjugate or monitored displacement | pin | | P12b |
| Results saved | Final state only; or multiple states, minimum and maximum saved steps, positive increments only | pin | | P12b |
| Solution control | Maximum total steps (per stage), maximum null (zero) steps | pin | | P12b |
| Iteration | Use iteration; maximum constant-stiffness iterations per step; maximum Newton-Raphson iterations per step; relative convergence tolerance | pin | Both iteration counts 0 = automatic, as ETABS | P12b |
| Line search | Use line search, maximum line searches per iteration, acceptance tolerance, maximum line search step increase | pin | | P12b |
| Event-to-event stepping | Use event-to-event, event lumping tolerance, maximum events per step | pin | | After P12 |
| Hinge unloading | Unload entire structure, apply local redistribution, restart using secant stiffness | pin | | After P12 |
| Staged construction | Stages with groups added or removed, durations | pin | | After P12 |

### 3.4 Buckling

| Field | ETABS | E2K | Values | Runs from |
|---|---|---|---|---|
| Stiffness to use | As 3.1 | `INITCOND` | | P10 |
| Loads applied | Reference load table | `LOADPAT`, `ACCEL` | | P10 |
| Number of buckling modes, eigenvalue convergence tolerance | | pin | | P10 |

### 3.5 Response spectrum

| Field | ETABS | E2K | Values | Runs from |
|---|---|---|---|---|
| Modal case | | `MODALCASE "m"` (seen) | | P10 |
| Loads applied | Direction U1, U2, U3, function, scale factor | `ACCEL "U1" FUNC "f" SF s` (seen) | | P10 |
| Modal combination | CQC, SRSS, absolute, GMC, NRC 10 percent, double sum | pin | CQC and SRSS first | P10 |
| Directional combination | SRSS, CQC3, absolute (with scale factor for 100/30) | pin | SRSS and 100/30 first | P10 |
| Damping | Constant, or interpolated by period or frequency | `MODALDAMPTYPE "…" CONSTDAMP d` (seen) | | P10 |
| Diaphragm eccentricity | Ratio of diaphragm dimension, overrides per diaphragm | `ECCENRATIOTYPICAL r` (seen) | Default 0.05 is ETABS's, confirm when pinned | P10 |

## 4. Data model

```csharp
public sealed record LoadCaseDefinition(
    LoadCaseId Id, string Name, LoadCaseKind Kind,
    CaseStiffness Stiffness,                 // Unstressed | PresetPDelta | EndOf(LoadCaseId), S6
    IReadOnlyList<CaseLoad> Loads,           // pattern or acceleration, scale
    MassSourceId? MassSource,
    ICaseOptions Options);                   // one sealed record per kind, fields as in §3

public sealed record PDeltaOptions(PDeltaMethod Method, double Tolerance, IReadOnlyList<CaseLoad> Loads);
```

One options record per case kind, no shared record with nullable fields (MASTER §3.1). Unknown E2K fields on an imported case are kept as pass-through text and reported (`../E2K_EXPORT.md`).

## 5. Form behaviour

New cases take ETABS defaults. The form shows a field only when its case type and earlier choices use it, and shows a field whose capability is missing disabled with its reason (`../UI_FORMS_SPEC.md` §6).

## 6. Verification

- Round trip: every case of the benchmark models and of a test file saved by ETABS 22 with one case of each type and every option changed from its default: import, export, import gives equal definitions, and ETABS opens the exported file with the same case data.
- Validation: a case cannot use the stiffness of a case that depends on it (cycle); a nonlinear case cannot continue from a linear one; a response-spectrum case needs a modal case.
