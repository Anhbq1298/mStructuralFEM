# Verification
Run dotnet test mStructural.sln -c Release. Check residual, support balance and response independently. See BenchmarkRegistry.md and ../../benchmarks/Reports. Capture both themes by setting MSTRUCT_CAPTURE to a PNG path (include Dark for dark mode) before launching the desktop process. This exercises projection, selection, property apply and undo on the sample and then exits. Unset for normal use.

See [offline building comparison](Building.md). Set MSTRUCT_CAPTURE to an output ending in Building.png or BuildingMassDark.png for a separate results-window smoke capture.

[Native format migration and full building validation](NativeSnapshot.md)

[Version 2 physical model, migration and equivalence tests](PhysicalV2.md)

For the physical editor, set MSTRUCT_CAPTURE to a PNG path ending in EditorLight.png or EditorDark.png. EditorGravityLight.png and EditorGravityDark.png additionally exercise the static-only results view. UiTestHarness checks projection, pan, zoom, picking after resize, drawing and undo, focus traversal between I33 and Apply, invalid modifier rejection, edit, undo, redo and analysis version. The process writes a DPI-aware capture after those checks. Use a fresh destination and verify a successful exit and a new PNG. Clear the variable before normal use. SessionChecks covers history branches, registry, partial failure, cancellation and late result rejection.

[Platform 05 frame assignments and shell results](Phase5.md)

[Platform 06 cases, MITC3 and rigid floors](Phase6.md)

[Automatic mesh, quad element and reordered factor](Meshing.md)
