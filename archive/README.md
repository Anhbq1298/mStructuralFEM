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

## Local source and output snapshots

Open offline/index.html to run the old browser with its sibling frontend/ and engine/ directories. Historical development scripts assume the original layout. For restoration, combine the contents of offline/ and development/ in a separate working directory and recreate the Python environment there.

snapshots/native-94d7093/ preserves the previous local/ models and results, dist/ packages and build/ intermediates. Keep restricted inputs and outputs local. New verification runs write to a fresh local/ directory in the project root.
