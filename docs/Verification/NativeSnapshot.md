# Native snapshot verification

NativeBuilding stores versioned JSON in m, N and kg. Structural objects, finite elements, resolved nodal data, numbering, source provenance and a SHA-256 checksum travel together. Results live in separate files. Treat prepared projects as read-only. Altering geometry without regenerating the mesh, restraints, forces and mass invalidates the study.

## Direct small-model route
```powershell
New-Item -ItemType Directory -Force local | Out-Null
dotnet run --project src/mStructural.Cli -c Release -- --convert benchmarks/Models/ThreeStory.e2k local/example.mstructural
dotnet run --project src/mStructural.Cli -c Release -- local/example.mstructural local/example.json
```

## Reference preparation
Only work with authorized local copies. The following optional migration commands assume the archived reference environment is present. They are excluded from build and runtime. ExportInputs.py observes reference preprocessing before the linear solve and exports the 2 m mesh, story-nearest masses, resolved gravity loads, DOF masks and an ordering from the sparsity graph. It excludes computed response and element matrices. This adapter depends on a particular archived solver implementation. It cannot establish independent meshing or load routing correctness.

```powershell
New-Item -ItemType Directory -Force local | Out-Null
archive/development/.venv/Scripts/python.exe -B archive/verification/ExportInputs.py
dotnet run --project src/mStructural.Cli -c Release -- --convert 'archive/development/examples/TTS_NSS.$et' local/TTS_NSS.mstructural archive/verification/local/preparation.json
```

Conversion verifies the source hash, links each physical assignment to original joints and mesh elements and reads material properties, sections and modifiers directly from the source. Unused records are retained for traceability. Stiffness assumes rectangular frames, the supported I-end moment releases, uniform in-plane and bending modifiers, no offsets or MPC and thin DKT or membrane behavior. The resolved gravity vector and mass projection replace individual pattern generation. Source records for other procedures, including iterative P-Delta, do not activate them.

## Native runs and comparison
```powershell
dist/NativePreview/Cli/mStructural.Cli.exe local/TTS_NSS.mstructural local/linear.json --modes 3
dist/NativePreview/Cli/mStructural.Cli.exe local/TTS_NSS.mstructural local/mass.json --modes 3 --mass
Push-Location archive/verification/local
try { dotnet run -c Release --project ../Reference } finally { Pop-Location }
archive/development/.venv/Scripts/python.exe -B archive/verification/CompareNative.py
```

The last two reference operations are optional. Comparison uses the archived off and mass baselines in .venv/parity/browser and .venv/parity/native (Python), plus the archived C# runner. It verifies provenance, support positions, gravity, mass, and mode correspondence. Validation.md and Reactions.csv in local/ contain signed details. The harness exits nonzero for any discrepancy. The full-model run has two unresolved near-zero linear base MZ comparisons with Python and the browser. Their values and C#'s cannot all lie within the existing tolerance of a single value. Preserve those failures. Other load combinations, nonlinear iteration, spectrum and design validation remain outside this check.
