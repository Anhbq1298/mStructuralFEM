# Host
The truss host and its ribbon were removed in [ADR-015](../Architecture/ADR-015-OneModel.md).

## Physical editor
EditorViewModel creates the ViewModels of one window: document, explorer, selection, properties, drawing, analysis and files. See [ADR-017](../Architecture/ADR-017-EditorViewModels.md). Property panels are forms with the shared fields, so they follow the display units and the lock. ViewportViewModel holds the camera.
