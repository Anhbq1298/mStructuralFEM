# ADR-004 Physical objects and analytical elements

## Status
Accepted. Version 2 adds physical documents alongside version 1 snapshots.

## Context
A physical frame or area can produce multiple elements. Display labels and mesh positions cannot guarantee stable identity.

## Decision
Preserve physical labels, story, section, source joints, element mappings and source digest. Each element has one owner per family when mappings exist. MemberCatalog derives roles from assignments and all linked geometry. Use [the shared frame threshold](../Conventions/Tolerances.md) for axes and vertical classification. Report conflicting evidence for review. Keep computed roles out of serialized data.

Version 1 uses MemberId (family, label, story) as a snapshot lookup key. ObjectRef preserves the location and can carry a typed ObjectId when the source supplies one. Avoid generating replacement identities on load. DocVersion is reserved for versioned sessions.

NativeBuilding.Validate accumulates independent errors and classification findings. MemberCatalog.Inspect can return partial rows for review. Classify, Read and Save retain their rejecting behavior for errors. [Diagnostic codes](../Conventions/ErrorCodes.md) are independent of display text.

For [version 2](../Verification/PhysicalV2.md), PhysicalModel owns point, frame and area records and typed definition references. Allocate object IDs once during migration and preserve them on round trip. Meshing.Build resolves references, validates supported geometry and derives Building for both hosts. Keep the solver independent of serialization. Bind imported subdivisions and externally resolved inputs to the physical snapshot. Reject mismatches until regenerated.

## Consequences
Existing optional Members stays omitted when absent. Without mappings the inventory counts elements. AnalysisInput retains separate gravity and mass. Only conversion accepts external preparation data. The managed solver computes equilibrium, reactions, drift and modes. Version 2 migration writes a separate file. Ordinary geometry can be remeshed, while imported topology remains locked. General sections use equivalent property ratios and cannot use the rectangle stress screen. The changed axis threshold may rotate stiffness for near-vertical nonsquare frames.

## Alternatives
Editing the mesh directly would lose object continuity after remeshing. Persisting inferred roles would leave stale classifications after edits.
