# Offline browser vs .NET 10 native

ThreeStory.e2k · gravity · mass-based P-Delta · lateral element mass · 2 m browser mesh target · T3 membrane. Both runs have 16 nodes, 24 frames, 6 triangles and 72 free DOFs. The browser applies 1e-12 diagonal regularization. Native uses none.

Input SHA-256 `14b126c4898bc0c444ca56b4fbe2d5ffb3c251376d45a75ac474c71850b59654`

## Reactions

Global axes, base moments about the origin. Each row compares signed values.

Location | Component | Browser | Native | Absolute difference
---|---|---:|---:|---:
Base | FX N | -3.540001625169E-12 | 1.6839307726E-12 | 5.2239E-12
Base | FY N | -6.000755448099E-14 | 1.906808044794E-12 | 1.9668E-12
Base | FZ N | 35711.99999973 | 35712 | 2.7446E-07
Base | MX N·m | 18835.29464596 | 18835.29464609 | 1.2881E-07
Base | MY N·m | -23212.80708489 | -23212.80708507 | 1.8135E-07
Base | MZ N·m | -0.002946719467646 | -0.002946719472315 | 4.6685E-12
P0 | FX N | 1630.023391879 | 1630.023391894 | 1.5006E-08
P0 | FY N | 0.276477389255 | 0.2764773892562 | 1.2071E-12
P0 | FZ N | 11978.6197245 | 11978.6197246 | 9.4788E-08
P0 | MX N·m | 2.400792182456 | 2.400792182471 | 1.5173E-11
P0 | MY N·m | 2.634336936021 | 2.634336936049 | 2.7418E-11
P0 | MZ N·m | 0.09816768070855 | 0.09816768070995 | 1.3956E-12
P1 | FX N | -1629.472382805 | -1629.47238282 | 1.5003E-08
P1 | FY N | -0.2714533514546 | -0.2714533514548 | 1.9906E-13
P1 | FZ N | 11967.88678642 | 11967.88678652 | 9.921E-08
P1 | MX N·m | 2.851716671177 | 2.851716671194 | 1.6913E-11
P1 | MY N·m | -2.689486524912 | -2.689486524936 | 2.4313E-11
P1 | MZ N·m | -0.1853739786651 | -0.1853739786669 | 1.8319E-12
P2 | FX N | -0.2490071815627 | -0.2490071815613 | 1.3942E-12
P2 | FY N | -0.2748148826914 | -0.2748148826916 | 2.0894E-13
P2 | FZ N | 5887.587206641 | 5887.587206681 | 4.0292E-08
P2 | MX N·m | 2.851739732597 | 2.851739732614 | 1.6906E-11
P2 | MY N·m | -0.3077269758033 | -0.3077269758031 | 2.8483E-13
P2 | MZ N·m | -0.1853739476018 | -0.1853739476036 | 1.8338E-12
P3 | FX N | -0.3020018926302 | -0.3020018926295 | 6.4648E-13
P3 | FY N | 0.2697908448909 | 0.2697908448921 | 1.1677E-12
P3 | FZ N | 5877.906282162 | 5877.906282202 | 4.0176E-08
P3 | MX N·m | 2.40081529299 | 2.400815293005 | 1.5172E-11
P3 | MY N·m | -0.3280173431395 | -0.3280173431395 | 1.6098E-14
P3 | MZ N·m | 0.09816771177186 | 0.09816771177326 | 1.397E-12

Largest absolute differences including base totals are 2.7446E-07 N and 1.8135E-07 N·m.

## Modes

MAC uses mass-weighted horizontal translations matched by point and story. Each pair must have a unique match. Participation is percent of active mass or polar inertia about the active mass centroid.

Browser → native | Browser T (s) | Native T (s) | ΔT absolute (s) | MAC | UX browser / native | UY browser / native | RZ browser / native | Native residual
---|---:|---:|---:|---:|---:|---:|---:|---:
1 → 1 | 0.09514903094479 | 0.095149030944857 | 6.7849E-14 | 1.000000000 | 0.0125773816 / 0.0125773816 | 86.4247768 / 86.4247768 | 0.0963507076 / 0.0963507076 | 1.158E-13
2 → 2 | 0.070632273811762 | 0.070632273811908 | 1.464E-13 | 1.000000000 | 19.4436192 / 19.4436192 | 0.114251461 / 0.114251461 | 67.5521114 / 67.5521114 | 1.388E-13
3 → 3 | 0.034515640446588 | 0.034515640446598 | 9.9712E-15 | 1.000000000 | 14.8004399 / 14.8004399 | 0.0899304983 / 0.0899304983 | 4.2128357 / 4.2128357 | 1.686E-14
4 → 4 | 0.029370689035253 | 0.029370689035266 | 1.2899E-14 | 1.000000000 | 0.032403046 / 0.032403046 | 11.0746568 / 11.0746568 | 0.0956981065 / 0.0956981065 | 8.9E-14
5 → 5 | 0.023703786277986 | 0.023703786277995 | 8.4134E-15 | 1.000000000 | 0.95385125 / 0.95385125 | 0.067389361 / 0.067389361 | 6.01548962 / 6.01548962 | 1.398E-12
6 → 6 | 0.020129924476515 | 0.020129924476524 | 9.0657E-15 | 1.000000000 | 1.94815417 / 1.94815417 | 0.00503698927 / 0.00503698927 | 2.13709499 / 2.13709499 | 1.081E-11

Six-mode cumulative participation is 37.1910% UX and 97.7760% UY. Do not assume six modes are sufficient for spectral demand.

Maximum period difference 1.464E-13 s. Maximum participation difference 3.198E-11 percentage points.

Regression thresholds are 1e-6 absolute plus 1e-6 relative for reactions in SI, 1e-6 relative for periods, MAC ≥ 0.999999 and 0.001 percentage points for participation. This comparison covers one synthetic model and six distinct modes. It does not validate full building exports, nonlinear response or design codes.
