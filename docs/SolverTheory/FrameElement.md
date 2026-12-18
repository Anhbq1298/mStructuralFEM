# Pin-ended axial member
For endpoints i,j take L = norm(j-i), n = (j-i)/L, T = [-n,n]. Axial extension T u gives N = EA/L T u. Differentiating strain energy EA(T u)²/(2L) yields K = EA/L TᵀT. Recover reactions from assembled TᵀN minus loads at locked translations. Free imbalance must be below 1e-8 times max(1 N, peak component load). All nodes have XYZ translations. Lock unused directions for planar cases. No rotational stiffness or bending.
Derivation reference [Jönköping University](https://fea.ju.se/SystematicTrussAnalysis/).

## Rectangular building frames
Node order UX UY UZ RX RY RZ at I then J. Local x follows I to J, y projects global Z (global X near vertical), z = x cross y. Depth h along y and width b along z. Transform axial EA/L and torsion GJ/L springs plus bending in both planes. With signed bending rotation ?, twice each bending energy is EI/L (?j??i)? + 12EI/[L?(1+?)] (vi?vj+L(?i+?j)/2)?. ? = 12EI/[G(5/6)AL?]. Use positive RZ for local y displacement and negative RY for local z. The rectangular Saint-Venant torsion approximation uses smaller side t, larger w and J = wt?[1/3?0.21(t/w)(1?(t/w)?/12)]. Gravity is lumped at nodes as in the browser. Local actions are element nodal forces in I then J order.

The optional [elastic bending screen](https://eng.libretexts.org/Bookshelves/Mechanical_Engineering/Mechanics_of_Materials_%28Roylance%29/04%3A_Bending/4.02%3A_Stresses_in_Beams) computes maximum absolute corner normal stress at each end from |N|/A + |My|/(hb?/6) + |Mz|/(bh?/6). User limit is symmetric. No interior, shear, local stability or code checks.

Prepared frames can rotate the local transverse axes, scale axial, torsional, shear and flexural stiffness and condense both I-end bending moments. For that release the remaining transverse spring coefficient is 12 EI / (L cubed times (4 + shear parameter)).
