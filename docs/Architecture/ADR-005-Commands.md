# ADR-005 Immutable editing commands

## Status
Accepted for physical version 2 documents. The truss Workspace retains its own history and accepts typed TrussEdit commands.

## Context
Property edits, drawing and future automated clients need identical validation and undo semantics.

## Decision
Represent each edit as an IModelCommand record with Name, Validate(document) and Apply(document). The session validates before applying, records one immutable version per successful edit and invalidates stale results. Reject invalid input without changing history. Check result DocVersion before publication.

CommandRegistry resolves command names to registered types. Each physical command validates a candidate without publishing it. Session stages a property form as a batch, then publishes the final candidate under a revision check. UndoStack stores immutable before and after states. A new successful edit clears redo. Deleted points must be unreferenced. Locked imported topology rejects all edits.

Analysis captures the document, revision and request sequence. Publish VersionedStudy only if all three still match. This also rejects a late solve after undo restores the same document version. A window-scoped CommunityToolkit messenger shares stable object selection between explorer and viewport. Property descriptors supply explicit labels, types, options and SI units. The views collect input and dispatch commands.

## Consequences
Undo and redo restore complete versions. Registries can expose the same operations to multiple hosts. Keep command execution separate from layout and long-running analysis cancellable.

## Alternatives
Per-view mutation duplicates validation. Inverse operations can fail to restore linked assignments exactly.
