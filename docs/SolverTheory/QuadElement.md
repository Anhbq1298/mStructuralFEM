# Four-node shell

`Quad4Shell` has six degrees of freedom per node with bending, or three for a membrane.

**Membrane.** Bilinear displacements with incompatible modes that are removed inside the element. The extra modes use the Jacobian at the centre, so skewed elements still hold constant strain exactly. A rectangle represents pure in-plane bending exactly.

**Bending and shear.** Rotations and deflection are bilinear. Transverse shear is taken at the middle of each side and interpolated, which avoids shear locking in thin plates. A shear factor of 5/6 applies.

**Drilling.** With `Drilling` on, a penalty ties the rotation about the normal to the in-plane rotation of the surface. Its factor is G·t.

**Warped shape.** The element works on its mean plane. Rigid arms connect that plane to the real corners, so rigid motion makes no force.

**Forces.** Forces and moments per metre are reported at the centre in local axes.

**Loads and mass.** Both are lumped with the area under the shape function of each corner. Total force and first moment are kept.

Checks are listed in [the mesh evidence](../Verification/Meshing.md).
