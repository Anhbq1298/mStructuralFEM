# ADR-016 Keys and names of definitions

Status: accepted. Covers review point TD-09.

## Context
A section, story, pattern or case was found by its name. A rename had to rewrite every object, load, case and combination that used it. One forgotten place would leave a reference to nothing, and every new reference type had to be added to the rename command.

## Decision
- A definition has a key that never changes after it is created. Objects, loads, cases and combinations refer to keys only.
- `Definitions.Names` holds the displayed name of each definition whose name differs from its key. `RenameDefinition` edits this table and nothing else.
- A new definition takes its name as its key. If an older definition still holds that key, it gets a free one such as `C400~2`, and the table shows the name the user typed.
- `DefineStories` can set the names of the whole table, so two stories can swap names in one step.
- Displayed names are unique within a kind. Validation rejects duplicates, blank names and names without a definition.
- Forms and lists keep keys and show names. `NameOf` and `KeyOf` translate.
- `model.WithNames()` writes names in place of keys. It is for analysis output, E2K text and colours. Its result is never stored.

## Why not random identifiers
Existing files already use names as references. Keeping those strings as keys leaves every v1 and v2 file and its digest unchanged. Only a document with a renamed definition needs the table, and such a file is version 3.

## Limits
- Diagnostics from document validation still show keys.
- Grid line labels, pier and spandrel labels and object labels are plain labels, not keys.
- The names take part in the binding of an imported mesh. After a rename such a mesh must be generated again, as before.
- Commands take keys. An automation client that knows only a name calls `KeyOf` first.
