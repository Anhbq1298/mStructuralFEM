# Project archive

These files are retained for reference. Use the [current project guide](../README.md) for setup and commands.

| Folder | Contents and original location |
| --- | --- |
| `development/` | Python server, solver source, build scripts, tests, examples, validation reports, ZIPs, caches and virtual environment removed from the offline workspace. Paths inside this folder mirror their original locations. |
| `releases/` | Versioned README files from the project root. Commands and paths reflect their original releases. |
| `verification/` | Historical V2.9.1 run log, test log and verification data from the project root. |
| `legacy/` | The original root-level `build_sample.py` requires missing `examples/check291*` outputs. The previous jobs module was backed up as `.venv/jobs_before_organization.py`. |
| `migration/` | One-time scripts and screenshots from the web conversion, previously in `.venv/`. The scripts assume earlier directory layouts and may overwrite source files if rerun. |
| `performance/` | TTS NSS benchmark outputs, profiles and the one-time optimization script. The three-mode coarse linear runs with cProfile took 74.4 s before and 24.2 s after. The unprofiled P-Delta run took 29.2 s. These are local measurements. Do not rerun the source transformation. |

The application does not load files from this folder. Keep the migration scripts for inspection only.

## Former desktop solution
desktop/, desktop-tests/ and mStructural.slnx belong to the previous C# and Python application. Its sample resource path was adjusted to the archive layout. Historical README paths may be outdated. Keep the reference source, bridge and local virtual environment isolated from the current application. The verification/Reference harness runs the archived application headlessly. ExportInputs.py and CompareNative.py are one-time compatibility and regression tools. See ../docs/Verification/NativeSnapshot.md.

## Restoring development tools

For an offline-only rebuild, work directly in `archive/development`. The builder and packager locate the live frontend two levels above this directory. Use these commands with the development Python environment and cached browser dependencies.

```powershell
python tools/build_browser.py
python -m unittest discover
node tests/test_ui_policy.cjs
python tests/browser_reference.py browser default off mass iterative
python tests/check_refinement.py
```

The regression check compares new files under `.venv/refined/browser` with the preserved offline files under `.venv/parity/browser`. After reviewing the results, copy the new refinement.json into validation, update the report and run `python tools/package_windows.py`. For a new desktop comparison, run `python tests/browser_reference.py native default off mass iterative` and `python tests/compare_browser.py` using the same environment.

The [development guide](development/README.md) assumes the original root layout. To work in a separate directory, copy the active index.html, frontend and engine there, then merge the contents of development into that directory, including engine/bridge.py. Recreate the virtual environment for the new path if needed. The archived environment includes the original numerical comparison data under .venv/parity and .venv/browser-ref.
