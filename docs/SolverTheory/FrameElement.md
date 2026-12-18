# Pin-ended axial member
For endpoints i,j take L = norm(j-i), n = (j-i)/L, T = [-n,n]. Axial extension T u gives N = EA/L T u. Differentiating strain energy EA(T u)²/(2L) yields K = EA/L TᵀT. Recover reactions from assembled TᵀN minus loads at locked translations. Free imbalance must be below 1e-8 times max(1 N, peak component load). All nodes have XYZ translations. Lock unused directions for planar cases. No rotational stiffness or bending.
Derivation reference [Jönköping University](https://fea.ju.se/SystematicTrussAnalysis/).
