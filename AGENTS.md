# Native development router

Use mStructural.sln only. Never touch archive/, legacy or web distributions, or restricted samples.
Before the first architecture change in a session, read README.md, ROADMAP.md and docs/Architecture/INDEX.md in full.
For one feature or fix, read the module AGENTS.md, the related tasks.json entry with its dependencies, the relevant part of INDEX.md and every ADR that affects the change. Select a task by id instead of loading the whole file:
`(Get-Content -Raw tasks.json | ConvertFrom-Json) | Where-Object id -eq 'Review-MVVM'`
While fixing, keep only failing tests, their stack traces and the current diff in view. The full checks under Completion still apply.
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

## Architecture baseline
Follow docs/Architecture/Specification.md and ADR-011. Use the current project map in docs/Architecture/INDEX.md. Preserve C#/.NET 10 and WPF. Keep ETABS 22 as a public behavior reference. Never assume its internal design or undocumented defaults.
Update docs/Architecture/Coverage.md when changing public operations. Record the supported scope, units, replacement semantics, UI and solver paths, verification evidence and known gaps. Add an independent test with each engineering change. Profile before optimizing numerical hot paths.

## Mandatory C# architecture rules
- Follow SOLID and MVVM. Give each class or ViewModel a single, clear responsibility. Split unrelated concerns and avoid all-purpose coordinators.
- Use one top-level type per C# source file. Group files by responsibility and structural object family. Keep generated code, private implementation types and WPF partial files with their owners.
- Prefer composition to inheritance. Inject dependencies at boundaries that need substitution or independent testing. Avoid speculative abstractions and unnecessary interfaces.
- Views and ViewModels handle presentation and user input. Keep engineering calculations outside the UI and rendering outside Domain. Keep the solver independent of presentation. Reject circular dependencies.
- Route edits through validated commands with shared undo and redo. Preserve history on failure.
- Each finite element formulation must be independently unit-testable without a window or a full model. Verify new formulations against independent expectations.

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
