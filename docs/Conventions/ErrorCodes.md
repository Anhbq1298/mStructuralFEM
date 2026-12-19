# Preview diagnostics

Use `NativeBuilding.Validate(building, token)` for full snapshot validation. Use `MemberCatalog.Inspect(building, token)` for membership and orientation checks. Its Members may be incomplete when Validation.IsValid is false. Never analyze a partial catalog.

Each Diagnostic contains a stable code, severity, ObjectRef and message. Use the code for program logic. The location records kind, label, story where known, and an optional ObjectId. Version 1 carries no persistent GUID. MemberId identifies a row by family, label and story within that snapshot. DocVersion is a distinct type for future sessions.

| Code | Severity | Location and suggested action |
|---|---|---|
| MS1000 | Error | File envelope. Check JSON, version, SI units and checksum against an intact copy. |
| MS1001 | Error | Model or point. Check required collections, label uniqueness within the story, coordinates and restraint bits. |
| MS1002 | Error | Frame. Check ID, span, endpoints, dimensions, modifiers and material. |
| MS1003 | Error | Shell. Check triangle connectivity, area, thickness, modifiers and material. |
| MS1004 | Error | Document. Supply a single ownership map through Members or prepared Input. |
| MS1005 | Error | Physical object or element. Check joint references, section metadata and unique ownership of each element. |
| MS1006 | Error | Prepared input or story. Check source data and ascending finite story elevations. |
| MS1007 | Error | Prepared input or point. Check nodal mass, gravity, active equation numbering and declared diagonal corrections. |
| MS1008 | Error | Point. Reconcile equation assignments with restraints and loaded vertical degrees of freedom. |
| MS1100 | Info | Verified. Declared role or section agrees with orientation. |
| MS1101 | Info | Inferred. Geometry supplies the role without a recognized assignment. |
| MS1102 | Warning | Section conflict. Check the physical and mesh section assignments. |
| MS1103 | Warning | Check geometry. Review conflicting, mixed, inclined shell or degenerate orientations. |

## Physical documents

| Code | Severity | Location and suggested action |
|---|---|---|
| MS1104 | Info | Explicit frame orientation overrides the geometric design role. |
| MS1200 | Error | Supply all required collections, unique typed IDs and unique labels per story. |
| MS1201 | Error | Check material, section, story or load-pattern definition values and references. |
| MS1202 | Error | Check points, frame endpoints, modifiers, area topology, orientation and compatible section family. |
| MS1203 | Error | Unsupported analysis behavior, result screening, mass option or down-conversion. |
| MS1204 | Error | Review migration conflicts, choose a fresh destination or regenerate imported mesh preparation. |
| MS1205 | Error | The automatic mesh cannot be made. Merge joints that almost touch, simplify the outline or the lines in it, or change the element size. |
| MS1206 | Error | Correct the load, load set, case, combination, spectrum or mass source definition. |
| MS1300 | Error | Unknown command, locked preparation, referenced point, duplicate geometry or missing edit target. Check the selection and object links. |
| MS1301 | Error | Document changed while validating the proposed edit. Review the current version and submit again. |
| MS1302 | Error | Unlock the model before editing. Its results then become stale with the next edit. |
| MS1501 | Error | Release set allows internal rigid motion. Review the two ends together. |
| MS1502 | Error | Invalid spring, offset, insertion, output count or version for frame settings. |
| MS1601 | Error | Review diaphragm names, joint restraints, elevations and rectangular membrane supports. |
| MS1602 | Error | Review MITC3 material, thickness and bending stiffness. |
| MS1603 | Error | Check case names, terms, nodal indices, active equations, mode counts and factors. |
| MS1604 | Error | Review the shape, material, thickness and stiffness factors of the four-node shell. |
| MS1605 | Error | Register a formulation for this kind of element in the element catalog. |

Errors block Read, Save and strict classification within their respective scopes. Warnings mark members for review and never alter stiffness, load or mass. A malformed or untrusted envelope raises InvalidDataException with MS1000 before model checks. Missing prerequisite data can prevent dependent checks. Cancellation raises OperationCanceledException. File system errors keep their original exception types.
