# Native data flow
Desktop (WPF) → Application → Solver → Model + Numerics. Persistence references Model. CLI shares the solver and persistence. Only add further assemblies when they have tested responsibilities. The old .slnx retains separate build settings and external preparation. No legacy files are required at runtime.
See ADR-001 through ADR-003, ../Packages.md and ../References.md.
