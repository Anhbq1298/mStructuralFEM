# Editor verification

The Windows Release baseline at 1eb485b passed 91 architecture and 277 verification tests. New assertions in DeleteAndHistoryFollowTheSelectionAndTheLock and ModalCaseNeedsNoLoadsAndKeepsItsOtherOptions failed before the fixes. Check IDs, order, counts, versions, command states and notification counts exactly. For the distributed load, 12 kN/m must give 12000 N/m with zero absolute and relative tolerance. A relative distance of 1.1 is invalid.

## Release evidence

The final Release build had zero warnings and errors. All 96 architecture and 277 verification tests passed. The regression script matched all eight files byte for byte, including the v1 file.

- EditorRuleChecks exercises inspection during a paused solve, cancellation, rejection of concurrent edits, independent editor lifetimes and a failed refresh following an additive load. One 12000 N/m load remained after retry, an absolute error of zero. Undo restored the initial history.
- EditorViewModelChecks covers case rename, unknown choices, switching sources or closing while a shape is pending, an export spanning a unit change, failed saves and releasing the ownership lock after cleanup fails.
- FormChecks and DefinitionFormChecks cover restored units, relative distance validation and modal field availability. LayerRules rejects the deliberately invalid descriptor event.
- Editor, Blank, Forms, Tables, Building and BuildingMembers ran in both themes. The harness produced 170 nonempty PNGs and exercised focus traversal. Reverse Frames originally failed to take focus. Help is now the fallback for bodies without inputs. Representative images were inspected. Full manual shortcut coverage and WPF binding trace review remain open.

## Headless measurements

Windows .NET 10 Release, one warmup followed by 20 samples per operation. A temporary xUnit fixture used BlankModel with only points, sequential GUIDs starting at 1, X = i % 250 and Y = floor(i / 250) metres on the first story. No random seed, solver or assembled equations. Pick one point, select the first 100 in order, open and dispose two restraint forms, alternate R3 on those points in a third form, undo, redo and check ordered IDs. Assignment and history include the explorer rebuild. Times are wall clock milliseconds. Allocation is median process-wide bytes measured with GC.GetTotalAllocatedBytes. P95 is the 19th sorted observation.

| Points | Operation | Median ms | P95 ms | Bytes | Repeat median ms | Repeat P95 ms | Repeat bytes |
|---:|---|---:|---:|---:|---:|---:|---:|
| 1000 | pick | 0.043 | 0.064 | 9136 | 0.060 | 0.089 | 13748 |
| 1000 | forms | 0.267 | 0.308 | 117096 | 0.319 | 0.442 | 154248 |
| 1000 | assign | 3.367 | 6.483 | 2236276 | 4.190 | 25.426 | 2842212 |
| 1000 | undo | 1.480 | 2.249 | 797904 | 1.792 | 6.252 | 1147340 |
| 1000 | redo | 1.480 | 6.927 | 797904 | 1.882 | 5.451 | 1081776 |
| 10000 | pick | 0.050 | 0.073 | 9136 | 0.069 | 0.117 | 9136 |
| 10000 | forms | 1.401 | 2.509 | 117120 | 1.260 | 1.761 | 117620 |
| 10000 | assign | 29.577 | 44.935 | 20533940 | 40.555 | 86.458 | 20587688 |
| 10000 | undo | 16.160 | 33.983 | 7451880 | 14.605 | 32.255 | 7451888 |
| 10000 | redo | 13.982 | 27.794 | 7451472 | 13.813 | 37.104 | 7451900 |
| 50000 | pick | 0.044 | 0.144 | 9832 | 0.040 | 0.071 | 8784 |
| 50000 | forms | 1.815 | 4.258 | 59496 | 1.224 | 11.919 | 59384 |
| 50000 | assign | 87.203 | 127.474 | 97670336 | 84.615 | 140.193 | 97150252 |
| 50000 | undo | 71.925 | 116.904 | 35556800 | 76.336 | 112.914 | 35561952 |
| 50000 | redo | 66.657 | 101.183 | 35560768 | 72.098 | 115.155 | 35561596 |

The first run followed 46e9974. The repeat ran alongside the full suite after the interaction changes. These runs show variability and do not establish a speedup. The largest allocations were in the assignment path. No data-access optimization or cache was added. Separate WPF thread time, result filtering and individual rebuild stages remain unmeasured.
