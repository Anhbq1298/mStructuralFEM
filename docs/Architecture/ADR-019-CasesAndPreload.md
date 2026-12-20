# ADR-019 Case runs and stiffness under load

Status: accepted. Covers parts of MP-P9 and MP-P10.

## Context
The editor ran one linear static case at a time. Combinations were only data. Files from ETABS commonly use the iterative P-Delta preset for every case, so hardly any of their cases could run.

## Decision
- `CaseRunner` runs the cases of a model in one call. The solver assembles once and shares one factor. A case it cannot run is listed with the reason.
- `AnalysisRun` holds the case results. Combinations are worked out when they are read, so nothing is stored twice. Any list of values that is linear in the response can be combined, and drifts are combined as drifts, not found from combined displacements. A negative factor swaps the ends of a range.
- `IGeometricElement` is an extra element contract. An element says which force it holds and how that force changes its stiffness. Frames use cubic bending with rigid ends, trusses act as strings, and shells use their mean membrane force on all three displacements.
- A frame plane with a release, a spring or a shear release keeps the effect of its chord only. Effects of the bow inside a member need joints along it.
- `PreloadProcedure` solves the preload, updates axial forces and stiffness, and stops when the relative change of the forces is below the tolerance of the preset. It gives up after 30 iterations. A pivot that is not positive means that the preload exceeds a buckling load, and the run stops with MS1603. Cases that use the preset share the one factor found.
- Frame moments between the ends include the axial force of the preload times the movement of the section.
- The P-Delta method based on mass stays as the separate story approximation.

## Evidence
`PreloadChecks`: a cantilever column of eight elements follows the beam-column formula to 1e-4 for tip movement and 3e-4 for moments, at 20% and 80% of the Euler load, and its period follows the same stiffness. The factor fails between 99.5% and 100.5% of the Euler load. Quad and triangle strips follow the same curve within 2%. The frame matrix equals a numerical work integral. A portal balances on its moved shape to 1e-6. `CaseRunChecks` compares combinations with hand sums and one run with separate runs.

One private building model saved by ETABS 22.7 ran all of its 32 cases and 111 combinations with 13163 nodes. Its semi-rigid diaphragms were set to rigid for that run. The results were not compared with ETABS.

## Limits
- No comparison with ETABS of any P-Delta result. ETABS may treat shells, releases and convergence in another way.
- An unstable preload stops the whole run, also for cases that do not use it.
- Response spectrum, buckling, nonlinear and Ritz cases, and stiffness from the end of another case, do not run.
