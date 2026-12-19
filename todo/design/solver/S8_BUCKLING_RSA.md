# S8. Buckling and response spectrum analysis

Status: proposal, 19 Dec 2026. Part of the solver folder ([README.md](README.md)). References to the CSI Analysis Reference Manual (CSI ARM) and the ETABS user manual name the chapter; the phase that implements this file checks each cited behaviour against the current manual and against ETABS on a small model before coding.

## 1. References

CSI ARM, chapters *Linear Buckling Analysis* and *Response-Spectrum Analysis*. E2K keywords seen in ETABS 22 files: `LOADCASE … TYPE "Response Spectrum"`, `MODALCASE`, `ACCEL "U1" FUNC "…" SF …`, `MODALDAMPTYPE`, `CONSTDAMP`, `ECCENRATIOTYPICAL`; spectrum functions under `$ FUNCTIONS` ([LOAD_CASE_OPTIONS.md](LOAD_CASE_OPTIONS.md) §3.4–3.5).

## 2. Linear buckling (CSI ARM, chapter *Linear Buckling Analysis*)

`(K + λ·K_G) φ = 0` with K_G from the case's load patterns and scale factors; number of modes and tolerance as fields; stiffness unstressed or from a nonlinear case ([S6_STIFFNESS_FROM.md](S6_STIFFNESS_FROM.md)). Shift-invert solver and Sturm check shared with [S4_MODAL.md](S4_MODAL.md). A buckling factor below 1 is reported as such, never hidden.

## 3. Response spectrum (CSI ARM, chapter *Response-Spectrum Analysis*)

- Spectrum functions: EN 1998-1 elastic and design spectra with the National Annex as a parameter (D7), and user-defined tables.
- Load case: modal case used, U1/U2/U3 functions with scale factors, modal combination CQC (default), SRSS, absolute; directional combination SRSS, CQC3 or absolute with the 100/30 option; modal damping; diaphragm eccentricity ratio for accidental torsion as in ETABS. CQC and SRSS, and SRSS and 100/30, come first; the other combinations are shown disabled until verified.
- Results are positive envelopes; signed results are reconstructed from the dominant mode and labelled so.

## 4. Verification

| Check | Pass |
|---|---|
| Euler column and portal frame buckling factors | Closed form within 1 % |
| SDOF and 2-DOF RSA | Hand calculation, exact |
| 3-story frame RSA base shear and drifts | ETABS within 1 % |
