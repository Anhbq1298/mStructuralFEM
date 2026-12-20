# Geometry and verification tolerances

[Conventions.cs](../../src/Domain/Model/Conventions.cs) defines the dimensionless orientation thresholds. For a unit frame span n, use the vertical rule exactly when hypot(n.X, n.Y) < 0.001. Both upward and downward members qualify. Equality uses the projected Z rule. A nonvertical frame is horizontal when |n.Z| ≤ 0.00001. Other spans are inclined.

The existing panel checks retain 0.00001. A unit normal with |n.Z| at or below this value indicates a wall. A transverse normal magnitude at or below it indicates a floor. An inclined panel requires review.

For the axis tests, absolute vector norm error must be ≤ 10⁻¹² (relative allowance zero). For frame action and reaction tests, require |actual − expected| ≤ 10⁻⁸ + 10⁻¹⁰ |expected| in N or N·m. Zero targets use only the absolute allowance. These checks do not set stiffness or pivot thresholds. See [ADR-003](../Architecture/ADR-003-SparseStorage.md).

The automatic mesh treats a joint within 0.1 mm of a line as a joint on it. Joints closer than 0.1 mm to each other are rejected. This distance does not grow with the model.
