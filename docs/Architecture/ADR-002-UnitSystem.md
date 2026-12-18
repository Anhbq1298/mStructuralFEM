# SI contract
Coordinates and displacements use m, areas m², forces N and modulus Pa. Global XYZ are right-handed with Z upward. Positive axial force means tension. True restraint flags mean zero displacement. UI parsing uses local culture, files use JSON numbers. Alternative display units require dimension-checked adapters and round-trip tests before exposure.

ETABS profile uses N and mm. Convert lengths by 1e-3, modulus by 1e6 and weight density by 1e9. Building DOFs use UX UY UZ RX RY RZ, rotations in radians. Export reactions in N and N m. Browser summary kN and kN m require multiplication by 1000.
