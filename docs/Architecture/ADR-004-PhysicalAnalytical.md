# ADR-004 Physical objects and analytical elements

## Status
Accepted direction. Version 1 snapshots remain in use.

## Context
A physical frame or area can produce multiple elements. Display labels and mesh positions cannot guarantee stable identity.

## Decision
Preserve physical labels, story, section, source joints, element mappings and source digest. Each element has one owner per family when mappings exist. MemberCatalog derives roles from assignments and all linked geometry. Use [the shared frame threshold](../Conventions/Tolerances.md) for axes and vertical classification. Report conflicting evidence for review. Keep computed roles out of serialized data.

Version 1 uses MemberId (family, label, story) as a snapshot lookup key. ObjectRef preserves the location and can carry a typed ObjectId when the source supplies one. Avoid generating replacement identities on load. DocVersion is reserved for versioned sessions.

NativeBuilding.Validate accumulates independent errors and classification findings. MemberCatalog.Inspect can return partial rows for review. Classify, Read and Save retain their rejecting behavior for errors. [Diagnostic codes](../Conventions/ErrorCodes.md) are independent of display text.

## Consequences
Existing optional Members stays omitted when absent. Without mappings the inventory counts elements. AnalysisInput retains separate gravity and mass. Only conversion accepts external preparation data. The managed solver computes equilibrium, reactions, drift and modes. Future meshing will derive elements from physical objects and require versioned migration. The changed axis threshold may rotate stiffness for near-vertical nonsquare frames.

## Alternatives
Editing the mesh directly would lose object continuity after remeshing. Persisting inferred roles would leave stale classifications after edits.
