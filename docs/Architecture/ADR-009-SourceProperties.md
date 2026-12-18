# ADR-009 Read-only ETABS source properties

Accepted for the phase 6 preview.

A prepared analytical model may omit assignments or use approximations. Store the matching export's structural records in the existing v2 imported input, leaving v1 and the prepared solver inputs unchanged. Check the source hash before attachment. Restrict attachment to supported UTF-8 ETABS 22 text in N and mm. Exclude project information and comments. Treat enriched documents and reports as private model data.

The domain holds immutable source objects and definitions. Application code binds labels and stories to physical objects, retains line references and repeated contributions, and projects known values to named API outputs. Keep section modifiers separate from instance modifiers. Preserve unsupported structural attributes as source evidence only. Omit unknown getter values, including implicit defaults and internal identifiers. Editing source assignments and executing additional load cases require separate solver and validation work.

Use CSI API ETABS v1 help installed with ETABS 22 as the field reference. Public examples cover [frame insertion](https://docs.csiamerica.com/help-files/etabs-api-2016/html/c7344c80-de02-37ed-0041-53b159c6072f.htm) and [station rules](https://docs.csiamerica.com/help-files/etabs-api-2016/html/504c78f4-823f-de00-c070-a95ff13d2db5.htm). Field names alone do not establish runtime equivalence. Use m, N, Pa and degrees for projected API values. Source tokens keep their file units.

## Verification

EtabsPropertyChecks uses synthetic records, including a 500 mm spacing (0.5 m), independent release flags, repeated loads and negative combination factors. Require exact identity for discrete assignments and unchanged prepared data. Compare serialized six-mode linear and story P-Delta outputs before and after attachment. Both preview comparisons had zero differing bytes with zero absolute and relative tolerance. This checks native regression only. No external solver validation is implied.

## ETABS 22 point queries

Use the installed CSI API ETABS v1 cPointObj getter signatures and the [CSI Analysis Reference, coordinate systems](https://docs.csiamerica.com/manuals/etabs/Analysis%20Reference.pdf#page=39). Return global lengths in metres. Theta and A use atan2(Y, X) in degrees. B is measured from positive Z toward the XY plane and beyond. Omit azimuth on the Z axis and B at the origin. Keep explicit free restraints distinct from missing assignments. Six flags follow U1, U2, U3, R1, R2, R3.

Connectivity traverses physical frame endpoints and area corners once per catalog. Native LocalIndex starts at zero. API ObjectType uses 2 for frames and 5 for areas. NumberItems counts these connections. Keep native owner IDs and local indices separate from CSI ObjectName and PointNumber. No internal name, runtime ordering, special-point status or automatic diaphragm assignment is inferred.

Verification uses a point at (-3, 3, -sqrt(18)) m with spherical radius 6 m, azimuth 135 degrees and polar angle 135 degrees. Absolute tolerance is 1e-12 in the reported unit and relative tolerance is zero. Compare discrete connectivity and restraint flags exactly. No solver changes.
