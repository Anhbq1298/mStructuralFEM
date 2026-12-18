# Browser regression
The benchmark uses a synthetic three-story frame with one vertical membrane wall per story. The browser worker runs the bundled solver from archive/offline/index.html under offline Chrome. No archived Python or legacy WPF results are substituted. The optional harness uses Python Playwright for test automation only. In a distribution containing the offline engine, run from the project root.

```powershell
archive/development/.venv/Scripts/python.exe archive/verification/browser_reference.py
archive/development/.venv/Scripts/python.exe archive/verification/browser_reference.py --mass
$env:MSTRUCT_REPORT = "$pwd/benchmarks/Reports/Comparison.md"
dotnet test mStructural.sln -c Release
Remove-Item Env:MSTRUCT_REPORT
```

The two JSON baselines contain input and engine hashes. The tests require identical input bytes, counts, coordinates, total mass, gravity and restraint coverage. Support reactions are matched by position and converted to N and N·m. Match modes by maximum mass-weighted MAC using original point and story keys. Reject duplicate matches. The optional report path also writes a sibling .mass.md. Ordinary tests use the committed baseline without launching Chrome.

A frame-only trial hit an empty area audit in the bundled browser. A two-story trial failed ARPACK factorization. The three-story benchmark completes in both stiffness states. Its nodes are all on story planes, so nearest-story projection moves zero mass. These results cannot be extrapolated to the restricted full building or other meshes. No ETABS program was used.

Native-only convergence check with the illustrative spectrum and mass P-Delta gave RX shear 1497.04 N with six modes and 2615.24 N with all 24. RY gave 5556.08 and 5557.41 N. The complete basis captures 100% in both axes. Browser parity covers the first six modes and gravity only.
