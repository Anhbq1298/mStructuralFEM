# Symmetric sparse storage
Accumulate a single triangle and use a left-looking LDL factor with elimination-tree reach and sparse factor columns. The active order is natural for small models and supplied by a validated permutation for prepared models. Reuse factors for gravity and modal solves. Reject pivots at or below 1e-12 of the original diagonal. This check cannot estimate conditioning.

Resolved projects declare a diagonal correction and the massless directions to which it applies. The reference profile uses 1e-12 times the larger of 1 and the diagonal. Other models have no automatic stabilization. The reported free-equation residual includes this correction, while the support resultant excludes the artificial forces. The small resulting gravity imbalance is reported separately.

For story drift solve a reduced system on B K^-1 B^T using the elastic factor. This avoids assembling all pairwise couplings on entire floors. The dense modal projection remains bounded to 72 vectors.
