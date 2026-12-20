# ADR-015 One model and one solver path

Status: accepted. Completes owner decision D1 of the master plan.

## Context
The first desktop edited small trusses with its own types, file, history, solver and window. Buildings came later on a second path. A truss is only a structure whose members carry axial force, so both paths answered the same question twice.

## Decision
- There is one document (`PhysicalModel`), one command history, one compiler, one analytical model (`Building`) and one solver (`BuildingAnalysis`). `Structure`, `TrussEdit`, `Workspace`, `ISolver`, `Truss` and the truss window are removed.
- Axial-only behavior is a property of the frame section (`FrameSection.Behavior`). The member stays a `FrameObject`, so drawing, groups, loads, files and results apply to it without special cases. Roles such as brace are unrelated.
- The solver coordinates three parts: `Assembly` forms and assembles elements, `Procedures` solve, `Recovery` reports forces. None of them names an element type.
- `IElement` states nodes, degrees of freedom and stiffness. Weight, floor line loads, frame results and shell results are separate interfaces. An element implements only what it supports.
- `ElementCatalog` makes elements from record types. `ElementCatalogChecks` adds a spring to ground in the tests without any change in the solver. An unknown record gives MS1605.
- Joints that meet only bars get no rotational equations. This follows from the element types, not from the size of a stiffness, so a mechanism still fails.
- Old `.mstruct` files open through `TrussFile`. They cannot be written any more. Bars become sections without weight, and the loads go to the gravity pattern `LOAD`.
- Joint forces are compiled per load pattern. Gravity runs use the gravity pattern. Linear static cases of the model run by name.

## Shallow inheritance
Composition stays the rule in the domain. A shallow base type is allowed where the subtypes share a real contract and data, such as `FrameSection` with `RectangleSection` and `GeneralSection`. A base type that only saves typing is not a reason.

## Evidence
`Pyramid.json` was recorded again. Displacements and bar forces are the same to the last digit. Reactions changed by at most 7.3e-12 N and now equal 30000 N and 20000 N exactly. The other seven outputs are byte-identical.

## Limits
- A bar takes no releases, offsets or insertion point, and cannot carry the line load of a floor. These are rejected.
- Only self-weight and joint forces are analysed. Other assigned loads stop the run with MS1203.
- Story P-Delta takes its weight from mass, so it refuses vertical joint forces.
- Mesh lines do not divide a bar.
- The truss window had autosave and crash recovery. The editor has its own since [ADR-017](ADR-017-EditorViewModels.md).
- ETABS text has no confirmed axial-only property. Bars are written as frames with released end moments and torsion.
