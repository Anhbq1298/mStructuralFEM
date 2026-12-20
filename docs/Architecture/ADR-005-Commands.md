# ADR-005 Immutable editing commands

## Status
Accepted for physical version 2 documents. Trusses use the same commands and history since [ADR-015](ADR-015-OneModel.md).

## Context
Property edits, drawing and future automated clients need identical validation and undo semantics.

## Decision
Represent each edit as an IModelCommand record with Name, Validate(document) and Apply(document). The session validates before applying, records one immutable version per successful edit and invalidates stale results. Reject invalid input without changing history. Check result DocVersion before publication.

CommandRegistry resolves command names to registered types. A command run alone validates its candidate without publishing it. In a batch only the last state is validated as a whole, because a state inside it may be incomplete, such as a new diaphragm with its first joint. Session stages a property form as a batch, then publishes the final candidate under a revision check. UndoStack stores immutable before and after states. A new successful edit clears redo. Deleted points must be unreferenced. Locked imported topology rejects all edits.

Analysis captures the document, revision and request sequence. Publish VersionedStudy only if all three still match. This also rejects a late solve after undo restores the same document version. A window-scoped CommunityToolkit messenger shares stable object selection between explorer and viewport. Property descriptors supply explicit labels, types, options and SI units. The views collect input and dispatch commands.

## Consequences
Undo and redo restore complete versions. Registries can expose the same operations to multiple hosts. Keep command execution separate from layout and long-running analysis cancellable.

## Alternatives
Per-view mutation duplicates validation. Inverse operations can fail to restore linked assignments exactly.
