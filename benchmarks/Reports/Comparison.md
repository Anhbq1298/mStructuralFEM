# Offline browser vs .NET 10 native

ThreeStory.e2k · linear gravity · P-Delta off · lateral element mass · 2 m browser mesh target · T3 membrane. Both runs have 16 nodes, 24 frames, 6 triangles and 72 free DOFs. The browser applies 1e-12 diagonal regularization. Native uses none.

Input SHA-256 `14b126c4898bc0c444ca56b4fbe2d5ffb3c251376d45a75ac474c71850b59654`

## Reactions

Global axes, base moments about the origin. Each row compares signed values.

Location | Component | Browser | Native | Absolute difference
---|---|---:|---:|---:
Base | FX N | -2.638778084929E-12 | -1.337707722371E-12 | 1.3011E-12
Base | FY N | -5.861977570021E-14 | 1.666222715357E-12 | 1.7248E-12
Base | FZ N | 35711.99999973 | 35712 | 2.7441E-07
Base | MX N·m | 18835.19999987 | 18835.2 | 1.2878E-07
Base | MY N·m | -23212.79999982 | -23212.8 | 1.813E-07
Base | MZ N·m | 7.04047931066E-12 | 1.329436560837E-12 | 5.711E-12
P0 | FX N | 1630.025628521 | 1630.025628536 | 1.4998E-08
P0 | FY N | 0.2722813685333 | 0.2722813685345 | 1.1795E-12
P0 | FZ N | 11978.64753377 | 11978.64753387 | 9.4771E-08
P0 | MX N·m | 2.395651334008 | 2.395651334024 | 1.5127E-11
P0 | MY N·m | 2.634355914437 | 2.634355914464 | 2.7398E-11
P0 | MZ N·m | 0.09817571092027 | 0.09817571092164 | 1.3693E-12
P1 | FX N | -1629.474182615 | -1629.47418263 | 1.4999E-08
P1 | FY N | -0.2722813685333 | -0.2722813685337 | 3.304E-13
P1 | FZ N | 11967.90519422 | 11967.90519432 | 9.918E-08
P1 | MX N·m | 2.846531216188 | 2.846531216205 | 1.6989E-11
P1 | MY N·m | -2.68948060611 | -2.689480606134 | 2.4319E-11
P1 | MZ N·m | -0.1853666567451 | -0.1853666567469 | 1.8585E-12
P2 | FX N | -0.2492255299428 | -0.2492255299412 | 1.5818E-12
P2 | FY N | -0.2722813685333 | -0.2722813685336 | 3.0909E-13
P2 | FZ N | 5887.563282795 | 5887.563282835 | 4.0286E-08
P2 | MX N·m | 2.846531216188 | 2.846531216205 | 1.6979E-11
P2 | MY N·m | -0.30778229267 | -0.3077822926696 | 4.5153E-13
P2 | MZ N·m | -0.1853666567451 | -0.1853666567469 | 1.8588E-12
P3 | FX N | -0.3022203762093 | -0.3022203762084 | 8.562E-13
P3 | FY N | 0.2722813685333 | 0.2722813685345 | 1.1848E-12
P3 | FZ N | 5877.883988937 | 5877.883988977 | 4.0165E-08
P3 | MX N·m | 2.395651334008 | 2.395651334024 | 1.5125E-11
P3 | MY N·m | -0.3280727120981 | -0.3280727120979 | 1.6026E-13
P3 | MZ N·m | 0.09817571092027 | 0.09817571092164 | 1.3691E-12

Largest absolute differences including base totals are 2.7441E-07 N and 1.813E-07 N·m.

## Modes

MAC uses mass-weighted horizontal translations matched by point and story. Each pair must have a unique match. Participation is percent of active mass or polar inertia about the active mass centroid.

Browser → native | Browser T (s) | Native T (s) | ΔT absolute (s) | MAC | UX browser / native | UY browser / native | RZ browser / native | Native residual
---|---:|---:|---:|---:|---:|---:|---:|---:
1 → 1 | 0.095110409742578 | 0.095110409742646 | 6.8182E-14 | 1.000000000 | 0.0126099676 / 0.0126099676 | 86.4228112 / 86.4228112 | 0.0965412389 / 0.0965412389 | 8.671E-14
2 → 2 | 0.070628684929561 | 0.070628684929705 | 1.4404E-13 | 1.000000000 | 19.442138 / 19.442138 | 0.114466829 / 0.114466829 | 67.5532782 / 67.5532782 | 1.376E-13
3 → 3 | 0.034515265443458 | 0.034515265443468 | 9.8394E-15 | 1.000000000 | 14.8009713 / 14.8009713 | 0.0897457543 / 0.0897457543 | 4.21196055 / 4.21196055 | 2.814E-14
4 → 4 | 0.02936502033879 | 0.029365020338803 | 1.2872E-14 | 1.000000000 | 0.0322554262 / 0.0322554262 | 11.0756994 / 11.0756994 | 0.0955996246 / 0.0955996246 | 8.737E-14
5 → 5 | 0.023703635531652 | 0.02370363553166 | 8.4099E-15 | 1.000000000 | 0.953657527 / 0.953657527 | 0.0674745011 / 0.0674745011 | 6.01502795 / 6.01502795 | 1.403E-12
6 → 6 | 0.020129375415748 | 0.020129375415757 | 9.031E-15 | 1.000000000 | 1.94821084 / 1.94821084 | 0.00503273589 / 0.00503273589 | 2.13761959 / 2.13761959 | 1.082E-11

Six-mode cumulative participation is 37.1898% UX and 97.7752% UY. Do not assume six modes are sufficient for spectral demand.

Maximum period difference 1.4404E-13 s. Maximum participation difference 3.2447E-11 percentage points.

Regression thresholds are 1e-6 absolute plus 1e-6 relative for reactions in SI, 1e-6 relative for periods, MAC ≥ 0.999999 and 0.001 percentage points for participation. This comparison covers one synthetic model and six distinct modes. It does not validate full building exports, nonlinear response or design codes.
