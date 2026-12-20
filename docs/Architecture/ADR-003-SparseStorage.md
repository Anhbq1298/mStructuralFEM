# ADR-003 Symmetric sparse storage

## Status
Accepted.

## Context
Global systems exceed dense storage budgets. Gravity, drift and eigenvalue iterations reuse stiffness information.

## Decision
Accumulate one triangle and use left-looking sparse LDLᵀ with elimination-tree reach and sparse factor columns. Use natural order on small models or a validated supplied permutation. Reject pivots at or below 10⁻¹² of the original diagonal. Reuse factors for gravity and modal solves.

Prepared inputs must declare any diagonal correction and affected massless directions. The reference profile uses 10⁻¹² times max(1, diagonal). Never add automatic stabilization.

## Consequences
The pivot check cannot estimate conditioning. The free residual includes the declared correction. Support resultants exclude artificial forces, so report the gravity imbalance separately. Reduce story drift using B K⁻¹ Bᵀ and the elastic factor. Bound the dense modal projection to 72 vectors.

## Later change
Models with quad shells use a reordered multifrontal factor. See [ADR-014](ADR-014-Meshing.md). The pivot rule is the same.

## Alternatives
Dense global matrices and pairwise coupling across entire floors consume excessive memory. Hidden diagonal corrections mask mechanisms.
