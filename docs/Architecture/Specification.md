# mStructural architecture specification

Adopted from the supplied mStructural_Architecture.md. This is the native C#/.NET 10 interpretation of the reference design. [ADR-011](ADR-011-Modules.md) records the implementation choices. The [source map](INDEX.md) gives actual projects and [coverage](Coverage.md) tracks delivered operations. The reference diagrams and example API calls describe targets.

## Rules

- ARCH-001 SOLID, MVVM and explicit dependency boundaries.
- ARCH-002 ETABS-inspired modelling semantics and documented feature coverage.
- ARCH-003 Physical objects separate from analysis elements.
- ARCH-004 Property definitions separate from assignments.
- ARCH-005 Meaningful engineering types; composition over deep inheritance.
- ARCH-006 No God Classes, God ViewModels or circular dependencies.
- ARCH-007 Stable typed IDs and explicit units.
- ARCH-008 Centralized transactional model edits and undo/redo.
- ARCH-009 Independent solver and headless API execution.
- ARCH-010 Versioned snapshots and result validity tracking.
- ARCH-011 Automated architecture and engineering verification tests.
- ARCH-012 No silent unsupported operations or fabricated results.
- ARCH-013 Single authoritative model; shared UI/API validation.
- ARCH-014 Document architectural decisions, numerical assumptions and limitations.
- ARCH-015 Profile performance before optimizing; keep numerical hot paths efficient.

## Module contracts

The desktop and CLI compose a single process. Public API and WPF workflows share one session per open document. Application owns commands, queries, undo history, revision checks and ports. Infrastructure reads and writes versioned files and adapts export records. Domain holds immutable objects with stable IDs, definitions and assignment values. Geometry is pure. Keep identities stable across edits and resolve display labels only within a snapshot.

Separate physical topology from generated nodes and elements. Meshing owns connectivity, constraints, physical ownership and load transfer. Analysis consumes snapshots, case contracts and numerical services. Results retain the owning member and physical station where available. Design consumes validated results. Rendering handles projection, picking and scene display. ViewModels expose state and user intent. Compose dependencies in hosts and keep UI types out of engineering libraries.

## Delivery and evidence

Build features through domain validation, commands, API, persistence, editor and analysis where applicable. Use explicit SI quantities, sign conventions, local axes, cancellation and revision checks. Verify individual formulations independently before integration. Include equilibrium, convergence, rigid motion, modal and load conservation checks as applicable. Keep unsupported analysis explicit. Run the solution gates in AGENTS.md and record deviations in the coverage registry and tasks.json.

The ETABS 2016 public documentation provides conceptual terminology. The installed ETABS 22 manual defines the current comparison target. Any live adapter requires a separate decision. Runtime equivalence, future solver families, detailed design codes and production readiness require independent evidence.
