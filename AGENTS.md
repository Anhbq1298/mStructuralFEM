# Native development router

Use mStructural.sln only. Never touch archive/, legacy or web distributions, or restricted samples.
Read README.md, ROADMAP.md, tasks.json and docs/Architecture/INDEX.md before editing.
Follow relevant ADRs and the nearest project AGENTS.md. Inspect existing tests first.
Read only applicable .agents/skills/<area>/SKILL.md and its linked references.

## Routing
- Domain and units → structural-model, docs/Conventions and ADR-002/004
- Static elements → fem-formulation and docs/SolverTheory
- Factorization → sparse-solver and ADR-003
- Modal or nonlinear work → modal-analysis or nonlinear-analysis
- Conversion → etabs-interop
- Editing and WPF → engineering-ui or wpf-fluent and docs/DesignSystem
- Rendering → rendering-engine
- Profiling → performance
- Tests and benchmarks → verification and docs/Verification/INDEX.md

## Invariants
Keep dependencies downward. Preserve v1 digests unless a versioned migration is requested.
Use immutable snapshots, named quantities, file-scoped namespaces and one statement per line.
Reject unsupported input explicitly. No silent correction, regularization or dense global systems.
Keep computation off the UI thread and accept cancellation for long operations.
Use original descriptions and synthetic fixtures. Never copy proprietary manuals or models.
Label results preview. Avoid unverified production or compliance claims.

## Completion
Run dotnet build mStructural.sln -c Release and dotnet test mStructural.sln -c Release.
Require zero warnings and errors. Record independent expectations, errors and absolute/relative tolerances.
For UI changes capture both themes and check keyboard traversal.
Update tasks.json and relevant ADRs. Commit only scoped files. Exclude bin/, obj/ and archive/.
Stop at the requested phase boundary and report evidence and limitations.
