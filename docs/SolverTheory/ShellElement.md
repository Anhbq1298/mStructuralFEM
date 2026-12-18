# Thin DKT
Prepared triangles use a right-handed orthonormal basis on the element. Combine constant membrane strains with quadratic slope interpolation for the plate. At each edge midpoint use a cubic Hermite tangent derivative and the average normal slope. Integrate curvature energy with three area quadrature points, plane stress and thickness cubed divided by twelve. The element provides no drilling stiffness. Suppress plate response for membrane-only triangles.

NativeFiles tests rigid tilt and constant curvature. Full building regression shares mesh preparation. Thick shells, general anisotropic modifiers and mesh convergence remain open.
