# mStructuralFEM: WPF forms specification

Version 1, 19 Dec 2026. Companion to `MASTER_PROMPT.md`, which owns the domain model, solver, phases, decisions (D1 to D10) and rules. This file covers only presentation: form architecture, global dialog behaviour, shared controls and the per-form specifications. It does not repeat the core architecture.

Only Eurocode is supported for now (MASTER_PROMPT D7): no selector offers another code, and the National Annex is a parameter. Forms follow the publicly documented ETABS workflows. Read the matching page of the public ETABS help before building a form, describe its controls and defaults in your own words, and record every intentional difference.

---

## 1. Repository baseline (commit `e5033bb`)

Build on what is there; do not add parallel infrastructure.

| Fact | Consequence |
|---|---|
| `src/Presentation/Desktop` targets `net10.0-windows`, WPF, with WPF-UI (Fluent), CommunityToolkit.Mvvm, Microsoft.Extensions.DependencyInjection, AvalonDock and Fluent.Ribbon referenced | Use WPF-UI controls and themes, CommunityToolkit.Mvvm for ViewModels and commands, DI for `DialogService` and `FormRegistry`, AvalonDock for dockable panels. Keep the menu bar the editor already has; do not add a ribbon. |
| Only two XAML files (`App.xaml`, `PhysicalEditor.xaml`); much UI is built in C# (`PropertyEditor`, `MemberPanel`, `PhysicalEditor.*` partials); one generic field-list form (`PropertiesViewModel`, `PropertyField`) edits every object | Replace the generic form progressively with dedicated Views. Delete `PropertyEditor` and the generic field list when their last use has moved. Do not keep both paths permanently. |
| `BannedSymbols.Dialogs.txt` bans `MessageBox` (WPF, WinForms, WPF-UI) | Confirmations, dependency warnings and errors use Desktop views and inline validation, never message boxes. |
| Design tokens, components and interaction rules exist in `docs/DesignSystem` | Theme and spacing come from there; do not create new `Light.xaml`/`Dark.xaml` if the existing theme setup covers it. |
| `UiTestHarness` partials exist for Shell, PhysicalEditor and BuildingWindow | Extend them for form acceptance checks (§7). |
| Desktop `AGENTS.md`: dialogs live in views, analysis stays off the dispatcher, both themes and focus are verified | These remain binding. |
| Desktop references Solver directly | Forms must still change the model only through Application commands. |

---

## 2. Presentation architecture

### 2.1 One View per form

Every engineering form has its own View. No universal Assign dialog, no giant ViewModel.

```
<FormName>/
 ├── <FormName>View.xaml (+ .xaml.cs, view-only behaviour)
 ├── <FormName>ViewModel.cs
 ├── <FormName>Draft.cs        only if needed
 ├── <FormName>Validator.cs    only if it adds checks the Application command does not already make
 └── <FormName>Preview.cs      only if the form has a preview
```

No engineering calculation in code-behind. No validation duplicated from Application commands; the View shows the command's diagnostics.

### 2.2 Shallow shared base classes (D5)

```
DialogViewModelBase : ObservableObject
 ├── DefinitionManagerViewModelBase
 ├── DefinitionViewModelBase
 ├── AssignmentViewModelBase
 │    └── LoadAssignmentViewModelBase
 ├── ObjectInformationViewModelBase
 ├── AnalysisCaseViewModelBase
 └── ResultDisplayViewModelBase
```

At most two levels below `DialogViewModelBase`. Point/Frame/Area variants of the assignment base are added only when two or more forms of that family exist and share code. Base classes hold lifecycle, shared commands, selection tracking, validation display, OK/Apply, model lock, unit conversion, definition refresh and error reporting. Form-specific fields and engineering behaviour are composed, not inherited.

Visual reuse uses `UserControl`, `ControlTemplate`, `DataTemplate`, `ContentControl` and shared resource dictionaries, not inherited XAML trees.

### 2.3 Services

- `FormRegistry`: one descriptor per form (ID, display name, menu path, View type, ViewModel type, compatible object kinds, required capability, modal or modeless, default size, help reference, shortcut). The registry is the master form index.
- `DialogService`: opens forms from descriptors. No switch statement in the main window.
- `SelectionService`: current selection and change notifications from the viewport.
- `UnitDisplayService`: display units; stored values stay SI.

A descriptor whose required capability is missing is not registered, so its menu item does not appear (§6).

### 2.4 Folders

Inside `src/Presentation/Desktop`, not a new project:

```
Framework/   Dialogs, ViewModels (bases), Selection, Services
Views/       Define/<Family>, Assign/Point|Frame|Shell, Assign/Loads/Point|Frame|Shell,
             Information/Point|Frame|Shell, Analyze, Display
Controls/    Selectors, Editors, Tables, NumericInputs
Previews/    Sections, Loads, Supports, Diaphragms, Mesh
```

Create a folder only when its first form is built. One top-level type per file (root `AGENTS.md`). File size is a review trigger, not a reason to split cohesive code.

---

## 3. Global dialog behaviour

### 3.1 Modality

Assignment forms are modeless: the user can change the viewport selection and keep assigning. Definition editors are modal. Managers are modal.

### 3.2 Buttons

| Button | Behaviour |
|---|---|
| OK | Validate draft, selection and model state; run one transactional command; refresh overlays; close only on success. |
| Apply | Same as OK but stays open, keeps the draft, refreshes current-assignment info. |
| Close / Cancel | Discard the uncommitted draft. Never undo earlier successful Applies. |
| Reset | Restore documented draft defaults. Never touches the model. |
| Add New | Open the editor; the new definition ID is created only on commit; refresh the list. |
| Add Copy | Deep-copy the definition data, new ID, unique suggested name; never copy assignments that reference the original. |
| Modify/Show | Open with existing values; keep the ID; commit only after validation. |
| Delete | List dependencies. Unused: confirm. Used: show affected objects and definitions and require replacement or explicit removal. Never leave dangling IDs. |
| Import | Parse, validate, preview conflicts, commit only confirmed valid definitions. |
| Help | Open this form's documentation: field meanings, units, sign conventions, limitations. |

### 3.3 Selection

Show total, compatible and incompatible selected objects. With no compatible object, disable OK and Apply and explain why; keep the dialog open. On selection change, refresh the summary and current values, but never overwrite an edited draft silently. Different values across the selection show as **Mixed**, never as zero or None. A field-level edit changes only that field; untouched Mixed fields stay as they are on each object.

### 3.4 Model lock (D6)

When locked: information dialogs stay available read-only, modification commands are disabled, and an explicit Unlock action says that results become stale. Results are never deleted silently. A dialog that was open when a run completed cannot commit: the lock is checked again when the command commits, not only when the dialog opened.

### 3.5 Transactions

Each draft records the model revision it was loaded from. OK or Apply sends only the fields the user changed, applied to the current snapshot; if another dialog or the API changed one of those same fields since that revision, the command is refused and the dialog reloads with a message. One OK or Apply is one undo step, whatever the number of objects (uses `Session.Execute` with a command batch). If any selected object fails validation, nothing changes (atomic by default); partial application only with explicit user confirmation.

### 3.6 Units and input validation

All numeric input goes through `UnitNumericInput` for force, length, moment, stress, mass, density, translational and rotational stiffness, area load, line load, temperature and angle. Changing display units converts the display, never the stored quantity. Reject NaN, infinity, invalid text, invalid references, unsupported assignments and invalid dimensions with inline messages, not dialogs per keystroke.

---

## 4. Shared controls and previews

Controls, each built once and reused:

| Control | Reused by |
|---|---|
| `MaterialSelector`, `FrameSectionSelector`, `ShellSectionSelector`, `LoadPatternSelector`, `DiaphragmSelector`, `CoordinateSystemSelector` | All forms that pick a definition |
| `DefinitionList`, `EngineeringDataGrid` (add/insert/delete/duplicate rows, copy/paste, keyboard navigation, draft undo) | Managers and table editors |
| `UnitNumericInput`, `DofSelector`, `SixComponentVectorEditor` | Restraints, point force, point displacement |
| `FrameModifierEditor`, `ShellModifierEditor` | Section-level and object-level modifier forms |
| `AssignmentModeSelector` (Add / Replace / Delete), `SelectionSummary`, `ValidationSummary`, `DialogFooter` | All assignment and load forms |
| Previews: `SectionPreview`, `SupportPreview`, `LocalAxesPreview`, `PointLoadPreview`, `FrameLoadPreview`, `ShellLoadPreview`, `DiaphragmPreview`, `MeshPreview` | As named |

Previews are native vector graphics (`DrawingVisual`, `DrawingGroup`, `Geometry`), fed with typed immutable preview data, theme-aware, never mutating the model. Complex previews support zoom, fit, reset, dimension labels and local axes. No screenshots as previews. Previews live in Desktop; the 3D viewport stays in `Rendering/Viewport`.

---

## 5. Main window and menus

Keep the existing editor window and extend it: menu bar (File, Edit, View, Define, Draw, Select, Assign, Analyze, Display, Design, Tools, Help), toolbar, Model Explorer, dockable property inspector, viewport, results panel, database table panel, status bar. Every menu item opens its registered form through `DialogService`.

Layout (owner-reviewed mockup, re-checked against the current window in P0b):

| Area | Content |
|---|---|
| Menu bar | File, Edit, View, Define, Draw, Select, Assign, Analyze, Display, Design, Tools, Help, in ETABS order |
| Toolbar | Select pointer; draw frame, draw area, draw joint; plan and 3D views; at the right, Run and the model lock (D6). Icons from [ICONS.md](ICONS.md), 20 px |
| Model Explorer (left, dockable) | Stories (current story highlighted), sections, load patterns, load cases, combinations, groups; double-click opens the matching form |
| Viewport | Plan, elevation or 3D; a caption with view type, story and elevation (for example "Plan · L03 · Z 10.500"); grid bubbles; draw preview with live length (§5.1) |
| Property inspector (dockable, below or right) | The selected object's key properties (for a beam: section, length, releases, insertion point); edits go through the same commands as the forms |
| Status bar | Story mode (One story, Similar stories, All stories), snap state, cursor X and Y in the current units, unit set |
| Results and database table panels | Docked tabs, shown when results or tables exist |

Target Assign menu (items appear only when their form is registered):

```
Assign
 ├── Joint: Restraints, Springs, Mass, Local Axes, Diaphragm, Constraints
 ├── Frame: Section, Local Axes, Insertion Point, End Offsets, Releases, Modifiers, Auto Mesh, Output Stations
 ├── Shell: Section, Local Axes, Modifiers, Offsets, Auto Mesh, Edge Constraints, Diaphragm, Pier Label, Spandrel Label
 ├── Joint Loads: Force, Displacement
 ├── Frame Loads: Point, Distributed, Temperature
 └── Shell Loads: Uniform, Uniform Load Set, Surface Pressure, Hydrostatic, Temperature
```

Target Edit and Draw menus for geometry editing (P3) and modelling helpers (P4), following ETABS:

```
Edit
 ├── Undo, Redo, Copy, Paste, Delete
 ├── Replicate: Linear, Radial, Mirror, Story
 ├── Edit Points: Move, Merge, Align, Coordinates
 ├── Edit Frames: Divide, Join, Extend, Trim, Reverse Local Axes
 ├── Edit Shells: Add or Remove Vertices, Split, Merge, Chamfer, Divide, Add Opening
 └── Extrude: Points to Frames, Frames to Shells
Draw
 ├── Joint Objects
 ├── Beam/Column/Brace: Draw by points, Quick Draw Beams, Quick Draw Columns, Quick Draw Braces
 ├── Floor/Wall: Draw by points, Quick Draw Floors, Quick Draw Walls, Draw Openings
 ├── Snap Options: grid intersections, points, ends and middles, intersections, perpendicular, lines
 └── Similar Stories (status-bar selector: One Story, Similar Stories, All Stories)
File > New Model: grids, stories and structural template (flat slab, beam and slab, steel deck)
Select > Auto Stack: the selected element and the matching elements on the stories below
```

**Duplicate rule for every helper.** When a replicate, paste or quick draw would place an object on an existing object of the same type at the same location, the existing object and its assignments are kept, the copy is dropped, and the status bar and the command result report how many were skipped (`MASTER_PROMPT.md` §8 P4).

### 5.1 Viewer styling and colours

Lines stay slender while modelling, so that dense models remain readable; weight and colour carry the state, not thickness.

**Default style**

| Item | Style |
|---|---|
| Grid line | 0.5 px dashed, grey |
| Joint | 3 px dot at constant screen size; selected: accent ring |
| Column in plan | 6 px filled square, column colour |
| Frame (beam, column, brace) | 1 px solid in its object-type colour (beam violet, column blue, brace teal) |
| Selected object | Accent colour, 1.6 px dashed |
| Draw preview (rubber band) | 1 px dashed with live length and angle; snap target ringed |
| Shell floor | Grey fill at 14 % opacity, 0.6 px edge |
| Membrane floor (and deck) | Light violet fill, dashed edge, span-direction hatch; shown unmeshed |
| Wall in plan | Coral fill at 25 %, 0.6 px edge |
| Opening | Outline with a cross, no fill |
| Restraints | Symbols in §4 (one link per axis, colour X red, Y green, Z blue) |

Line widths and point sizes are in screen pixels and do not scale with zoom. Extruded view (section shapes) is a separate display option, off while drawing.

**User-defined colours (as in ETABS)**

- **Display colour on definitions:** every material, frame section, shell section and link property has a Display Color field, stored in the model and written to and read from E2K wherever ETABS carries it (`E2K_EXPORT.md`).
- **Color by** (View > Set Display Options): object type (default), section, material, group, story, pier and spandrel label, design D/C ratio (bands < 0.6, 0.6–0.85, 0.85–1.0, > 1.0). The legend shows the active mapping.
- **Options > Colors:** default colour per object type and the background colour, saved as user preferences (not in the model), with Reset to defaults.
- Selection and draw-preview colours always override the colour-by mapping.

---

## 6. Form catalogue by phase

**Rule:** a form is built in the phase that delivers the command and solver capability behind it (phases from `MASTER_PROMPT.md` §8). No form exists for a capability that is not there. Inside a built form, an option whose capability is missing (for example Ritz in the modal case, semi-rigid diaphragm before it is verified) is shown disabled with a one-line reason, never as working.

| UI step | With phase | Forms |
|---|---|---|
| U0 Inventory | P0 | List existing forms and code-built UI, map each to its future View. No code. |
| U0b UI re-analysis | P0b | Main window and the Define Load Patterns, Load Cases and Load Combinations forms: gap list against ETABS and this spec, mockups with the icon set ([ICONS.md](ICONS.md)); owner approval before P1 |
| U1 Infrastructure and viewer | P1a | Bases (§2.2), `FormRegistry`, `DialogService`, `SelectionService`, `UnitNumericInput`, `SelectionSummary`, `ValidationSummary`, `DialogFooter`, `AssignmentModeSelector`, `DefinitionList`; viewer styling and colours (§5.1). Migrate one existing edit (frame section) end to end as the proof. |
| U2 Definitions and assignments | P1a–P1c | Material manager and editor; frame section manager, editor (rectangle and existing general section), calculated properties, section modifiers; shell section manager and editor (membrane, thin, thick; modifiers F11 to V23; gravity distribution D4); every definition with its Display Color; diaphragm manager and editor (rigid); grids, stories (with similar stories) and groups; point, frame and shell information; point restraints; point diaphragm; frame section, local axes (rotation), releases and partial fixity, end length offsets, modifiers, output stations; shell section, modifiers, diaphragm, pier label, spandrel label |
| UX File exchange | P2, then every phase | Import E2K with its import report; Export to ETABS (E2K) with its export report; each phase adds its records to both |
| U-Edit Geometry editing | P3a–P3d | Edit menu forms (§5): move, merge, align, edit coordinates; divide, join, extend, trim; shell vertices, split, merge, chamfer, divide, opening; selection forms |
| U-Draw Modelling helpers | P4 | Draw menu tools and forms (§5): quick draw, draw by snapping, snap options, replicate (linear, radial, mirror, story), similar stories, extrude, new model templates, auto stack selection |
| U3 Loads and cases | P5a–P5c | Load pattern manager (without auto lateral generators); point force; frame concentrated; frame distributed; shell uniform; uniform load set manager, data and assignment; wind diaphragm forces, seismic coefficient (EN 1998-1), notional forces (opened from the load pattern manager and from Assign > Loads); mass source; P-Delta options; load case manager and one editor per case type with every option of `solver/LOAD_CASE_OPTIONS.md` (options not yet runnable shown disabled with their reason); load combination manager and editor |
| U4 Compiler and mesh | P7a–P7c | Automatic mesh settings; frame auto mesh; shell auto mesh with preview (No auto mesh, Mapped, Cookie-cut + maximum size, General quality-optimised all-quad once the D10 element passes its gate); mesh quality summary; point constraint assign (equal DOF first); constraint manager |
| U5 Run and diagnostics | P8c | Run analysis and progress; analysis log and solver debug panel (run stages, summary with eigenvalues below shift, digits-lost table, log export and copy; §7.6) |
| U6 Results and tables | P9 | Result display base and Views that have result data (deformed shape, joint displacements and reactions, frame forces, shell forces and stresses, story drift and shear, base reactions); database tables view; ETABS comparison report; pier and spandrel force views once force aggregation exists |
| U7 Dynamic and geometric | P10a–P10d | Modal results (shapes, participation); response spectrum function manager and editor; response spectrum, buckling and P-Delta results |
| Later, each with its capability | P11, P12 or a new phase | Design forms; point springs and spring matrix; point mass; point and shell local axes beyond rotation; frame insertion point; shell offsets; shell edge constraints; shell springs; opening assignment; point displacement load; frame temperature and additional mass; shell pressure, hydrostatic, temperature and additional mass; frame tension/compression limits; frame hinges; nonlinear static results; time history; automatic EN 1991-1-4 wind and EN 1998-1 seismic generators; layered shell; link, spring and coordinate system definitions |

---

## 7. Per-form specifications

Only behaviour that is specific to a form is listed here; everything else follows §3. Field lists are the target; build only the fields whose capability exists in that phase.

### 7.1 Define

**Material manager and editor.** List with search and type filter, showing name, type, grade, standard; double-click opens the editor. Fields: name, type (concrete, steel, rebar, prestressing steel, aluminium, timber, masonry, other), region, standard, grade, weight density, mass density, E, G, ν, thermal coefficient. Changing type refreshes applicable fields; standard and grade load catalogue defaults; manual edits mark the definition customized; isotropic E, G, ν stay consistent; weight and mass density follow the gravity convention. Mechanical, design, nonlinear and time-dependent properties each open their own View when supported.

**Frame section manager and editor.** Filters by material, shape, family. One `UserControl` per shape (rectangular, circular, I/H, channel, angle, tee, RHS, SHS, CHS, box, general; composite and nonprismatic later). Fields: name, material, shape, dimensions, design type, section modifiers. Preview: outline, dimensions, centroid, local axes, insertion points. *Section Properties* opens calculated properties (A, As2, As3, I22, I33, I23, J, warping constant, elastic and plastic moduli, radii of gyration, mass per length). *Set Modifiers* uses `FrameModifierEditor`; section modifiers stay distinct from object modifiers. *Reinforcement* opens the concrete beam or column editor when design exists. OK validates geometry and derived properties.

**Shell section manager and editor.** Categories: slab, wall, deck, mat, general. Fields: name, material, category, modelling type (membrane, shell thin, shell thick; layered through its own editor later), membrane and bending thickness, reference surface, modifiers, **gravity load distribution (D4)**. One-way: direction relative to local axis 1, angle where needed, arrows in preview, supporting edges found at compilation. Two-way: illustrative tributary regions, verified algorithm only. Direct: consistent FE loads. Defaults per D4; incompatible combinations rejected. Distribution applies only to gravity-type surface loads. Modifiers F11, F22, F12, M11, M22, M12, V13, V23, mass, weight via `ShellModifierEditor`, grouped membrane / bending / transverse shear. Preview: thickness, local axes, modelling type, distribution direction, reference surface.

**Diaphragm manager and editor.** List shows name and rigidity. Editor: name, rigid or semi-rigid. Rigid generates in-plane kinematic constraints only; semi-rigid uses the membrane stiffness and generates no rigid constraint. Changing rigidity invalidates compilation. Vector preview of rigid versus deformable floor.

### 7.2 Point assignments

**Point information.** Tabs Geometry, Connectivity, Assignments, Loads, Results. Shows unique name, label, story, coordinates, connected frames and areas, restraints, springs, mass, diaphragm, constraints. Double-click an assignment row opens its editor.

**Restraints.** A 3 × 2 grid in global directions: rows X, Y, Z; columns Translation (UX, UY, UZ) and Rotation (RX, RY, RZ); checked = restrained. Fast restraint buttons change the draft only: Fixed (all six), Pinned (UX, UY, UZ), Roller (UZ only, as in ETABS), Free (none); the button matching the current state is highlighted. Restraint symbol (owner's convention, used in this form, the viewport and point information): one short link per restrained axis, on the negative side of that axis, coloured by axis (X red, Y green, Z blue, matching the axis gizmo), with the same end mark at both ends: translation only = small round pin; translation and rotation = two parallel cross-ticks about 6 px apart; rotation only = small asterisk; free axis = no link. The outer ends of the links are joined into a light base: a tetrahedron for three axes (below), a hairline for two. Strokes are light: links about 0.9 px with round caps, pins about 2.6 px radius, asterisks about 3.6 px, the two ticks about 5 px apart; each link starts about 6 px from the joint; the base outline is a hairline (about 0.4 px) at low opacity. With three restrained axes the links and the joint form a tetrahedron: the two faces toward the viewer (joint–X–Z and joint–Y–Z in the default iso view) are filled at about 16% opacity, the back face (joint–X–Y) and the base at about 4%, all with the same 0.4 px low-opacity edges. In 3D the faces are chosen relative to the camera (the two facing it get the stronger fill), drawn semi-transparent without depth write. In the 3D viewport the link is a thin cylinder, the pin a sphere, the tick a flat disc perpendicular to the axis and the asterisk a camera-facing sprite, all at constant screen size; links follow the joint's local axes when assigned. Apply replaces the restraint.

**Diaphragm assign.** Radio list None plus each diaphragm with its rigidity; *Modify/Show Definitions* opens the manager and refreshes on return, keeping the choice if it still exists. None removes the explicit point assignment; Apply replaces it. Validates story and plane compatibility. Point and shell membership are reconciled by the compiler (`MASTER_PROMPT.md` §6.4). Separate View from the shell diaphragm form; both use `DiaphragmSelector`.

**Constraints (U4).** References to equal, body, beam, rod, plate, local and general constraints as each exists; Add, Remove, Modify/Show Definitions; compiled into explicit equations.

**Later:** springs (K1 to KR3, coordinate system, coupled matrix in its own View, linear / compression-only / tension-only; no silent linearization); mass (M1 to M3, I1 to I3, Add/Replace/Delete; mass is not weight); local axes (coordinate system, rotation, reference direction, Reset to Global, shared geometry service).

### 7.3 Frame assignments

**Frame information.** Tabs Geometry, Section, Assignments, Loads, Design, Results. Shows I/J IDs, length, clear length, story, role, section, material, local axes, releases, offsets, modifiers, mesh, output stations.

**Section assign.** Section list with search and material and shape filters, preview, *Modify/Show Definitions*. Apply replaces the section reference only.

**Local axes.** Rotation angle, advanced reference (later). Reset to Default, Rotate +90°, Rotate −90°, Preview, Apply. Preview shows axes 1, 2, 3. One convention for orientation, loads, releases and results.

**End length offsets.** Automatic from connectivity or user-defined; I offset, J offset, rigid zone factor. Automatic disables the manual fields. Preview physical length, offset zones, clear span. Validate positive clear span and 0 ≤ rigid zone factor ≤ 1.

**Releases and partial fixity.** Table rows P, V2, V3, T, M2, M3; columns End I release, End I spring, End J release, End J spring. Checking Release enables the spring field: 0 = full release, positive = partial fixity. Unchecking restores continuity. Buttons Clear All, Pinned Ends, Release End I Moments, Release End J Moments. Unstable combinations rejected. Preview shows released ends and springs. Condensation only, no small stiffness.

**Modifiers.** `FrameModifierEditor`: A, As2, As3, J, I22, I33, mass, weight. Set All to 1.0, Apply Preset, Reset. Presets are configurable templates and never presented as code-compliant by default.

**Output stations.** Maximum spacing, minimum count, include load discontinuities, include ends. Preview stations. Stations are not mesh nodes.

**Frame auto mesh (U4).** As SAP2000's frame auto mesh: Don't auto mesh, or Auto mesh with any of these ticked: at intermediate joints; at intersections with other frames, shell edges and wall edges; minimum number of segments; maximum segment length. Preview shows the physical frame and the analytical segments with their nodes; shared nodes with shells are marked. Changes mesh settings only; IDs and loads unchanged.

**Later:** insertion point (cardinal point, centroid, shear centre, I/J joint offsets; distinct from end offsets); tension/compression limits; hinges.

### 7.4 Shell assignments

**Shell information.** Tabs Geometry, Section, Assignments, Loads, Mesh, Design, Results. Distribution type is shown read-only from the section.

**Section assign.** Section list with category filter, search, summary, preview, *Modify/Show Definitions*. Apply changes the section reference and never touches load assignments.

**Modifiers.** `ShellModifierEditor`, same buttons as frame modifiers.

**Diaphragm assign.** Same layout and behaviour as the point form, for shells. Apply commits to compatible shells and refreshes overlays.

**Pier and spandrel labels.** None, existing labels, Add New Label, *Modify/Show Definitions*. Apply replaces the label. Labels group forces and design; they add no stiffness.

**Shell auto mesh (U4, P7b–P7c).** Not available for floors whose shell section is membrane (deck included): those floors are never meshed and pass their loads to the supporting beams and walls (`MESHING.md` §3.5.2); the form says so and stays disabled. Method: No auto mesh (object is one element; only for 3- or 4-sided objects); Mapped (structured quads by divisions along edges 1 and 2, or by maximum size; 4-sided regions only); Cookie-cut + maximum size (cut at intersecting beams, walls and column points, then mapped per region; the ETABS floor default); General (quality-optimised all-quad, any region with openings, P7c; the mesher improves the mesh itself until every element meets the quality targets). Element shape: Quad only, Triangles (not recommended, shows a warning about membrane stiffness). Size: maximum element size, or use the global setting. Options: share edge nodes with adjacent objects (always on for native meshes), cut at points (on a floor this adds analysis-only partition lines through aligned column points, `MESHING.md` §3.5.1), cut at lines, refine at hard points (columns, wall ends, opening corners; on). *Generate Preview* never modifies the model and shows the mesh with a summary: element and node counts, a quality histogram (corner angle, aspect ratio, scaled Jacobian) and the share of elements meeting every target. There is no list of bad elements for the user to fix; the only messages are geometry warnings that name the objects causing them (for example two lines too close together). Methods and shapes whose element or algorithm is not in place are disabled with the reason.

**Automatic mesh settings (U4).** Analyze menu, modal. Global maximum element size for floors and for walls, default floor and wall method, default element shape, merge tolerance, size gradation, refine factor at hard points; an Advanced section holds the quality targets the mesher works to (corner angles, aspect ratio, scaled Jacobian, warping, `MESHING.md` §5). Object assignments override these.

**Later:** local axes beyond rotation (with one-way direction shown); offsets (mid, top, bottom, user); edge constraints (consistent interpolation constraints, never automatic links between unrelated objects); springs (distributed stiffness, total preserved under refinement); opening (no stiffness, mass or weight; warn about incompatible assignments).

### 7.5 Load definitions and cases

**Wind load, diaphragm forces (U3, P5b).** Pattern; table Story | Diaphragm | Fx | Fy | Mz | X | Y (global, kN and kN·m); point of application: centre of mass, geometric centre or user X, Y; distribution to joints is mass-weighted (D9) and shown read-only, not as an option. Preview of the chosen story: diaphragm outline, physical joints filled, virtual mesh joints hollow, one global arrow per joint sized by its share, and the resultant at the point of application; the caption shows that joint forces sum to the input.

**Seismic load, coefficient (U3, P5b).** EN 1998-1 only. Pattern, mass source, direction X or Y, + and − accidental eccentricity with ratio (default 0.05), base shear coefficient C, vertical distribution linear with height (eq. 4.11; mode shape later), top and bottom story. Computed table Story | z | W | F_i | Mz and the base shear F_b = C × W, all read-only and live.

**Notional load, equivalent horizontal forces (U3, P5b).** Pattern, direction X or Y, gravity patterns with scale factors, φ0 (default 1/200), height h, columns per row m, computed αh, αm and φ, and the story table Gravity | H. Same diaphragm-to-joint rule as wind.

**Define load patterns.** Table Name | Type (Dead, Super dead, Live, Wind, Seismic, Notional, Other) | Self-weight multiplier | Lateral (None, Diaphragm, Coefficient, Notional), with the selected row highlighted. Buttons: Add, Modify lateral load, Delete. Add validates a unique name and never duplicates self-weight (only one pattern with multiplier 1 unless the user confirms); Modify keeps the ID; Delete checks assignments, load sets, cases, combinations and mass sources. *Modify lateral load* opens the manual lateral form that matches the pattern's lateral type (wind diaphragm forces, seismic coefficient or notional, U3).

**Mass source.** Element self-mass, additional assigned mass, specified patterns with multipliers (table). Checks double counting.

**Load case manager and editors.** The manager lists cases with name and type (Add, Add copy, Modify, Delete, Show case tree). The editor's header shows the case name and a type badge. Fields at the top: case type (Linear static, Nonlinear static, Modal, Response spectrum, Buckling), mass source, initial stiffness (zero initial conditions, or stiffness at the end of a nonlinear case), P-Delta (preset P-Delta settings or none, for linear cases). Below: the loads table Load type | Name | Scale factor with Add, Modify, Delete rows. Type-specific groups follow (modal parameters; nonlinear load application, results saved and nonlinear parameters; response-spectrum combination and damping), every field with its ETABS name and E2K keyword in `solver/LOAD_CASE_OPTIONS.md`; options not yet runnable are shown disabled with their reason. Story amplification is never presented as nonlinear equilibrium.

**Define load combinations.** Manager with Add, Add copy, Modify, Delete. The editor: name, type (Linear additive, Envelope, Absolute additive, SRSS, Range additive), and the table Case or combination | Scale factor. Circular references are rejected. *Generate EN 1990* creates the Eurocode combinations (EN 1990 with the National Annex, D7) from the pattern types; generated combinations are marked and can be regenerated.

**Response spectrum function (U7, P10d).** Table period and spectral acceleration, curve preview, Add, Delete, Import, Export; *Generate from Code* with design codes.

### 7.6 Load assignments

All load forms share `LoadAssignmentViewModelBase`: pattern selector, coordinate system where relevant, direction, unit-aware magnitude, Add / Replace / Delete, current-assignment summary, preview. Scope rules from `MASTER_PROMPT.md` §6.6 apply; every form documents its exact replacement scope. Delete disables magnitude fields.

**Point force.** Pattern, coordinate system (Global shows X, Y, Z; local shows 1, 2, 3), F and M components via `SixComponentVectorEditor`. Positive global Z is upward. Add sums with existing force loads in that pattern; Replace replaces them; Delete removes them and keeps displacement loads. Preview arrows and signed values.

**Frame concentrated.** Pattern, force or moment, coordinate system, direction, relative or absolute distance, table of distance and value (Add Row, Insert Row, Delete Row, Clear). Relative distances in [0, 1]; absolute within the physical length. Switching distance type converts only when unambiguous; for frames of different lengths the conversion is rejected. Affects only concentrated frame loads in the pattern.

**Frame distributed.** Pattern, coordinate system, force or moment, direction (gravity, global X/Y/Z, local 1/2/3; projected only when verified). Uniform value and a piecewise-linear table (relative or absolute). State explicitly whether uniform and trapezoidal parts are both active and additive; an inactive part of the draft is never applied. Distances must be ordered. Preview length, ends, positions, magnitudes, direction, resultant and its location. Delete keeps concentrated loads.

**Shell uniform.** A pure load assignment: pattern, magnitude, direction (gravity, global X/Y/Z, local 1/2/3), Add / Replace / Delete. Nothing about distribution appears on this form, not even as read-only text; distribution belongs to the shell section (D4). Gravity positive acts along −Z; global Z positive acts upward; local 3 positive acts along the normal. Delete removes direct uniform loads only and keeps the load set reference, pressure and temperature loads. Apply keeps the form open and refreshes the load display.

**Uniform load set manager (U3, P5a).** Shared manager behaviour; Add Copy copies every row; Delete checks all shells.

**Uniform load set data (U3, P5a).** Set name and a two-column table: load pattern, load value. No direction, distribution, section, object, tributary or mesh columns; values act in gravity. One row per pattern. Spreadsheet paste and keyboard navigation. Changing a set updates every shell that references it.

**Uniform load set assign (U3, P5a).** Radio list None plus each set, summary of the chosen set's rows, *Modify/Show Definitions*. One reference per shell; a new set replaces the reference; None removes it; direct uniform loads stay; the two add. No Add / Replace / Delete options, since the form assigns a reference.

**Later:** point displacement (UX to RZ; settlement; checked against restraints and constraints; never treated as a force); frame temperature (uniform change, gradients local 2 and 3); frame and shell additional mass; shell surface pressure (face, normal direction, never through gravity distribution); hydrostatic (fluid weight, reference elevation, face, no negative pressure above the free surface); shell temperature.

**Analysis log and solver debug panel (U5).** Opens after every run, and from Analyze. Content and text format: `solver/ILL_CONDITIONING.md` §6.

- *Run stages:* DOF map, assemble K, factorize, solve, each marked done, warning or failed; the case's status badge (OK, Warning, Error, Local mechanism, Instability) beside the case name, backend and equation count.
- *Summary:* maximum digits lost with its joint and DOF; number of eigenvalues below shift (should be 0); number of zero or perturbed pivots.
- *Digits of accuracy lost:* table Joint | DOF | X | Y | Z | Digits lost, in the CSI bands (below 6 not listed, 6 to 11 information, above 11 possible instability); no cause column and no connected-object column. Selecting a row highlights the joint in the viewport; *Show mechanism shape* draws the approximate mechanism mode on request.
- *Model check:* only findings that change a result: load or mass on a DOF with no stiffness (an unconnected joint, a joint rotation every member releases, a member released so it cannot carry the load put on it), joints merged within tolerance, possible missing connections; each row names the case, joint, DOF and the load or mass. A DOF or member that carries nothing and is loaded with nothing is not listed.
- *Log:* the full text with a filter (All, Information, Warning); *Export .LOG* writes it as plain text, *Copy text* puts it on the clipboard, so it can be searched by joint or DOF when troubleshooting.
- A case with Instability is marked failed and its results are not shown as valid.

### 7.7 Results display (U6)

`ResultDisplayViewModelBase`: case or combination, step, component, scale, auto scale, options, Apply, Close; never modifies the model. Frame components P, V2, V3, T, M2, M3. Shell forces F11 to V23; stresses S11, S22, S12, principal, top and bottom. Averaged and unaveraged contours; averaged values never replace raw results. Stale results carry a visible warning (`MASTER_PROMPT.md` rule 10).

### 7.8 File exchange (UX)

**Export to ETABS (E2K).** File name; ETABS version (the one the importer reads, ETABS 22 today, read-only until more are supported); units (current model units or a chosen set); scope (whole model; selection is not offered, because a partial E2K does not reopen cleanly); options: keep imported labels (on), write pass-through records from the source E2K (on), include load cases and combinations (on). A summary shows counts per kind (stories, points, frames, areas, definitions, patterns, cases, combinations) and how many items have no exact ETABS equivalent. *Export* writes the file and opens the export report.

**Export report.** Table Item | Kind | Written as | Note, grouped as Exact, Mapped (closest ETABS feature, with what may differ) and Not exported (with the reason). Examples: manual wind diaphragm loads written as ETABS user wind loads (same for rigid diaphragms); seismic coefficient as user coefficient with k = 1; notional as notional patterns; shell element formulation not stored in E2K. Copy and Save as text. The report is saved next to the E2K with the same name.

---

## 8. Acceptance criteria per form

A form is done when its checks pass, not when its XAML renders.

- All forms: no selection, compatible selection, mixed selection, existing values loaded, draft edits, invalid input, OK, Apply, Cancel, Close, selection change while open, undo, redo, model lock, unit change, definition refresh, light and dark themes, keyboard traversal, save and reopen.
- Load forms add: Add, Replace, Delete, assignment scope, sign convention, coordinate transformation, compiled analytical loads, force and moment equilibrium.
- Export adds: import → export → import equality on the benchmark models, byte-identical re-export, and the report listing every mapped or skipped item.
- Diaphragm forms add: assign, replace, remove, shared definition change, point and shell membership, different stories, conflicting membership, rigid kinematics, semi-rigid behaviour when enabled.

Record each form as a row in `Coverage.md` (form, command, domain component, required capability, tests).

---

## 9. Deliverables before building forms

Kept short; no parallel documents.

1. U0 inventory of existing UI (part of the P0 audit).
2. `FormRegistry` descriptors in code: this is the master form index, including menu path, required capability and help reference.
3. Coverage rows per form (§8).
4. A short ADR for D5 (presentation inheritance) and D6 (model lock).

Do not write a separate specification file per form; this document plus the registry are the specification. Module `AGENTS.md` files point here instead of repeating it.
