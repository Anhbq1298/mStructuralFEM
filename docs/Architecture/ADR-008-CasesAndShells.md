# ADR-008 Cases, MITC3 and floor constraints

Platform 06 preview. Keep case execution in AnalysisCases. Use immutable case specifications and sparse assembly. Combine results component by component on one model. Keep the old solve signature only as a compatibility adapter.

## Thick triangle

At each corner use UX UY UZ RX RY RZ. In a local orthonormal edge basis use w along the normal and slopes q = (-Ry, Rx). Curvature is the symmetric gradient of q with engineering twist. Positive top tension corresponds to negative curvature. Interpolate covariant shear from three oriented edge samples wj - wi - edge dot (qi + qj)/2 using Ni grad Nj - Nj grad Ni. This is the edge integral of grad w - q. It vanishes for a quadratic deflection with matching slopes. Integrate shear energy at three degree-two points with 5/6 Gt, bending with Et cubed / (12(1 - nu squared)), and membrane with the T3 kernel. No drilling stiffness. Transform centroid resultants to reporting axes. No assumption of universal thin-mesh convergence.

## Diaphragm

Apply u = T a before assembly, using UX = X - dy R, UY = Y + dx R and RZ = R. Distances are from the lateral mass centroid. This makes the reduced mass diagonal, including polar inertia. Assemble T transpose K T and project loads, drift rows and residuals by the same mapping. Expand displacements and modes before recovery. Constraint forces are internal. Reject overlapping, restrained or noncoplanar groups and incompatible prepared corrections.

## Gravity transfer

For a rectangular membrane, transfer uniform gravity to an opposing pair of straight perimeter beams, or split equally between both pairs when all four edges are supported. Use consistent transverse uniform beam loads and fixed-end recovery. Keep mass independent. Reject missing pairs and unsupported releases or eccentricities. No correction to prepared imports.
