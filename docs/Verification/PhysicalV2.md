# Physical .mstructural version 2 (preview)

## Using the native hosts

From the solution root, choose a new migration destination. Both version 1 and version 2 open in Building study and the CLI. The desktop building study is read-only.

```powershell
New-Item -ItemType Directory -Force local | Out-Null
dotnet run --project src/mStructural.Cli -c Release -- --convert-v2 benchmarks/Models/ThreeStory.e2k local/direct-v2.mstructural
dotnet run --project src/mStructural.Cli -c Release -- --convert benchmarks/Models/ThreeStory.e2k local/source-v1.mstructural
dotnet run --project src/mStructural.Cli -c Release -- --migrate local/source-v1.mstructural local/migrated-v2.mstructural
dotnet run --project src/mStructural.Cli -c Release -- local/migrated-v2.mstructural local/linear.json
dotnet run --project src/mStructural.Cli -c Release -- local/migrated-v2.mstructural local/mass.json --mass
```

The explicit --convert-v2 route preserves definition names in the supported N–mm text subset. The optional prepared manifest route consumes resolved input as before. --convert continues to write version 1. Migration verifies the original checksum, creates new object IDs once and refuses to overwrite either the source or an existing destination. Independent conversions generate distinct IDs. Subsequent saves retain the IDs. A version 1 model without material names uses synthetic names grouped by elastic properties. Unknown material kinds use Other. Unmapped elements become individual members. Review ambiguous geometry or conflicting section assignments before migrating.

## Document contract

The root has Version 2, Units m-N-kg, Model and Checksum. Checksum is the uppercase SHA-256 of the compact UTF-8 serialization of Model with the native physical serializer. It detects corruption and is not an authenticity signature. Reject unknown fields, unsupported discriminators and numeric enum values. In Model, Version identifies the document snapshot. Definitions stores typed materials, frame and shell sections, stories, gravity patterns and a lateral mass source. A section references a material ID. Physical objects have persistent ObjectId values, story IDs, labels unique per story, groups and source lines. Frames reference endpoint IDs and sections. Areas reference ordered point IDs and sections. Polymorphic sections and areas carry a $type discriminator. Use the API to write files.

- NativeBuilding.ReadPhysical and SavePhysical operate on immutable PhysicalModel records. ReadPhysical expects version 2.
- NativeBuilding.Read supports both versions and returns a solver snapshot. NativeBuilding.Save retains the v1 format. Do not export derived General or explicitly overridden frames through the v1 writer.
- PhysicalMigration.FromVersionOne and Meshing.Build are the conversion boundaries. Call Validate for definition and reference diagnostics. Build also checks imported topology binding and the resulting analytical model.

## Meshing and supported behavior

Each ordinary frame generates one element along I→J. Its role follows the shared vertical and horizontal rules unless overridden. Null is a design orientation only. It does not remove frame stiffness. Each ordinary horizontal floor or vertical wall requires three or four convex coplanar corners. The diagonal joins the first and third corners. Keep the input winding. Plane distance tolerance is 1e−9 m. The minimum accepted edge cross-product norm is greater than 1e−10 m². Adjacent ordered story elevations must agree with the upper story height to 1e−9 m. Story labels identify the owning level and do not constrain point Z.

A resolved or noncanonical source mesh retains ordered cells linked to physical IDs. Its binding is the physical digest computed with an empty Binding field. Edits require regeneration. Resolved AnalysisInput retains source records, numbering, nodal gravity, mass and declared corrections. These values are authoritative when present. Original load pattern names, material classifications and mass rules cannot always be recovered from v1. The default SW and element mass definitions describe the ordinary meshing path only.

For ordinary models the selected gravity pattern scales nodal self-weight. Element mass uses the specified mass density separately. Default mass density is weight density divided by 9.80665 m/s² on import. Equal shares of each element's weight and mass go to its nodes. The standard unit-weight case uses the existing solver path. Other densities or multipliers generate explicit load and mass arrays with the original six DOFs and zero diagonal correction.

General sections use an equal-area square as a calculation reference. Scale both inertias, the torsion constant and both shear areas by requested property divided by reference property before applying frame modifiers. The reference square has side √A, inertia A²/12, shear area 5A/6 and J = A²(1/3 − 0.21(1 − 1/12)) following the existing kernel. No physical corner stress can be recovered from that square. The rectangular stress screen rejects General sections.

Slab and deck kinds are metadata for uniform equivalent properties. Decks require membrane behavior. Thin shells use the existing DKT triangle. Unsupported thick and layered formulations, unresolved membrane floor gravity and unsupported mass-source modes return diagnostics. No automatic floor transfer, stabilization, rigid diaphragm or general polygon meshing is introduced.

## Verification

Run `dotnet test mStructural.sln -c Release`. PhysicalChecks covers stable IDs, role changes, bad references, definitions, cancellation, named direct import, migration, byte-stable round trip, checksum damage, split members, prepared input binding, floors and section stiffness.

The synthetic ThreeStory.e2k file produced 16 points, 24 frames, 3 physical walls and 6 triangles. All reaction components and six periods per case matched v1. Tests match modes by identical shapes. CLI output was byte-identical within each case for v1, migrated v2 and direct v2. Reaction allowance is 1e−6 SI absolute plus 1e−6 relative. Period allowance is zero absolute plus 1e−6 relative.

| Quantity | Expected v1 | Actual v2 | Relative error |
|---|---:|---:|---:|
| Linear base FZ (N) | 35712 | 35712 | 0 |
| Linear T1 (s) | 0.09511040974264603 | 0.09511040974264603 | 0 |
| Mass P-Delta T1 (s) | 0.09514903094485778 | 0.09514903094485778 | 0 |

Independent cantilever test uses L = 2 m, E = 30 GPa, G = 12.5 GPa, A = 0.04 m², As2 = 0.03 m², As3 = 0.025 m², I22 = 0.0001 m⁴, I33 = 0.0002 m⁴ and J = 0.00015 m⁴. Apply 1000, 250, 500 N along global XYZ and 300 N·m torsion. Compare FL/EA, F(L³/(3EI) + L/(GAs)) and TL/GJ. The separate density check uses 0.08 m³, 2000 kg/m³ and half of 24000 N/m³ self-weight.

| Quantity | Expected | Actual | Relative error | Absolute + relative tolerance |
|---|---:|---:|---:|---|
| UX (m) | 1.6666666666666667e−6 | 1.6666666666666662e−6 | 2.22e−16 | 1e−14 + 1e−10 × magnitude |
| UY (m) | 0.00022382222222222222 | 0.00022382222222222208 | 5.55e−16 | 1e−14 + 1e−10 × magnitude |
| UZ (m) | 0.0002248888888888889 | 0.00022488888888888876 | 5.55e−16 | 1e−14 + 1e−10 × magnitude |
| RX (rad) | 0.00032 | 0.00032 | 0 | 1e−14 + 1e−10 × magnitude |
| Mass (kg) | 160 | 160.00000000000003 | 2.22e−16 | 1e−10 + 1e−12 × magnitude |
| Weight (N) | 960 | 960.0000000000002 | 2.22e−16 | 1e−10 + 1e−12 × magnitude |

These results cover synthetic inputs only.
