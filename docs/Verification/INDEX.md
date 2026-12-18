# Verification
Run dotnet test mStructural.sln -c Release. Check residual, support balance and response independently. See BenchmarkRegistry.md and ../../benchmarks/Reports. Capture both themes by setting MSTRUCT_CAPTURE to a PNG path (include Dark for dark mode) before launching the desktop process. This exercises projection, selection, property apply and undo on the sample and then exits. Unset for normal use.

See [offline building comparison](Building.md). Set MSTRUCT_CAPTURE to an output ending in Building.png or BuildingMassDark.png for a separate results-window smoke capture.

[Native format migration and full building validation](NativeSnapshot.md)

[Version 2 physical model, migration and equivalence tests](PhysicalV2.md)
