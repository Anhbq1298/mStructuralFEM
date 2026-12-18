# Phase 1 preview verification

Run `dotnet build mStructural.sln -c Release` and `dotnet test mStructural.sln -c Release`. The baseline at 2e8299e passed 35 cases. All remain green. Added seven convention cases and eight layer checks. Both ThreeStory.e2k comparison reports (linear and mass P-Delta) were byte-identical before and after. This means no reported regression delta. Existing browser vs native differences remain in [linear](../../benchmarks/Reports/Comparison.md) and [mass](../../benchmarks/Reports/Comparison.mass.md).

## Independent expectations

For a span (s, 0, c), c = sqrt(1 − s²). Below the cutoff expect axis 2 = (c, 0, −s) and axis 3 = +Y. At and above the cutoff expect axis 2 = (−c, 0, s) and axis 3 = −Y. Vector errors use Euclidean norms relative to unit targets.

Use a 0.2 m × 0.25 m rectangle at 20,000 N/m³, E = 30 GPa, ν = 0.2. Each 2 m segment contributes 1000 N to each end. The simply supported 4 m beam has only the center lump contributing to PL/4. The 2 m cantilever has a 1000 N tip lump contributing to −PL. Root gravity also contributes to vertical reaction.

| Quantity | Expected | Actual | Relative error | Absolute + relative allowance |
|---|---:|---:|---:|---|
| Column and +X beam axes | Z,X,Y and X,Z,−Y | Same | 0 | 1e−12 + 0 |
| s = 0.0005 | Column, +Y third | Column, +Y | 0 | 1e−12 + 0 |
| s = 0.001 | Brace, −Y third | Brace, −Y | max 8.23e−14 | 1e−12 + 0 |
| s = 0.002 | Brace, −Y third | Brace, −Y | max 2.01e−15 | 1e−12 + 0 |
| Midspan M3 left/right (N·m) | +2000 | 1999.9999999999998 / 2000.0000000000002 | 1.14e−16 | 1e−8 + 1e−10 × magnitude |
| Simple beam end M3 (N·m) | 0 | 0 / −9.095e−13 | undefined | 1e−8 absolute |
| Total beam FZ (N) | 4000 | 4000.0000000000005 | 1.14e−16 | 1e−8 + 1e−10 × magnitude |
| Cantilever V2 nodal I/J (N) | +1000 / −1000 | +1000 / −1000 | 0 | 1e−8 + 1e−10 × magnitude |
| Cantilever root section M3 and support MY (N·m) | −2000 | −1999.9999999999998 | 1.14e−16 | 1e−8 + 1e−10 × magnitude |
| Cantilever tip M3 (N·m) | 0 | 0 | undefined | 1e−8 absolute |
| Cantilever support FZ (N) | 2000 | 2000 | 0 | 1e−8 + 1e−10 × magnitude |

The prior solver used projected X whenever |n.Z| ≥ 0.99. It now uses projected Z in that band when s ≥ 0.001. Previously inferred braces with 0.00001 < s < 0.001 become columns. Horizontal and panel tests are unchanged. No station interpolation, new document version or independent full-building validation is implied.

The local Light.png and Dark.png captures under local/Phase1 exercised bar modulus and joint force edits, undo, focus traversal between Fz and Apply in both directions, and solving the sample. This is a focused smoke check.

## Files changed

- `.editorconfig` — File-scoped namespaces and multiline C# formatting.
- `Directory.Build.props` — Native nullable checking, analyzers, errors on warnings and scoped ban lists.
- `Directory.Packages.props` — Central analyzer and architecture package versions.
- `BannedSymbols.txt` — Forbid all .NET 10 Activator.CreateInstance overloads.
- `BannedSymbols.Dialogs.txt` — Forbid WPF, Forms and WPF UI message boxes outside Desktop.
- `BannedSymbols.Environment.txt` — Forbid both environment variable lookup overloads outside hosts.
- `mStructural.sln` — Register the Architecture project.
- `AGENTS.md` — Route work to applicable skills and verification gates.
- `CLAUDE.md` — Import the same router.
- `tasks.json` — Record Platform-01 evidence and limitations.
- `src/mStructural.Model/Conventions.cs` — Define normalized orientation tests.
- `src/mStructural.Model/MemberCatalog.cs` — Apply the shared threshold only to frame verticality.
- `src/mStructural.Solver/Elements.cs` — Choose the frame reference vector with the shared rule.
- `src/mStructural.Desktop/Shell.cs` — Use typed edits and exercise keyboard focus and undo during capture.
- `tests/Architecture/Architecture.csproj` — Reference both hosts and copy project declarations for graph checks.
- `tests/Architecture/LayerRules.cs` — Check direct references, assembly boundaries, UI isolation and desktop dialog use.
- `tests/Verification/BrowserParity.cs` — Receive the optional report path from the test host.
- `tests/Verification/TestHost.cs` — Isolate the single permitted test-process environment lookup.
- `tests/Verification/Conventions/FrameConventions.cs` — Verify axes, threshold classification, reaction and moment signs.
- `docs/Packages.md` — Record analyzer and architecture dependencies.
- `docs/Architecture/INDEX.md` — Index decisions and conventions.
- `docs/Architecture/ADR-001-SolverBoundary.md` — Preserve immutable solver boundaries in MADR form.
- `docs/Architecture/ADR-002-UnitSystem.md` — Document the SI decision and conversion boundaries.
- `docs/Architecture/ADR-003-SparseStorage.md` — Retain sparse factorization and declared correction rules.
- `docs/Architecture/ADR-004-PhysicalAnalytical.md` — Separate physical ownership and derived analytical roles.
- `docs/Architecture/ADR-005-Commands.md` — Propose the later command and history contract.
- `docs/Conventions/Labels.md` — Distinguish future identity from source labels.
- `docs/Conventions/LocalAxes.md` — Define reference vectors, rotation and section orientation.
- `docs/Conventions/SignConventions.md` — Distinguish end actions from positive-face section results.
- `docs/Conventions/Tolerances.md` — Specify geometry thresholds and error budgets.
- `docs/Conventions/Units.md` — List SI quantities and supported conversions.
- `docs/Verification/Phase1.md` — Record preview evidence and the file inventory.
- `src/mStructural.Application/AGENTS.md` — Route Application work and specify project dependencies, invariants, entry points and focused tests.
- `src/mStructural.Cli/AGENTS.md` — Route Cli work and specify project dependencies, invariants, entry points and focused tests.
- `src/mStructural.Desktop/AGENTS.md` — Route Desktop work and specify project dependencies, invariants, entry points and focused tests.
- `src/mStructural.Model/AGENTS.md` — Route Model work and specify project dependencies, invariants, entry points and focused tests.
- `src/mStructural.Numerics/AGENTS.md` — Route Numerics work and specify project dependencies, invariants, entry points and focused tests.
- `src/mStructural.Persistence/AGENTS.md` — Route Persistence work and specify project dependencies, invariants, entry points and focused tests.
- `src/mStructural.Solver/AGENTS.md` — Route Solver work and specify project dependencies, invariants, entry points and focused tests.
- `tests/Verification/AGENTS.md` — Route Verification work and specify project dependencies, invariants, entry points and focused tests.
- `tests/Architecture/AGENTS.md` — Route Architecture work and specify project dependencies, invariants, entry points and focused tests.
