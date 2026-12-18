# Signs and result locations

Translations U1 through U3 follow positive axes. Rotations R1 through R3 and reaction moments M1 through M3 follow the right-hand rule. A support reaction is the force or moment exerted on the structure. A locked degree of freedom has zero displacement. Gravity points toward −Z.

Frame local end actions are ordered P, V2, V3, T, M2, M3 at I then J. Use the action on the positive cut face for section forces. At I negate the nodal action and at J retain it. Tension is positive. A default +X beam has positive M3 in sagging. The current solver returns nodal end actions. Object stations are planned.

Shell reporting will use membrane F11, F22, F12, bending M11, M22, M12 and shear V13, V23 per unit length. Report S11, S22 and S12 at top (+3) and bottom (−3). Pier resultants use P, V2, V3, T, M2, M3. These names do not imply recovery is available yet.
