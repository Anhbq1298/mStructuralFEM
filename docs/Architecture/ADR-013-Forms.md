# ADR-013 Forms and the model lock

Status: accepted.

## Forms
Each form has its own view and view model in Desktop. FormRegistry lists every form, and the menus are built from it. A form is listed only when its command exists.

Two levels of shared base classes are allowed below DialogViewModelBase. They hold the draft, validation, units, selection and buttons. The frame load forms and the pier and spandrel forms add one small base each because they share most of their code. The property panels of the editor are forms of the same kind ([ADR-017](ADR-017-EditorViewModels.md)). Values of a form are DraftField objects, so a new field needs no new lifecycle code.

A field knows its stored values. Different values show as Mixed. Only edited fields reach a command. If the stored value of an edited field changes while the same objects are selected, the form drops that draft value and says so. One OK or Apply is one undo step.

Forms show values in display units. Commands receive SI. Absolute distances along frames are converted for each frame.

## Model lock
An interactive session sets LockAfterAnalysis. A finished analysis then blocks edits, undo and redo with MS1302 until Unlock. Unlock keeps the results. The next edit makes them stale. The session checks the lock when an edit starts and again when it commits, so an open form cannot pass it. The CLI and the API keep the old behaviour by default.

## Selection
SelectionService in Viewport holds the selected IDs. Click replaces the selection and Ctrl-click adds or removes one object. In Select mode, drag the left mouse button to the right for a solid box that selects only fully enclosed objects. Drag to the left for a dashed crossing box that also selects intersected objects. Hold Ctrl when starting the drag to add to the selection. Esc cancels the box. Shift-drag pans. Middle-drag or Alt-drag orbits in 3D and pans in plan. The wheel zooms. A plain window replaces the picked IDs without replacing the inspected row. A drag during drawing or a corner pick retains the navigation gesture.

Reset restores field storage before recomputing dependent units, rows and enabled state. Removed fields detach their edit handlers. The shared dialog summary and visibility use XAML bindings. A form without an input starts keyboard traversal at Help.

## Banned symbols
XAML that names project types makes WPF compile a temporary project. The existing Desktop exemption now covers that name, and the one file WPF generates is exempt.
