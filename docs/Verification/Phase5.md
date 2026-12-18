# Platform 05 verification

Preview results for synthetic examples. Run `dotnet build mStructural.sln -c Release` and `dotnet test mStructural.sln -c Release`. For the detailed table run `dotnet test mStructural.sln -c Release --filter FullyQualifiedName~AssignmentChecks --logger "console;verbosity=detailed"`.

## Independent checks

The 4 m cantilever uses E = 30 GPa, Poisson ratio 0.2, a 0.2 by 0.4 m rectangle and weight density 24000 N/m3. Lump half the weight at each joint. For offsets 0.5 and 0.25 m and rigid factor r, integrate the squared unit-load moment between x = 0.5r and 4 - 0.25r. Add flexible length divided by shear rigidity and 3.5 squared divided by the 20 MN m/rad spring. Multiply by -3840 N. Section moment equals -3840(4 - x). The axial case combines EA/L with 100 and 200 MN/m springs in series. Bottom left insertion shifts the vertical load 0.1 m across the width.

For a 0.1 m plate on the unit right triangle impose w = x cubed minus y cubed with matching rotations. The normal slope is linear along each edge. At the centroid the two second derivatives are 2 and -2. With D = Et cubed / (12(1 - nu squared)), M11 = -1.6D and V13 = -6D. The rotated membrane patch has uniaxial strain 0.001 with free Poisson contraction and engineering shear 0.001.

Accept absolute error up to abs + rel times expected magnitude. Relative error is undefined for zero. The rigid-spin force residual uses 1e-6 absolute and zero relative. Release rows and symmetry are checked exactly.

| Quantity | Expected | Actual | Absolute error | Relative error | abs | rel |
|---|---:|---:|---:|---:|---:|---:|
| Axial N/m | 60000000 | 60000000 | 0 | 0 | 1e-8 | 1e-10 |
| Tip m, r=0 | -0.004930432 | -0.0049304319999999993 | 8.67e-19 | 1.76e-16 | 1e-13 | 1e-10 |
| Tip m, r=0.5 | -0.004478000875 | -0.004478000874999998 | 2.60e-18 | 5.81e-16 | 1e-13 | 1e-10 |
| Tip m, r=1 | -0.004081351 | -0.0040813510000000022 | 2.60e-18 | 6.38e-16 | 1e-13 | 1e-10 |
| Support N, r=1 | 7680 | 7680 | 0 | 0 | 1e-8 | 1e-10 |
| Face M3 N m, r=1 | -13440 | -13440.000000000011 | 1.09e-11 | 8.12e-16 | 1e-8 | 1e-10 |
| T N m | -384 | -384.00000000000023 | 2.27e-13 | 5.92e-16 | 1e-8 | 1e-10 |
| F11 N/m | 3000000 | 3000000 | 0 | 0 | 1e-8 | 1e-10 |
| F22 N/m | 0 | 0 | 0 | n/a | 1e-8 | 1e-10 |
| M11 N m/m | -4166666.6666666674 | -4166666.6666666665 | 9.31e-10 | 2.24e-16 | 1e-8 | 1e-10 |
| V13 N/m | -15625000.000000002 | -15624999.999999996 | 5.59e-9 | 3.58e-16 | 1e-8 | 1e-10 |

## Regression and workflow

75 verification and 16 architecture tests passed on Windows. All 12 release rows, unstable release diagnostics, split object with reversed segment, undo, v2 reload, registry routing and both editor themes were exercised. Keyboard traversal between I33 and Apply passed in both directions at the available DPI. The v1 ThreeStory document, default linear and mass P-Delta CLI outputs for the previous v2 file and two browser comparison reports matched the Phase 4.5 files byte for byte. This checks unchanged configurations. The new assignments are covered by synthetic analytical checks. No independent building-scale assignment benchmark or code validation is claimed.

## Changed files

| Path | Purpose |
|---|---|
| src/Domain/Model/Objects/Frames/FrameAssignments.cs | Define springs, releases, offsets, cardinal points and stations. |
| src/Domain/Model/PhysicalModel.cs | Store optional physical settings. |
| src/Domain/Model/Analytical/Building.cs | Carry settings into the analysis snapshot. |
| src/Domain/Model/PhysicalValidation.cs | Diagnose invalid assignments before edits. |
| src/Analytical/Meshing/Meshing.cs | Transfer settings to the derived frame. |
| src/Analysis/Elements/Elements.cs | Share section checks and torsion. |
| src/Analysis/Elements/AssignedFrame.cs | Assemble the local flexibility and rigid arms. |
| src/Analysis/Elements/IElementFormulation.cs | Register the three formulations. |
| src/Analysis/Elements/ThinShell.cs | Share DKT curvature rows and recover shell components. |
| src/Analysis/AnalysisCases/BuildingAnalysis.cs | Select plugins and publish results. |
| src/Analysis/AnalysisCases/Recovery.cs | Resolve object stations, cut signs and panel owners. |
| src/Results/Recovery/Building/BuildingResult.cs | Attach the store to the result. |
| src/Results/Recovery/ResultStore.cs | Define immutable rows. |
| src/Application/Commands/ModelCommand.cs | Implement assignments and preserve unrelated releases. |
| src/Application/Session/Session.cs | Register the new command. |
| src/Infrastructure/Interop/NativeBuilding.cs | Reject v2 settings in v1 snapshots. |
| src/Infrastructure/Interop/PhysicalMigration.cs | Prevent lossy v1 migration. |
| src/Design/DesignCodes/ElasticScreen.cs | Use face stresses for assigned frames. |
| src/App/Cli/Program.cs | Export named results on request. |
| src/Presentation/Desktop/ViewModels/PropertiesViewModel.cs | Bind typed frame fields. |
| src/Presentation/Desktop/PropertyEditor.cs | Explain fixity inputs. |
| src/Presentation/Desktop/PhysicalEditor.xaml | Name the scroll container. |
| src/Presentation/Desktop/PhysicalEditor.xaml.cs | Show each new form from the top. |
| src/Presentation/Desktop/UiTestHarness.cs | Exercise unstable and partial releases. |
| tests/Verification/AssignmentChecks.cs | Check analytical and integration examples. |
| docs/Architecture/ADR-007-ElementResults.md | Explain formulation choices. |
| docs/Architecture/INDEX.md | Link the new decision. |
| docs/Conventions/ErrorCodes.md | Describe assignment errors. |
| docs/Conventions/LocalAxes.md | Clarify the reporting basis. |
| docs/Conventions/SignConventions.md | Identify available components. |
| docs/UserManual/README.md | Explain input and export. |
| docs/Verification/INDEX.md | Link these checks. |
| docs/Verification/Phase5.md | Record evidence and changes. |
| tasks.json | Track Platform 05 separately from the older P5 milestone. |
