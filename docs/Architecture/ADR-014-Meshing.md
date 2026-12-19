# ADR-014 Automatic mesh, quad shell element and reordered factor

Status: accepted as implemented. Two points marked "For the owner" depart from the master plan and need a decision.

## Mesh
`Definitions.Mesh` turns the automatic mesh on for the whole model and needs a version 3 file. Without it, every model is compiled exactly as before.

- Points come first, then edges, then regions. A shared edge is divided once, so neighbours always share nodes. No edge constraints are used.
- Beams, columns, walls and openings add lines to the shells they touch. A floor or wall is cut along these lines when that gives good four-sided regions. Other regions use the general mesher, which makes only four-sided elements and then improves their shape.
- The result is deterministic. Physical objects own their elements.
- Points closer than 0.1 mm to a line lie on it. Two joints closer than that are rejected with MS1205.
- The shape target is corner angles from 45 to 135 degrees, a side ratio of at most 3 and a corner Jacobian of at least 0.5. Elements outside the target are counted in the mesh report. A folded element stops the mesh.

## Rules for nodes the mesh adds
- A node on a shell edge takes only the restraints that both end joints share.
- A node on a floor with a rigid diaphragm joins it.
- A membrane floor is not meshed. Its weight goes to the beams and its mass to its corners.
- End releases and offsets stay with the first and last part of a divided frame. User output stations are lost on divided frames.

## Element
`Quad4Shell` uses assumed transverse shear strains (MITC4) for thin and thick bending and incompatible modes for in-plane bending. Warped quads use rigid arms to a mean plane.

**For the owner, D10.** The plan wants drilling stiffness only where a frame end connects. The element instead ties the drilling rotation to the in-plane rotation of the surface in every bending quad. Without the tie, the twisted beam benchmark fails, and nodes that are not coplanar can lose stiffness. The tie makes no force in a rigid motion or a constant strain state.

## Solver
**For the owner, D2.** The plan names PARDISO as the production solver. Models with quads currently use `FrontalFactor`, a managed LDLᵀ in minimum degree order. It needs no native package. One private model with 153,036 equations solved in about 4 s on the development computer. PARDISO remains open in P8. Models without quads keep the existing natural-order factor, so their results do not change.

The pivot rule of [ADR-003](ADR-003-SparseStorage.md) is unchanged. Nothing is stabilized.

## Limits
One size for the whole model. No settings per object, no refinement near columns, no equal-displacement constraints and no comparison with gmsh or ETABS. In 400 random floors, about 10% of the elements missed the shape target. The worst ones were where columns or beams almost touch.
