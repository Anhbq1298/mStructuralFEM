# ADR-005 Immutable editing commands

## Status
Proposed for Phase 4. Workspace currently manages truss snapshots.

## Context
Property edits, drawing and future automated clients need identical validation and undo semantics.

## Decision
Represent each edit as an IModelCommand record with Name, Validate(document) and Apply(document). The session validates before applying, records one immutable version per successful edit and invalidates stale results. Reject invalid input without changing history. Check result DocVersion before publication.

## Consequences
Undo and redo restore complete versions. Registries can expose the same operations to multiple hosts. Keep command execution separate from layout and long-running analysis cancellable.

## Alternatives
Per-view mutation duplicates validation. Inverse operations can fail to restore linked assignments exactly.
