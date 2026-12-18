# ADR-007 Frame and shell preview

Accepted for Platform 05. AnalysisCases selects a registered formulation for each element. Elements uses only small local matrices. Results owns immutable object and station data. Preserve existing nodal actions and default CLI output.

At each node order translations and rotations along local 1, 2, 3. Map joint displacement to the centroid at the clear face by u + rotation cross arm. Transform forces back by virtual work. Positive rotation for bending in direction 2 is R3, for direction 3 it is negative R2. Basic deformations are the two end rotations relative to the chord. Integrate squared linear moment divided by EI and squared shear divided by GA over the flexible length for twice the complementary energy. Add squared end forces divided by positive spring stiffness. Enforce zero released actions by restricting the force basis before inversion. Reject unconstrained internal rigid motions. Axial and torsion use full joint length. No artificial restraints.

Use the joint line as the insertion line. Viewed in local section coordinates with +2 up and +3 right, points 1?9 run left to right from bottom row to top row. Points 10 and 11 are centroid and shear center, coincident for rectangles. General sections lack outline and shear-center data. End offsets locate clear faces, their rigid fraction excludes bending and shear deformation. Gravity and mass remain lumped at joints.

Report positive cut forces at equally spaced clear-span stations in metres from object I, including faces. Preserve both sides at mesh breaks. Shell resultants use the reporting axes at the triangle centroid. DKT transverse shear is an equilibrium estimate from moment gradients. Membranes have no plate contribution. All outputs are preview.
