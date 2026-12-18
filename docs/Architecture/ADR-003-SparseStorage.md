# Symmetric sparse storage
For small systems accumulate one triangle in row dictionaries, eliminate prescribed translations directly, then use sparse LDLᵀ in input order. Store fill in active rows. Reuse the factor only for unchanged stiffness and restraint maps. Reject pivots at or below 1e-12 of their original diagonal. This heuristic does not estimate condition number. Dense fill can be expensive. Profile ordering and compressed storage before large-building use.

The building path shares one sparse factor for gravity and modal solves. Ritz blocks have at most 72 vectors. Story drift introduces fill between adjacent elevations and is limited to 128 combined nodes per pair. Sway stability requires an elastic factor when the modal stiffness is softened.
