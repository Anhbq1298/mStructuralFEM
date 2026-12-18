# Platform 06 verification

These preview checks use synthetic data. See [ADR-008](../Architecture/ADR-008-CasesAndShells.md) for interpolation, load paths and constraint conventions. The [user guide](../UserManual/README.md#platform-06-preview) describes the case format and limitations.

## Reproduce

```powershell
dotnet build mStructural.sln -c Release
dotnet test mStructural.sln -c Release
dotnet test mStructural.sln -c Release --filter FullyQualifiedName~Phase6Checks --logger "console;verbosity=detailed"
./scripts/publish-preview.ps1 -Destination local/Phase6/Publish
```

Release build completed with zero warnings and errors. Verification passed 87/87, architecture passed 16/16. The case batch includes all four case types. The published example checks the six-mode spectrum direction count and service base FX = -1000 N and FZ = 35712 N within 1e-6 N absolute. The existing 24-mode spectrum example is retained. The editor checks property focus in both directions, invalid edits, undo, redo, case execution and the new wall behavior assignment. Repeat with MSTRUCT_CAPTURE ending in EditorShellLight.png and EditorShellDark.png.

## Analytical evidence

Absolute tolerance plus relative tolerance times expected magnitude applies to each row. For zero targets use absolute only. Table entries are rounded.

| Quantity | Expected | Actual | Absolute error | Relative error | abs | rel |
|---|---:|---:|---:|---:|---:|---:|
| Plate twice bending energy J | 20833333.33333334 | 20833333.33333349 | 1.57e-7 | 7.51e-15 | 1e-7 | 1e-9 |
| M11 N m/m | -20833333.33333334 | -20833333.33333334 | 0 | 0 | 1e-7 | 1e-9 |
| V13 N/m | 2083333.333333333 | 2083333.333333333 | 2.33e-10 | 1.12e-16 | 1e-7 | 1e-9 |
| F11 N/m | 6000000 | 6000000 | 0 | 0 | 1e-7 | 1e-9 |
| Diaphragm X m | 8.573333333333333e-5 | 8.573333333333333e-5 | 0 | 0 | 1e-14 | 1e-9 |
| Shift in squared frequency 1/s2 | 3.268883333333333 | 3.268883333345002 | 1.17e-11 | 3.57e-12 | 1e-7 | 1e-9 |
| One-way support FZ N | 30720 | 30720 | 0 | 0 | 1e-7 | 1e-9 |
| Two-way support FZ N | 36480 | 36480 | 0 | 0 | 1e-7 | 1e-9 |
| One-way fixed end M3 N m | -3200 | -3200 | 0 | 0 | 1e-7 | 1e-9 |
| One-way midspan M3 N m | 1600 | 1600 | 0 | 0 | 1e-7 | 1e-9 |
| Thin strip vs Kirchhoff m/N | 0.016 | 0.01598442289078902 | 1.56e-5 | 9.74e-4 | 0 | .001 |

MITC3 patch uses a unit-area right triangle, E = 30 GPa, nu = 0.2, t = 0.2 m. A quadratic transverse displacement x squared over two has unit curvature and zero shear. The bending target is Et cubed / (12(1 - nu squared)). Constant transverse strains 0.001 and -0.002 give shear with 5Gt/6. Rigid tilt imbalance is bounded by 1e-6 absolute. Element symmetry is exact.

A unit-wide, unit-long cantilever strip with tied cross sections and a unit end load has cylindrical compliance 1/(3D) + 6/(5Gt). Relative error must reduce by a factor below 0.26 per refinement and finish below 0.001. These are strip tests, not general thin-plate convergence guarantees.

| t m | Reference m/N | 2 cells | 4 cells | 8 cells | 16 cells | 16-cell actual m/N |
|---|---:|---:|---:|---:|---:|---:|
| 0.2 | 1.648e-8 | .060680 | .015170 | .0037925 | .00094812 | 1.6464375e-8 |
| 0.002 | .016000048 | .062500 | .015625 | .0039062 | .00097657 | .01598442289 |

The two-column diaphragm shares 1000 N horizontal force equally. Use 500 times the sum of fixed-guided bending and shear flexibility. Check torsion under an eccentric 400 N load. Verify mass orthogonality for all three expanded modes within 1e-10 absolute plus 1e-9 relative and identify the X mode by participation. The story approximation shifts its squared frequency by g/3. No iterative P-Delta algorithm was introduced.

The 4 by 2 m membrane weighs 19200 N. Supporting frames add 1440 N per metre. For one-way transfer, each 4 m beam receives 2400 N/m. Fixed-end and midspan moment targets are -qL squared / 12 and qL squared / 24. The four-edge preview halves this load on the long edges. Mass is checked independently against weight divided by g.

Signed base contributions -3 and +4 N give linear sum 1, envelope and optional-term range [-3,4], absolute bounds +/-7 and SRSS bounds +/-5. Missing references, cancelled batches and unsupported floor paths must fail. The v2 test adds a thick floor to the three-story fixture, restores its diaphragm and digest, executes a spectrum session and undoes the assignment. The new case types use a separate JSON input to preserve existing project bytes. Earlier public integer and flag overloads forward to typed requests for compatibility.

## Regression and file map

The packaged CLI reproduced the Phase 4.5 and 5 baseline v1 ThreeStory document, default linear and mass P-Delta result JSON for the same v2 input, and both browser comparison reports byte for byte. The largest browser discrepancy over these two six-mode checks was 2.7441e-7 N, 1.8131e-7 N m and 1.4407e-13 s. New behavior is covered by the synthetic tests above. Both published desktop theme checks exited successfully.

| File | Change |
|---|---|
| benchmarks/Models/Phase6.cases.json | Supply a five-case sample and service combination. |
| docs/Architecture/ADR-008-CasesAndShells.md | Record assumptions, transformations and energy. |
| docs/Architecture/INDEX.md | Link ADR-008. |
| docs/Conventions/ErrorCodes.md | Document MS1601 through MS1603. |
| docs/UserManual/README.md | Describe floor settings and case execution. |
| docs/Verification/INDEX.md | Link Phase 6 checks. |
| docs/Verification/Phase6.md | Record numerical evidence and scope. |
| docs/Verification/PhysicalV2.md | Update supported shell behavior. |
| scripts/publish-preview.ps1 | Package and verify the case example. |
| src/Analysis/AnalysisCases/IAnalysisCase.cs | Define typed requests and case implementations. |
| src/Analysis/AnalysisCases/BuildingAnalysis.cs | Assemble projected systems and consistent beam loads. |
| src/Analysis/AnalysisCases/CaseRegistry.cs | Resolve named cases and component bounds. |
| src/Analysis/AnalysisCases/DiaphragmMap.cs | Reduce and expand sparse kinematic constraints. |
| src/Analysis/AnalysisCases/Recovery.cs | Include line loads in cuts. |
| src/Analysis/AnalysisCases/Spectrum.cs | Allow cancellation during spectrum recovery. |
| src/Analysis/Elements/IElementFormulation.cs | Register thick triangles. |
| src/Analysis/Elements/Mitc3.cs | Integrate plate energy and recover forces. |
| src/Analytical/Meshing/Meshing.cs | Derive thick panels, loads and rigid groups. |
| src/Results/Recovery/Building/BuildingResult.cs | Retain spectrum peaks on studies. |
| src/Application/Commands/ModelCommand.cs | Apply shell behavior without mutating shared sections. |
| src/Infrastructure/Interop/NativeBuilding.cs | Block lossy v1 saves. |
| src/Application/Queries/BuildingStudy.cs | Route studies through typed cases. |
| src/Application/Session/Session.cs | Execute cases with revision checks. |
| src/Domain/Model/Analytical/Building.cs | Carry derived constraints and floor effects. |
| src/Domain/Model/Objects/Areas/FloorRules.cs | Validate support paths and diaphragm membership. |
| src/Domain/Model/PhysicalModel.cs | Add optional point and floor group names. |
| src/Domain/Model/PhysicalValidation.cs | Validate the extended model. |
| src/App/Cli/Program.cs | Run typed studies and JSON batches. |
| src/Presentation/Desktop/PhysicalEditor.xaml.cs | Dispatch selected cases. |
| src/Presentation/Desktop/ViewModels/PropertiesViewModel.cs | Edit shell behavior and floor groups. |
| src/Presentation/Desktop/Shell.Actions.cs | Dispatch building studies through the factory. |
| src/Presentation/Desktop/UiTestHarness.cs | Exercise shell assignment and capture both themes. |
| tasks.json | Track Platform 06 independently of legacy milestones. |
| tests/Verification/Phase6Checks.cs | Verify analytical examples, errors and persistence. |
| tests/Verification/PhysicalChecks.cs | Check thick acceptance and layered rejection. |
| tests/Verification/SessionChecks.cs | Adapt the delayed solver test double. |
