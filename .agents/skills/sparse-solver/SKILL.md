---
name: sparse-solver
description: Guide sparse-solver changes and reviews in the native application.
---
Use when changing sparse-solver behavior. Start with src/mStructural.Numerics and tests/Verification. Read docs/Architecture/ADR-003-SparseStorage.md.
Retain symmetry and test fill. Never clamp a failed pivot. Before completion, solve multiple loads and reject mechanisms including unloaded ones. Record limitations in tasks.json.
