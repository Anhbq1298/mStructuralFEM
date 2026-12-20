# ADR-017 ViewModels of the editor

Status: accepted. Covers review point TD-05.

## Context
PhysicalEditor held editing, files, drawing, selection, analysis and menus in eight partial files. Only a running window could test them. The property panel kept its values in a dictionary of strings and objects, beside the form framework of ADR-013.

## Decision
- The window lays out controls, builds menus, handles keys and draws. `LayerRules` forbids it to use commands, sessions, queries, results or file dialogs.
- Each ViewModel has one subject: `DocumentViewModel`, `ModelExplorerViewModel`, `SelectionViewModel`, `PropertiesViewModel`, `DrawingViewModel`, `AnalysisViewModel` and `FilesViewModel`. `OperationViewModel` runs one long operation at a time and holds the status line.
- `EditorViewModel` creates them and passes on a new model or selection. It is the composition root of one window.
- Property panels are forms of the framework: typed fields, units, validation, lock and messages are the same as in the dialogs. Only changed values become commands.
- Buttons, menu items and shortcuts share one command, so all of them are enabled together.
- `IEditorWindows` is the only way from a ViewModel to a window or file picker. Tests answer it without a window.
- MessageBox is gone. One small window asks about unsaved changes.

## Recovery
Every 30 seconds an editor with unsaved changes writes a copy to the local data folder of the user. An open lock file marks a copy in use. The system releases it when the program ends in any way. The next start lists the copies without an owner. A restored model is unsaved and gets its own copy before the old one is deleted. Saving or a normal close removes the copy.

## Evidence
`EditorViewModelChecks` runs drawing, editing, selection, analysis, files, closing and recovery without a window. The exercises in `Testing` repeat the main workflows with real controls in both themes.

## Limits
- Up to 30 seconds of work can be lost in a crash.
- A change made in one form discards an unfinished draft in the property panel, as before.
- `BuildingWindow` and `MemberPanel` still build their controls in code. They are replaced with the result views of MP-P9.
