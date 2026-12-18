# Offline browser vs .NET 10 native

ThreeStory.e2k · gravity · mass-based P-Delta · lateral element mass · 2 m browser mesh target · T3 membrane. Both runs have 16 nodes, 24 frames, 6 triangles and 72 free DOFs. The browser applies 1e-12 diagonal regularization. Native uses none.

Input SHA-256 `14b126c4898bc0c444ca56b4fbe2d5ffb3c251376d45a75ac474c71850b59654`

## Reactions

Global axes, base moments about the origin. Each row compares signed values.

Location | Component | Browser | Native | Absolute difference
---|---|---:|---:|---:
Base | FX N | -3.540001625169E-12 | -1.549871342377E-12 | 1.9901E-12
Base | FY N | -6.000755448099E-14 | 1.679600902804E-12 | 1.7396E-12
Base | FZ N | 35711.99999973 | 35712 | 2.744E-07
Base | MX N·m | 18835.29464596 | 18835.29464609 | 1.2878E-07
Base | MY N·m | -23212.80708489 | -23212.80708507 | 1.813E-07
Base | MZ N·m | -0.002946719467646 | -0.00294671947337 | 5.7234E-12
P0 | FX N | 1630.023391879 | 1630.023391894 | 1.4998E-08
P0 | FY N | 0.276477389255 | 0.2764773892562 | 1.2054E-12
P0 | FZ N | 11978.6197245 | 11978.6197246 | 9.4769E-08
P0 | MX N·m | 2.400792182456 | 2.400792182471 | 1.5164E-11
P0 | MY N·m | 2.634336936021 | 2.634336936049 | 2.7401E-11
P0 | MZ N·m | 0.09816768070855 | 0.09816768070992 | 1.3693E-12
P1 | FX N | -1629.472382805 | -1629.47238282 | 1.4998E-08
P1 | FY N | -0.2714533514546 | -0.2714533514549 | 3.198E-13
P1 | FZ N | 11967.88678642 | 11967.88678652 | 9.9179E-08
P1 | MX N·m | 2.851716671177 | 2.851716671194 | 1.7022E-11
P1 | MY N·m | -2.689486524912 | -2.689486524936 | 2.4314E-11
P1 | MZ N·m | -0.1853739786651 | -0.1853739786669 | 1.8583E-12
P2 | FX N | -0.2490071815627 | -0.2490071815611 | 1.5874E-12
P2 | FY N | -0.2748148826914 | -0.2748148826917 | 3.2085E-13
P2 | FZ N | 5887.587206641 | 5887.587206681 | 4.0286E-08
P2 | MX N·m | 2.851739732597 | 2.851739732614 | 1.7013E-11
P2 | MY N·m | -0.3077269758033 | -0.3077269758029 | 4.5497E-13
P2 | MZ N·m | -0.1853739476018 | -0.1853739476036 | 1.8588E-12
P3 | FX N | -0.3020018926302 | -0.3020018926293 | 8.5754E-13
P3 | FY N | 0.2697908448909 | 0.2697908448921 | 1.1748E-12
P3 | FZ N | 5877.906282162 | 5877.906282202 | 4.0166E-08
P3 | MX N·m | 2.40081529299 | 2.400815293005 | 1.5159E-11
P3 | MY N·m | -0.3280173431395 | -0.3280173431393 | 1.6182E-13
P3 | MZ N·m | 0.09816771177186 | 0.09816771177323 | 1.3689E-12

Largest absolute differences including base totals are 2.744E-07 N and 1.813E-07 N·m.

## Modes

MAC uses mass-weighted horizontal translations matched by point and story. Each pair must have a unique match. Participation is percent of active mass or polar inertia about the active mass centroid.

Browser → native | Browser T (s) | Native T (s) | ΔT absolute (s) | MAC | UX browser / native | UY browser / native | RZ browser / native | Native residual
---|---:|---:|---:|---:|---:|---:|---:|---:
1 → 1 | 0.09514903094479 | 0.095149030944858 | 6.8251E-14 | 1.000000000 | 0.0125773816 / 0.0125773816 | 86.4247768 / 86.4247768 | 0.0963507076 / 0.0963507076 | 7.65E-14
2 → 2 | 0.070632273811762 | 0.070632273811906 | 1.4407E-13 | 1.000000000 | 19.4436192 / 19.4436192 | 0.114251461 / 0.114251461 | 67.5521114 / 67.5521114 | 1.284E-13
3 → 3 | 0.034515640446588 | 0.034515640446598 | 9.8324E-15 | 1.000000000 | 14.8004399 / 14.8004399 | 0.0899304983 / 0.0899304983 | 4.2128357 / 4.2128357 | 2.845E-14
4 → 4 | 0.029370689035253 | 0.029370689035266 | 1.2886E-14 | 1.000000000 | 0.032403046 / 0.032403046 | 11.0746568 / 11.0746568 | 0.0956981065 / 0.0956981065 | 8.741E-14
5 → 5 | 0.023703786277986 | 0.023703786277995 | 8.403E-15 | 1.000000000 | 0.95385125 / 0.95385125 | 0.067389361 / 0.067389361 | 6.01548962 / 6.01548962 | 1.403E-12
6 → 6 | 0.020129924476515 | 0.020129924476524 | 9.0448E-15 | 1.000000000 | 1.94815417 / 1.94815417 | 0.00503698927 / 0.00503698927 | 2.13709499 / 2.13709499 | 1.083E-11

Six-mode cumulative participation is 37.1910% UX and 97.7760% UY. Do not assume six modes are sufficient for spectral demand.

Maximum period difference 1.4407E-13 s. Maximum participation difference 3.2479E-11 percentage points.

Regression thresholds are 1e-6 absolute plus 1e-6 relative for reactions in SI, 1e-6 relative for periods, MAC ≥ 0.999999 and 0.001 percentage points for participation. This comparison covers one synthetic model and six distinct modes. It does not validate full building exports, nonlinear response or design codes.
