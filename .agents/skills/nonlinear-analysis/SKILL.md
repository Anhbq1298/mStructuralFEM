---
name: nonlinear-analysis
description: Guide nonlinear-analysis changes and reviews in the native application.
---
Use when changing nonlinear-analysis behavior. Start with src/Analysis/AnalysisCases and tests/Verification. Read docs/SolverTheory/GeometricStiffness.md.
Separate trial from committed state and define residual and iteration limits. Before completion, check tangent by differences and force a failed step with rollback. Record limitations in tasks.json.
