# ADR-002 SI contract

## Status
Accepted.

## Context
Input profiles, comparison reports and desktop fields use different scales.

## Decision
Store SI values and convert at import and display boundaries according to [Units](../Conventions/Units.md). Use right-handed XYZ with Z up, tension positive, and zero displacement for true restraints. Building DOFs are UX, UY, UZ, RX, RY, RZ.

## Consequences
Numeric JSON is culture independent. Localized UI values need explicit units. Alternative display units require dimension-checked adapters and round-trip tests.

## Alternatives
Per-project solver units would propagate conversions into element kernels and reaction recovery.
