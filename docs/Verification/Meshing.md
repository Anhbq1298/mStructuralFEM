# Mesh, quad element and reordered factor

All results are preview results. Run `dotnet test mStructural.sln -c Release`. Models are synthetic.

## Element, `QuadChecks`
Reference values for the beam, ring, twisted beam, roof and hemisphere come from MacNeal and Harder (1985).

| Problem | Expected | Accepted ratio or error |
|---|---|---|
| Rigid motion, also warped | No force | 1e-12 of the largest stiffness |
| Patch of skewed quads, constant strain | Closed form | 1e-9 absolute |
| Patch of skewed quads, constant curvature | Closed form | 1e-12 absolute in moment |
| Wall in pure bending, one element deep | Beam theory | 1e-9 relative |
| Slender beam, axial | 3e-5 | 0.985 to 1.005 |
| Slender beam, out of plane | 0.4321 | 0.95 to 1.02 |
| Slender beam, in plane | 0.1081 | 0.985 to 1.02 for rectangles, 0.6 to 1.02 for parallelograms |
| Quarter ring | 0.08734 and 0.5022 | 0.85 to 1.03 |
| Twisted beam, thick and thin | 0.005424, 0.001754, 0.005256, 0.001294 | 0.97 to 1.03 |
| Scordelis-Lo roof, 16 x 16 | 0.3024 | 0.98 to 1.02 |
| Pinched hemisphere, 16 x 16 | 0.094 | 0.95 to 1.02 |
| Square plate, supported and clamped | Series solution | 1% at 8 x 8 on a quarter |

The wide band for parallelograms is a known weakness of this element at a side ratio of 5.

## Mesh, `MeshChecks`
The checks cover shared nodes, area, shape, openings, rigid floors, wall deflection in turned positions, plate deflection, frame results before and after division, modes and rejected input.

A separate trial, not part of the test suite, meshed 400 random floors without a failure. About 10% of their elements missed the shape target.

## Factor, `FactorChecks`
The checks compare the reordered factor with an exact eigenvector, with the natural-order factor and with itself on several threads. They also cover singular systems and terms that cancel to zero.

## Not checked
No comparison with gmsh or ETABS has been run.
