# Host
FluentWindow and TitleBar host Fluent.Ribbon commands and AvalonDock panels. ShellViewModel provides status and results. Shell.cs composes the host layout. Shell.Actions.cs coordinates file dialogs and truss actions. Scene uses WPF vector drawing with orthographic projection. Keep future rendering backends independent of the solver.

## Physical editor
PhysicalEditor uses a per-window Session and WeakReferenceMessenger. ModelExplorerViewModel indexes object rows, PropertiesViewModel describes typed fields and builds commands, ViewportViewModel owns the camera, and ResultsViewModel formats the active result. PropertyEditor renders shared metadata for both truss and physical edits. PhysicalViewport draws and picks using the same projected geometry. UiTestHarness isolates the opt-in local capture entry points.
