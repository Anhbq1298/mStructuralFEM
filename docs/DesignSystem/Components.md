# Host
The truss host and its ribbon were removed in [ADR-015](../Architecture/ADR-015-OneModel.md).

## Physical editor
PhysicalEditor uses a per-window Session and WeakReferenceMessenger. ModelExplorerViewModel indexes object rows, PropertiesViewModel describes typed fields and builds commands, ViewportViewModel owns the camera, and ResultsViewModel formats the active result. PropertyEditor renders shared metadata. PhysicalViewport draws and picks using the same projected geometry. UiTestHarness isolates the opt-in local capture entry points.
