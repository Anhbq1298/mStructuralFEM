# Native preview

## Blank startup and drawing

Start with an empty plan at Base and 1 m snap. There are no joints, members, supports or applied loads. The starter has three 3 m stories with concrete, two rectangular frame sections, a slab, a wall and self-weight definitions. Choose New to set the number and uniform height of stories in a separate window. Open accepts .mstructural, supported E2K and old .mstruct truss files. File > Examples has a three-story building and a space truss.

Use the vertical toolbar on the far left. The arrow selects objects. Below it are Point, Frame, Column, Floor and Wall. Hover over an icon for instructions. The pencil opens the coordinate and point-ID tools. The Draw menu and tool list provide keyboard alternatives. The highlighted button indicates the current drawing mode.

Expand Model Explorer to view stories, materials, sections and object families. Use Objects to filter members and Properties to inspect or edit the selection. Drag the divider to resize the panel. The Plan view and 3D view buttons change the same viewport. The 3D base grid is a visual reference at the lowest point elevation. Its spacing adapts to the model extent. It does not control snap spacing.

Choose a level and snap increment in metres. Point takes one click. Frame takes two endpoints. Column goes up one story from a single click. Floor uses opposite corners of an axis-aligned rectangle. Wall uses two base endpoints and rises one story. Coordinates snap to the global XY grid, even when zoomed out and only major grid lines are visible. All stories are shown together. Switch to 3D or use Explorer to distinguish overlapping objects. Esc exits plan drawing. Use the coordinate and ID tools for other positions, sloping members and polygon corners.

The drawing command creates missing joints and reuses unambiguous joints within 1e-9 m on the same story. It does not split crossings or mesh intersections. One undo removes the whole new member and its new joints. Review assigned sections in Properties. New joints start free. Specify supports and review analysis assumptions before running the preview. Empty documents can be saved and reopened without analysis.

Use .NET 10 Desktop Runtime on Windows. Run mStructural.Desktop.exe from the Release folder with all neighboring libraries. In Select mode, left-drag selects, middle-drag navigates and the wheel zooms.

## Trusses

A truss is a model whose frame sections carry axial force only. In Define > Section Properties > Frame Sections, set **Carries** to **Axial force only (truss)**. A general section then needs an area only. Trusses and frames can meet in one model. A bar takes no releases or offsets and cannot carry a floor along its length.

File > Examples > Space truss opens a pyramid of four bars. For a 2 m test bar of 0.002 m² and 200 GPa, lock XYZ at the origin and YZ at the far end, assign 10000 N along X to the gravity pattern and run Gravity. Expect UX = 0.00005 m.

Old .mstruct files open as such models and save as .mstructural. Choose **Options > Theme** to switch between Light, Dark and System. Open windows follow the choice and the application remembers it. System follows the Windows app color preference.

Use **Options > Dock Model Explorer** to move the explorer and properties to either side. Drag the divider to resize them. **Options > Show Model Explorer** hides or restores the panel at its previous width. The status bar shows selection count and form units. On a plan with a grid, the pointer readout shows snapped X and Y and the snap step in metres.

The CLI still accepts a .mstruct path and a .json output path. Joint vectors are flattened XYZ triples in listed ID order. Axial values follow bar IDs. Failure returns 1. Use --sample sample.mstructural to write the example.

## Building study

Both native .mstructural versions open in the read-only study. Use [the version 2 conversion guide](../Verification/PhysicalV2.md) for direct import and migration.
In the editor choose File > Building Study (read only). It runs gravity with six modes, or story-mass P-Delta when that case is selected. Select a mode row to inspect the amplified shape. WPF requests six modes. The building window is read-only. Check cumulative mass before interpreting results.

Use ThreeStory.e2k as the exact input profile. Only whitespace-separated, single-token identifiers, N MM, descending positive story heights above zero, rectangular unmodified frames, vertical four-corner membrane walls, point restraints, lateral element mass and SW gravity are supported. Keep property order as supplied. PDELTA LOAD SW FACTOR 1 defines the gravity factor in either case. The --mass switch selects second-order stiffness. Each frame is one element and each wall uses two triangles. Unknown options fail with diagnostics. The application does not support unrestricted ETABS text exports.

From the published folder with .NET 10 Desktop Runtime installed, run

```powershell
.\Cli\mStructural.Cli.exe ThreeStory.e2k results.json --mass --stability --modes 24 --spectrum Spectrum.json
```

Omit --mass for linear gravity. Use --modes 0 for static only or request 1?32 modes within active mass rank. --stability estimates a story sway factor relative to gravity, excluding local member buckling. Spectrum periods use seconds and accelerations m/s?. Provide SRSS or CQC, a damping fraction, positive scale and optional MinimumBaseShearN. Signed values correspond to positive directional base shear. --limit-pa accepts a positive user elastic limit. This is an end normal stress ratio only. Example spectrum values are arbitrary regression inputs. No construction or design qualification.

## Native buildings
Building Study opens .mstructural and supported .e2k files. A resolved model uses the frozen analytical mesh and its own nodal gravity and mass. The WPF viewer requests six modes. The local regression uses three. Open the [conversion guide](../Verification/NativeSnapshot.md) for the CLI workflow. The archived source's iterative setting is not reproduced by the mass option.

## Member inventory
Open File > Building Study (read only) and select Members. Select frames, beams, columns, braces, shells, floors or walls to isolate them. Filter by label, story or section. Select a detail row to highlight its mesh. Objects count physical assignments and elements count their segments or triangles. Shell includes both membrane and bending formulations.

Export without analysis using `dotnet run --project src/App/Cli -- --members local/TTS_NSS.mstructural local/Members.csv`. Zero-based indices refer to the frame or triangle array as indicated by Family. Verified means source type or section and geometry agree. Inferred means geometry alone is available. Review retains conflicts and inclined or ambiguous shells. A diagonal line with no declared type is an inferred brace. Legacy files lacking physical links count individual mesh elements.

## Physical model editor

You can pan, zoom and inspect objects during analysis. Starting a run cancels an unfinished drawing. Choose a new analysis case if the selected case was removed. Result shapes show the source snapshot in the title.

Use the File menu.

- **Examples > Three-story building** opens the synthetic three-story example with its existing definitions.
- **Open** accepts a version 2 .mstructural document or the supported E2K text profile. [Migrate version 1 files](../Verification/PhysicalV2.md) before editing. Imported subdivisions and prepared models open locked.
- **New Model** starts without geometry. Review its sections before analysis.

Select a row or pick an object in the view. Filter by label, story or type. Press Esc to leave a plan drawing tool first. In Select mode, drag the left mouse button to the right for a solid box that selects only fully enclosed objects. Drag to the left for a dashed crossing box that also selects intersected objects. Hold Ctrl when starting the drag to add to the selection. Esc cancels the box. Shift-drag pans. Middle-drag or Alt-drag orbits in 3D and pans in plan. The wheel zooms. Fit resets pan and zoom. Plan projects the whole model onto XY, so choose coincident points by story in the dropdowns.

1. Choose **Point**, give it a unique label on its story, enter global X, Y and Z in the display units, set any translation and rotation locks and apply. The story does not set the Z coordinate.
2. Choose **Frame** and pick I and J in order. For **Floor** or **Wall**, pick three or four corners around the perimeter. You can also select the point labels and stories from the property fields. Leave L at Triangle for a three-corner area. Choose the object story and a compatible section, enter a label and apply. Esc returns to selection. The chosen model must already define the required section family.
3. Select a frame to edit its section, design role, local axis angle, stiffness multipliers or frame assignments described below. Select an area to assign a shell section and uniform membrane and bending modifiers. A membrane has no bending stiffness. Apply validates the whole submission. Changing selection discards unapplied values.
4. Use **Undo** or **Redo** for a whole applied edit. Ctrl+Z and Ctrl+Y operate on document history outside text fields. Delete incident objects before deleting a connected point. A failed submission leaves the document, history and existing results intact. Delete acts on the highlighted objects. Clearing the selection leaves the inspected row visible. Editing or undoing another change keeps the selection empty. If an edit was applied but the view failed to update, choose **Retry refresh**. This reloads the current model without repeating the edit. Delete, Undo and Redo are off while results lock the model.
5. Choose gravity only, gravity with six modes, story-mass P-Delta with six modes, or a linear static case of the model. Gravity runs use the self-weight and assigned loads of the gravity pattern. Frame self-weight acts along the frame. **Run** analyzes the current revision. **Results** opens a snapshot of that analysis. Editing or navigating history invalidates it. Use gravity only for a model without six independent mass directions.
6. **Save as** writes the current file version. E2K sources remain unchanged. Closing a changed model asks whether to save, discard or cancel.

Every 30 seconds the editor keeps a recovery copy of unsaved changes in the local data folder of the user. After a crash the next start lists these copies. Open one and save it under a name, or delete it. The copy of a saved or normally closed model is removed. At most the last 30 seconds are lost.

Results are previews. General section definition authoring and arbitrary planar meshing are outside this editor's scope.

## Frame assignments and results preview

Select a frame. Use Fixed for a tied component, 0 for free, or a positive stiffness in N/m or N m/rad. I and J refer to drawing order. Review both ends together. A free joint degree of freedom still needs structural support. Apply commits one undo step. Save as a physical v2 document.

Offsets in metres locate the clear faces. The rigid factor from 0 to 1 excludes that fraction of the offsets from bending and shear deformation. For rectangles, insertion points run across each row from bottom left (1) through top right (9), with local 2 up and local 3 right. Centroid (10) and shear center (11) coincide. General sections accept 10 only. Stations range from 2 to 10001 and include both clear faces.

```powershell
dotnet run --project src/App/Cli -c Release -- benchmarks/Models/ThreeStory.e2k preview.json --results
```

Read Analysis for the usual output and Results for gravity stations and triangle centroid values. Group by Owner and retain Element for jumps at mesh joints. Distances are in metres from object I. P, V2 and V3 are N. T, M2 and M3 are N m. Shell forces and transverse shear are N/m and shell moments are N m/m. DKT shear is estimated by moment equilibrium. Membrane plate components are zero. Transferred floor loads contribute to station forces. Surface stresses remain unavailable.

## Platform 06 preview

Select a wall or slab in the physical editor. Choose Behavior to change its formulation. Applying a change creates or reuses a section with a suffix such as -ShellThick. Other members retain their sections. MITC3 includes transverse shear. ShellThin uses DKT. Decks require Membrane. The shell elements supply no drilling stiffness.

For a floor, enter a unique Rigid group name per level or leave it blank. Matching floor names tie their corner nodes. PointObject.Diaphragm can also assign individual points by API. Use at least two distinct coplanar points with free UX, UY and RZ. The vertical motion and tilts remain independent. Prepared imports are locked.

A membrane floor passes its weight and its assigned vertical load to the beams and walls along its edges. Choose the way in the shell section. One-way spans along local axis 1 of the floor. Two-way needs a rectangle with supports on all edges. Direct puts the load on the corners. Without a choice each supported pair of opposite edges receives the same load. An edge inside a deck may have no beam, and its load then goes to the joints at its ends. The mesh report lists these floors. Mass stays with the corners of the floor.

### Run a case batch

In the published preview directory run

```powershell
./Cli/mStructural.Cli.exe ThreeStory.e2k MyCases.json --cases Phase6.cases.json
```

Use the sample as a separate case file for this exact model. Case names must be unique. Use a zero-based mesh Node index for each joint load. Fx, Fy and Fz are in N and Mx, My and Mz in N m, all global. Gravity scales the input vertical loads in LinearStatic. Use 0 for a lateral-only load. PDelta uses fixed story mass geometric stiffness with the reference gravity and optional joint loads. StorySway estimates the elastic sway multiplier. Modal and ResponseSpectrum include gravity results for the underlying study. Read Peaks for the spectrum estimates.

Combinations reference distinct LinearStatic or PDelta responses from the same batch. Each term has a signed Factor. Lower and Upper are componentwise bounds. LinearAdd returns the same signed sum twice. Envelope takes the smallest and largest terms. Range sums negative and positive contributions separately, including zero. AbsAdd and SRSS return symmetric bounds on absolute sum and root sum of squares. Bounds need not occur simultaneously. Combining responses does not solve a new geometric state. No nested combinations or signed superposition of modal or spectrum peaks.

## Inspect ETABS 22 properties (preview)

Open the enriched document. Select an object and switch between **ETABS source (read only)** and **Native preview settings**. Source assignments describe the export. The prepared model controls the analysis.

For an existing prepared model with a matching source hash, use new output filenames in PowerShell.

```powershell
.\mStructural.Cli.exe --attach-etabs 'model.$et' prepared.mstructural enriched.mstructural
.\mStructural.Cli.exe --properties enriched.mstructural properties.json
```

Attachment requires the original UTF-8 N/mm export. The JSON includes typed data, linked records and a subset of ETABS getter outputs in m, N, Pa and degrees. Missing outputs are unknown. Review repeated load warnings against their source lines before combining contributions. Keep both files private.
