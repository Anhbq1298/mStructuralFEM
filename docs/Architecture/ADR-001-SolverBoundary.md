# ADR-001 Immutable solver snapshots

Updated by [ADR-015](ADR-015-OneModel.md): the separate truss path described here no longer exists.

## Status
Accepted.

## Context
The editable truss and six-DOF building workflows use different degrees of freedom. A user may edit a model during analysis.

## Decision
ISolver receives an immutable Structure and a cancellation token. Workspace accepts results only for the same snapshot. BuildingStudy passes immutable Building data to IBuildingSolver for both CLI and desktop. Keep the native solution independent of legacy implementations. Use synthetic browser fixtures only in tests.

## Consequences
The renderer reads numeric arrays in model order. Joint and bar IDs currently correspond one-to-one to truss nodes and elements. A future native adapter must own its buffers, translate errors and pass the managed benchmarks. See [ADR-004](ADR-004-PhysicalAnalytical.md) for building links.

## Alternatives
Sharing mutable UI state with the solver risks stale results. Invoking a reference application would couple deployment to another runtime.
