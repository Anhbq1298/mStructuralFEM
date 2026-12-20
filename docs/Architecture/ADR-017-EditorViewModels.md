# ADR-017 ViewModels of the editor

Status: accepted. Covers review point TD-05.

## Context
PhysicalEditor held editing, files, drawing, selection, analysis and menus in eight partial files. Only a running window could test them. The property panel kept its values in a dictionary of strings and objects, beside the form framework of ADR-013.

## Decision
- The window lays out controls, builds menus, handles keys and draws. `LayerRules` forbids it to use commands, sessions, queries, results or file dialogs.
- Each ViewModel has one subject: `DocumentViewModel`, `ModelExplorerViewModel`, `SelectionViewModel`, `PropertiesViewModel`, `DrawingViewModel`, `AnalysisViewModel` and `FilesViewModel`. `OperationViewModel` runs one long operation at a time and holds the status line.
- `EditorViewModel` creates them and passes on a new model or selection. The desktop EditorFactory supplies the file adapter and study query per editor.
- A ViewModel names no view, also not inside a factory. Forms are put together in `FormRegistry` and `App`. `LayerRules` reads the compiled code of ViewModels, their base classes and lambdas.
- Rules for opening, saving, importing and exporting are in `ModelDocuments` in Application. `IModelStore` is its only way to a disk, and Infrastructure supplies `ModelStore`.
- A rule used by two screens has one owner. `ResultTables` chooses the reaction rows for the tables and for the results window. `StationFields` reads automatic or fixed output stations for the property panel and the Assign form. `AssignFrameLoadPoints` and `AssignFrameLoadProfile` place rows of loads for the forms and the API.
- The inspected object and the selected objects are separate. Delete acts on the selected ones and is enabled by them and by the lock. Undo and redo are off while the model is locked.
- A run whose results were dropped, because the model changed or another run began, says so and is not reported as complete.
- Property panels are forms of the framework: typed fields, units, validation, lock and messages are the same as in the dialogs. Only changed values become commands.
- Buttons, menu items and shortcuts share one command, so all of them are enabled together.
- `IEditorWindows` is the only way from a ViewModel to a window or file picker. Tests answer it without a window.
- MessageBox is gone. One small window asks about unsaved changes.

## Recovery
Every 30 seconds an editor with unsaved changes writes a copy to the local data folder of the user. An open lock file marks a copy in use. The system releases it when the program ends in any way. The next start lists the copies without an owner. A restored model is unsaved and gets its own copy before the old one is deleted. Saving or a normal close removes the copy.

`RecoveryWriter` runs one write at a time. Before it removes the copy it cancels earlier writes and waits for the running one, so a slow write cannot bring the copy back after a save or a close. A restored model replaces the old copy only when its own copy was written.

## Follow-up decisions

Passive refresh resolves the inspected row separately from the ordered picks, including an empty set. A new drawing may request an explicit pick. Analysis choices retain case keys across renames. A removed choice disables Run. The results window keeps the original run, label and snapshot version and ignores superseded shape requests.

An edit that commits before presentation fails keeps its dirty state and history. Retry refresh reads the current snapshot without submitting commands. Editing stays disabled until presentation recovers. During analysis the stable scene remains available for navigation and inspection. ViewportDisplay holds display options per viewport. The camera owns projection and zoom.

DefinitionRequest carries only the definition kind and keys. The host resolves it synchronously, preserving the nested modal editor. StudyResultsViewModel and MemberResultsViewModel project existing results for the building window. The window retains its WPF controls and drawing.

See [editor measurements and checks](../Verification/EditorMVVM.md).

## Workstation presentation

The WPF host owns [workstation resources](../DesignSystem/Tokens.md), theme persistence and panel docking. The viewport consumes semantic brushes and uses its existing camera for the snapped coordinate readout. The host observes the existing unit and selection services. These changes leave engineering commands, file formats and analysis requests unchanged.

## Evidence
`EditorRuleChecks` covers the shared rules, the lock and a recovery write that is paused during Save and Close. `EditorViewModelChecks` runs drawing, editing, selection, analysis, files, closing and recovery without a window. The exercises in `Testing` repeat the main workflows with real controls in both themes.

## Limits
- Up to 30 seconds of work can be lost in a crash.
- A change made in one form discards an unfinished draft in the property panel, as before.
- `BuildingWindow` and `MemberPanel` still build their controls in code. They are replaced with the result views of MP-P9.
