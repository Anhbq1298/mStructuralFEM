# S2. Element stiffness and assembly

Status: proposal, 19 Dec 2026. Part of the solver folder ([README.md](README.md)). References to the CSI Analysis Reference Manual (CSI ARM) and the ETABS user manual name the chapter; the phase that implements this file checks each cited behaviour against the current manual and against ETABS on a small model before coding.

## 1. References

- CSI ARM, chapters *The Frame Element*, *The Shell Element*, *The Link/Support Element—Basic*, and *Joints and Degrees of Freedom* (joint springs and mass).
- D10 formulation: Bathe and Dvorkin (1986) for MITC4; Taylor, Beresford and Wilson (1976) for the QM6-type incompatible membrane.
- Chapters are cited by title; the agent checks section numbers against the CSI ARM of the ETABS version the importer reads (ETABS 22 today) before quoting them, and describes the method in its own words (MASTER rule 15).

## 2. Scope

Element stiffness formulation and global assembly. Elements implement `IElement` (`../../MASTER_PROMPT.md` §5.1); this file owns how their matrices are formed and assembled.

## 3. Frame element

Following CSI ARM, chapter *The Frame Element*:

- 3D beam-column with axial, two shears (shear deformation from the section's shear areas, Timoshenko), two bending moments and torsion; local axes 1-2-3 and the default orientation rules for vertical and non-vertical members as in CSI.
- **End releases and partial fixity:** released DOFs removed by static condensation of the 12×12 matrix; partial fixity as a spring at the end, condensed the same way. A release set that leaves the member unstable on its own (for example axial at both ends) is a model check finding, not a silent drop of the member.
- **End offsets and rigid zones:** clear length from end offsets; rigid-zone factor applies to the offset length; offsets modelled as rigid transforms at scatter time, never as stiff elements.
- **Insertion point and cardinal points:** the 11 CSI cardinal points plus user offsets, applied as rigid transforms; "do not transform stiffness for offsets from centroid" as an option like ETABS.
- **Property modifiers:** A, As2, As3, J, I22, I33, mass and weight, applied to the section stiffness before assembly.
- **Automatic subdivision:** from the compiler (`../MESHING.md`); results recovered per physical object.

## 4. Shell element

Quad4Shell, D10 (MITC4 bending and transverse shear, QM6-type membrane), with T3/DKT/MITC3 for triangles. Shell types as in CSI ARM, chapter *The Shell Element*: membrane, plate, shell-thin, shell-thick, layered later. Property modifiers f11, f22, f12, m11, m22, m12, v13, v23, mass and weight. Membrane-section areas are not meshed (`../MESHING.md` §3.5.2).

## 5. Truss and existing elements

- Truss: axial only, 2 × 3 DOFs; the D1 merge brings the truss solver onto this path.
- T3 membrane, DKT and MITC3 stay until Quad4Shell passes its gate, then remain for triangles.

## 6. Links and springs

Linear link properties (U1, U2, U3, R1, R2, R3 stiffness and damping), joint springs and line/area springs. Nonlinear link behaviour is later (P12).

## 7. Mass

Lumped (diagonal) mass from element self-mass with the mass modifiers, assigned joint mass and the mass source ([S4_MODAL.md](S4_MODAL.md)). Consistent mass is a later option behind `MassOptions`.

## 8. Diaphragms and constraints

Applied through the DofMap transforms in [S1_DOF.md](S1_DOF.md), never as penalty stiffness.

## 9. Assembly

- Elements write into thread-local triplet buffers `(row, col, value, elementId)`, upper triangle only.
- Merge: sort by `(row, col, elementId)` and sum in that order. Summing in a fixed order keeps the matrix bit-identical between runs and thread counts, which the regression gate needs.
- Storage: `SparseMatrix` is symmetric, upper triangle stored row-wise (CSR), zero-based, sorted columns. That is the layout PARDISO takes. Row i of the upper triangle holds K_ij for j ≥ i, which equals column i of the lower triangle by symmetry; the managed left-looking LDLᵀ reads it that way (today's `OrderedFactor` already takes upper rows and builds its lower lists from them), so neither backend converts. A test factors the same matrix through both and compares.
- Checks after assembly: no NaN or infinity, every stored diagonal entry finite, symmetry by construction.



## 10. Verification

| Check | Pass |
|---|---|
| Element patch and rigid-body tests for every kind (6 rigid-body modes for frame and shell, 3 translations for truss; invariance under rotation of axes; a condensed release stays positive semidefinite) | Exact |
| Cantilever, fixed-fixed, propped beam, with and without shear deformation | Closed form, relative 1e-9 |
| Releases and partial fixity: pinned-pinned and spring-ended beams | Closed form |
| End offsets and rigid zones, cardinal points | Same portal in ETABS through E2K: joint displacements relative 1e-6 |
| Shell benchmarks | `../MESHING.md` §7 (MacNeal-Harder, Scordelis-Lo) |
| Determinism | Bit-identical K with 1 and 8 threads |
| Mass | Same E2K in ETABS: total mass and self-weight per story equal to 1e-6 relative |
