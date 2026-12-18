# Local axes

Global XYZ are right-handed with Z up. Frame axis 1 points from I to J. Project +Z perpendicular to 1 and normalize to obtain 2. For a [vertical frame](Tolerances.md), project +X instead. Axis 3 is 1 × 2. Positive LocalAxisAngle rotates 2 toward 3, counter-clockwise with +1 toward the viewer.

| Span | 1 | 2 | 3 |
|---|---|---|---|
| Upward column | +Z | +X | +Y |
| Beam along +X | +X | +Z | −Y |

Frame depth t3 runs along 2 and width t2 along 3. For a deeper than wide rectangle, I33 is major and I22 minor. As2 and As3 apply to shear in directions 2 and 3.

For shell reporting, use the normalized cross product of j1→j2 and j1→j3 as axis 3. Project +Z into the plane for 2, using +Y on horizontal faces. Axis 1 is 2 × 3. Reversing corner order reverses the positive face. This reporting convention is prospective. The current triangle uses an edge basis internally.
