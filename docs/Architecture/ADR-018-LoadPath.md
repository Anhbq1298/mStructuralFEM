# ADR-018 From assigned loads to the solver

Status: accepted. Covers review point TD-06 and decisions D4, D8 and D9 of the master plan.

## Context
The model stored every load of MP-P5, but only self-weight and joint forces were analysed. Floor weight went to beams through a rule in Domain that knew one uniform line load per beam.

## Decision
- `LoadCompiler` turns the loads of each pattern into three lists: nodal loads, loads along frame elements, and movements of supports. Elements stay free of patterns and physical objects. Nothing is written back to the model.
- **Frames.** A load along an element keeps its place and shape. `FrameSpan` finds the end forces with fixed nodes from the complementary energy of the same sections, rigid zones, springs and releases as the stiffness. A full release is a condition, not a small stiffness. The load acts on the line between the joints, so an insertion point makes it eccentric.
- **Shells.** Each node takes the load under its shape function. Local directions follow the local axes of the area. Shell forces are reported in turned axes as well.
- **Membrane floors.** The vertical load goes to beams first and then to walls along the edges. One-way strips follow local axis 1 and work for any convex outline. Two-way uses the nearest edge of a rectangle. Direct puts the load on the corners. A section without a choice keeps the older rule: equal shares for the pairs of opposite edges that have supports. Horizontal load goes to the corners.
- **Edges without support.** An edge inside a deck hands its load to the joints at its ends, and the mesh report says so. The same holds for less than 2% of the load of a floor, which comes from edges that run nearly along the span. A span direction within 0.6 degrees of an edge follows the edge, because files store whole degrees. Any other edge stops the run with MS1205.
- **Diaphragms.** A force at the mass centre, the geometric centre or a point is shared by the mass of every joint and mesh node of the floor. The moment is taken about the mass centre. No mass, or a moment with all mass at one point, stops the run with MS1601. Parts that act on a support are listed in the mesh report.
- **Movements** need a restraint in the same direction. Mesh nodes on a supported edge move on a straight line between its joints.
- **Mass source.** The downward loads of its patterns add lateral mass before diaphragm loads are shared.
- **Frame weight** acts along the frame. The nodal weights stay as they were, and the assembler adds the difference between fixed ends and simple spans. This changes joint rotations and member moments of models with physical objects. Total weight and mass stay the same. Version 1 files and prepared models keep their weight at the joints, so their outputs do not change.
- **Joint springs** are ground elements. Their forces count as reactions. **Added joint mass** acts in all six directions of the modes. It has no weight, so it adds nothing to story P-Delta or to the shares of diaphragm loads. The reference point of a rigid floor follows the total mass, separately along X and Y, which keeps the mass matrix diagonal.
- `FloorRules` now only finds rigid floors. A membrane floor without beams can be saved and stops at the analysis.

## Evidence
`AppliedLoadChecks` compares reactions with resultants that a separate Gauss integration finds from the objects, to 1e-9 relative for force and 1e-8 for moment. It covers direct and meshed models, eccentric and turned beams, walls as supports, skew floors and both diaphragm types. One element with springs, releases, offsets and eccentric insertion moves its ends as a chain of four elements does, to 1e-9. Closed forms cover point, triangular and uniform loads, propped and settled beams, beams under their own weight, sprung and vibrating cantilevers.

One private building model saved by ETABS 22.7 compiled and solved with 13163 nodes. Compiled and assigned vertical loads agree within 0.1 kN of 162122 kN. Its semi-rigid diaphragms were set to rigid for that run. The results were not compared with ETABS.

The outputs of `scripts/regression.ps1` did not change.

## Limits
- Frame stations are 9 for a loaded element unless the user sets them. Each point load adds two.
- A semi-rigid diaphragm on a membrane floor has no stiffness to use, because membrane floors are not meshed. It is rejected.
- Loads between the joints of a truss member are rejected.
- Story P-Delta takes its weight from mass and refuses assigned vertical loads.
