# Native operation coverage

Reference target ETABS 22 OAPI. Names describe comparable workflows. The C# surface uses typed IDs and SI units. This registry tracks the current native facade and selected gaps from the architecture specification. It does not certify CSI signature, default or numerical parity.

**Planned** means no callable equivalent. **Implemented** means an operation exists in its own layer. **Integrated** means a path works across layers. **Verified** applies only to the stated check. All analysis remains preview.

| Operation | State and domain input | Public API | UI and persistence | Analytical use and evidence |
|---|---|---|---|---|
| PointObj.GetCoordCartesian, GetCoordCylindrical, GetCoordSpherical | Verified for global m and degrees | PointObj getters | Source inspector, v2 XYZ | Geometry only. EtabsPropertyChecks covers quadrants and singular angles |
| PointObj.GetConnectivity | Integrated for physical endpoints and corners | GetConnectivity returns owners and zero-based local indices | Point inspector, inferred from v2 | No generated mesh IDs or CSI unique names. EtabsPropertyChecks |
| PointObj.GetRestraint, GetDiaphragm, GetAssignments | Integrated for six flags and optional name | PointObj getters | Editor, v2 point | Meshing and FloorRules. EtabsPropertyChecks, Phase6Checks |
| PointObj.SetPosition | Integrated for one global position in m | SetPosition replaces position | Editor, v2 point | Remesh after edit. SessionChecks covers cancellation |
| FrameObj.GetPoints, GetSection, GetAssignments | Integrated for endpoint IDs, section ID and optional settings | FrameObj getters | Frame editor, v2 frame | SessionChecks and AssignmentChecks |
| FrameObj.SetSection | Integrated for one existing section ID | SetSection replaces reference | Editor, v2 section ID | Meshed frame section. SessionChecks includes invalid batch rollback |
| FrameObj.SetReleases, SetEndLengthOffset, SetOutputStations | Integrated subset via FrameAssignments | SetAssignments replaces settings including releases. Pass the complete value | Frame editor, v2 optional settings | AssignedFrame, Recovery. AssignmentChecks checks mechanisms and 3 stations. No value is automatic: 2 stations on an element without load, 9 on a loaded one. Both forms offer automatic or 2 to 10001. EditorRuleChecks, FormChecks |
| FrameObj.SetModifiers | Integrated command subset | Execute with AssignModifiers | Frame editor, v2 factors | Frame scaling. SessionChecks |
| AreaObj.GetPoints, GetProperty, GetAssignments | Integrated for ordered corners, shell section and assignment view | AreaObj getters | Area editor, v2 shell | SessionChecks |
| AreaObj.SetProperty | Integrated for one shell section ID | SetProperty replaces reference | Editor, v2 shell | Check floor and wall compatibility. SessionChecks rejects missing property |
| AreaObj.SetModifiers | Verified for positive membrane and bending scale input | SetModifiers replaces both | Editor, v2 scale fields | SessionChecks checks 0.63 membrane scale on every generated panel and invalid edit rollback. Membrane elements have no bending |
| Edit | Verified for command transactions | Execute, Undo, Redo, ModelChanged | Physical editor and document snapshots | SessionChecks verifies one event per successful batch or history move and stale response rejection |
| Analyze.RunAnalysis | Integrated for an injected solver and named case | Async RunAnalysis returns a versioned study or null for superseded work | Physical editor, transient output | SessionChecks and AssignmentChecks. Cancellation propagates |
| Results.FrameForce | Verified for axial cantilever | FrameForce by ObjectId on current linear static or story P-Delta study | Programmatic station query, transient | [Evidence](ADR-011-Modules.md). Local axes, m, N, N m. No modal or spectrum station claims |
| FrameObj.AddByCoord, AreaObj.AddByCoord | Integrated plan subset. Global XY in m at the selected story | Execute accepts the PlanDrawing.Create batch. No CSI signature wrapper | Left drawing toolbar, plan and precision tools, rectangular floors, vertical columns and walls, v2 | BlankModelChecks verifies shared endpoints, four triangles, undo and rollback. No crossing splits |
| File.NewBlank | Integrated. Base and uniform levels | BlankModel.Create with positive height in metres | Startup, New, Open and Save as | Empty drafts round-trip. Empty mesh analysis blocked |
| FrameObj.SetLoadDistributed, AreaObj.SetLoadUniform | Planned for general editable loads | Source queries only | Source inspector retains records | Imported values do not create new native load behavior |
| LinkObj, CableObj, TendonObj | Planned analysis support | No callable solver assignments | Link input validation only | PhysicalChecks rejects links with MS1203. Cable and tendon unavailable |
| PropMaterial, PropFrame, PropArea | Implemented data and references | Snapshot.Definitions | Existing definitions and import | Section lookup in meshing. Full property editing pending |
| LoadPatterns, LoadCases, RespCombo | Integrated subset | Typed cases and CaseRegistry outside facade | CLI case batch, separate file | Phase6Checks. No general editable case database |
| PointElm, FrameElm, AreaElm | Planned dedicated queries | Native mesh ownership and recovery available | Member inspection | PhysicalChecks covers split ownership |
| Story, GridSys, GroupDef, ConstraintDef, SelectObj | Partial data and UI only | No general service suite | Story metadata and editor selection | FloorRules supports restricted diaphragms |
| Design, File, View | Partial host workflows | Separate elastic screen and file adapters | Desktop and CLI | No code compliance claim |
| Definition commands | Integrated for materials, frame and shell sections, links, diaphragms, grids, groups and stories | Execute with Define, RenameDefinition or DeleteDefinition | Define forms for all but links. Optional fields in the physical document | DefinitionChecks covers rename, swap, delete, undo and section factors. A rename changes only the displayed name, see ADR-016 |
| Joint springs and mass, openings, directional shell modifiers, shell axes, semi-rigid diaphragms | Implemented as data | Execute with the matching command | Forms for shell modifiers and semi-rigid diaphragms only. Optional fields in the physical document | Joint springs, joint mass and shell axes are analysed. Openings and semi-rigid floors need the automatic mesh. Directional shell modifiers give MS1203. DefinitionChecks |
| Automatic mesh, quad shells, openings and semi-rigid floors | Integrated as preview for the whole model at one element size in m | DefineMesh. MeshSummary.Describe | Analyze, Automatic Mesh Settings and Mesh Report. Version 3 files | QuadChecks, MeshChecks and FactorChecks. Openings and semi-rigid floors need the mesh. No settings per object. Not compared with gmsh or ETABS |
| ETABS text exchange | Integrated for stories, materials, rectangular sections, shells, diaphragms, joints, frames, areas, patterns and mass source | E2kExporter and E2kImporter in Persistence. Units N or kN with m or mm | File menu, report window and CLI `--export-e2k`, `--import-e2k` | E2kChecks covers round trip, units, reports and rejections. E2kSavedFileChecks covers ETABS 22.7 spellings with invented data. No exported file has been opened in ETABS 22. Most loads and cases, openings, groups, springs, offsets and partial fixity do not transfer |
| Geometry editing: merge, align, divide, join, extend, trim, reverse, split, chamfer | Integrated as commands in global m | Execute with the matching command | Edit forms. Results save in version 2 or 3 files | GeometryEditChecks covers undo, repeatability, closed-form areas, a cantilever period and rejected edits. Dividing a column creates joints between stories, which text export rejects |
| GeometryCheck and ObjectFilter | Implemented | Application queries | Select by Properties form. The check has no form | GeometryEditChecks |
| Replicate (linear, radial, mirror, stories), extrude, draw on grid, building template | Integrated as commands in global m and degrees | Execute with the matching command. BuildingTemplate.Create | Edit and Draw forms. The template has no form | ModellingHelperChecks compares periods of five rigid copies with the original to 1e-7 relative, and checks skips, weights and counts. Not compared with ETABS |
| Object stack and similar stories | Implemented as queries | ObjectStack.Below, SimilarStories | Select menu for the stack. Similar stories has no mode switch | ModellingHelperChecks. An edit repeats only when the caller applies it to each counterpart |
| One diaphragm name on several floors | Verified | Same name on points or floors | v2 point and floor | Each level acts as its own rigid body. ModellingHelperChecks compares with separate names |
| Point, frame, area and diaphragm loads, uniform load sets, mass from loads | Integrated for linear static cases in N and m | Execute with the Assign and Define commands. Add, replace and delete act on one pattern and kind. AssignFrameLoadPoints and AssignFrameLoadProfile place rows of loads on many frames as one edit, with distances in m or as fractions | Assign and Define forms for all but diaphragm loads. LoadCompiler and FrameSpan analyse them. Optional fields in version 3 files | AppliedLoadChecks compares reactions with independent resultants and closed forms. LoadChecks covers edits. See [ADR-018](ADR-018-LoadPath.md) for limits |
| Load cases, combinations, spectra and P-Delta options | Linear static and eigen modal cases run together, with nested combinations of every kind. P-Delta stiffness runs with the methods based on mass and on loads. The rest is data | DefineLoadCase, DefineCombination, DefineSpectrumFunction, DefinePDelta | Forms for linear static and modal cases, combinations, diaphragm loads and P-Delta options. Optional fields in version 3 files | RunAll and Results.Tables in the API, All cases and the Result Tables window in the editor. Tables export to CSV. A case that cannot run is listed with its reason. Response spectrum, buckling, nonlinear and Ritz cases cannot run. Not compared with ETABS. CaseRunChecks, PreloadChecks, EditorViewModelChecks. Text exchange covers load sets, uniform gravity loads, linear static cases and linear combinations. LoadChecks |
| Forms, multiple selection, model lock, colour-by, grid lines and support symbols | Integrated in Desktop | Commands above. Session.Unlock | Define, Edit, Draw, Select and Assign menus. Display, Color By | FormChecks, DefinitionFormChecks and EditFormChecks run the view models without a window. The capture harness opens every form in both themes and checks keyboard reach. Mouse picking with Ctrl was not exercised |

## Using the native workflow

```csharp
var model = new StructuralModel(session);
var frame = model.FrameObj.GetIds().First();
var solved = await model.Analyze.RunAnalysis(solver, new LinearStaticCase("Gravity"), token);
if (solved != null)
{
    var response = model.Results.FrameForce(frame, token);
}
```

Serialize edits per session and retain the returned revision when consuming results. A stale query throws InvalidOperationException. Unsupported result families throw NotSupportedException. Unknown frame IDs throw KeyNotFoundException. Prepared source snapshots remain locked.
