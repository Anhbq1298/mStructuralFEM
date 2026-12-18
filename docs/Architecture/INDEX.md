# Native data flow

Desktop and Cli reference Application. Application references Solver and Persistence. Solver references Model and Numerics. Persistence references Model. Model references Diagnostics. Diagnostics and Numerics are independent leaves. All use the Structural namespace. See tests/Architecture for executable rules.

- [ADR-001 Solver boundary](ADR-001-SolverBoundary.md)
- [ADR-002 Unit system](ADR-002-UnitSystem.md)
- [ADR-003 Sparse storage](ADR-003-SparseStorage.md)
- [ADR-004 Physical and analytical models](ADR-004-PhysicalAnalytical.md)
- [ADR-005 Commands](ADR-005-Commands.md)
- [Diagnostic codes](../Conventions/ErrorCodes.md)
- [Units](../Conventions/Units.md), [axes](../Conventions/LocalAxes.md), [signs](../Conventions/SignConventions.md), [labels](../Conventions/Labels.md), [tolerances](../Conventions/Tolerances.md)
- [Packages](../Packages.md) and [references](../References.md)
