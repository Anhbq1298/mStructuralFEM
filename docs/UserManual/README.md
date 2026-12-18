# Native preview
Use .NET 10 Desktop Runtime on Windows. Run mStructural.Desktop.exe from the Release folder with all neighboring libraries. Select Run to analyze the pyramid. The bottom pane lists joint displacement in m and reactions in N. Shape toggles dashed displacement with an adaptive scale. Drag to orbit, Shift-drag to pan, wheel to zoom.

New starts empty. Joint adds a point at the origin. Select each object, enter coordinates, lock translations and enter signed loads, then **Apply changes** before changing selection or running. Bar initially connects the first available pair. Edit I and J to change endpoints. Use positive E in Pa and area in m². Delete incident bars before removing a joint. For a 2 m test bar lock XYZ at the origin and YZ at the far end. With default properties and Fx = 10000 N expect UX = 0.00005 m. No bending, rotational restraints or self weight.

Save As creates a .mstruct file. Overwrites keep a .bak copy. Model edits autosave to %LOCALAPPDATA%/mStructural.Native. Use one instance at a time. Recovery is offered after an interrupted session. Version 1 stores only geometry, assignments and loads with a checksum. Results recompute on demand. Theme and panel layout are local preferences. Older desktop files require separate conversion.

CLI accepts a .mstruct path and a .json output path. Joint vectors are flattened XYZ triples in listed ID order. Axial values follow bar IDs. Failure returns 1. Use --sample sample.mstruct to write the example.

## Building study

Both native .mstructural versions open in the read-only study. Use [the version 2 conversion guide](../Verification/PhysicalV2.md) for direct import and migration.
On the ribbon choose Demo for the included three-story study. E2K opens an input for linear gravity and P-Delta opens one for the story-mass approximation. Select a mode row to inspect the amplified shape. WPF requests six modes. The building window is read-only and independent of the truss model. Check cumulative mass before interpreting results.

Use ThreeStory.e2k as the exact input profile. Only whitespace-separated, single-token identifiers, N MM, descending positive story heights above zero, rectangular unmodified frames, vertical four-corner membrane walls, point restraints, lateral element mass and SW gravity are supported. Keep property order as supplied. PDELTA LOAD SW FACTOR 1 defines the gravity factor in either case. The --mass switch selects second-order stiffness. Each frame is one element and each wall uses two triangles. Unknown options fail with diagnostics. The application does not support unrestricted ETABS text exports.

From the published folder with .NET 10 Desktop Runtime installed, run

```powershell
.\Cli\mStructural.Cli.exe ThreeStory.e2k results.json --mass --stability --modes 24 --spectrum Spectrum.json
```

Omit --mass for linear gravity. Use --modes 0 for static only or request 1?32 modes within active mass rank. --stability estimates a story sway factor relative to gravity, excluding local member buckling. Spectrum periods use seconds and accelerations m/s?. Provide SRSS or CQC, a damping fraction, positive scale and optional MinimumBaseShearN. Signed values correspond to positive directional base shear. --limit-pa accepts a positive user elastic limit. This is an end normal stress ratio only. Example spectrum values are arbitrary regression inputs. No construction or design qualification.

## Native buildings
Study opens .mstructural or supported .e2k files. P-Delta opens the same formats with the mass-based drift correction. A resolved model uses the frozen analytical mesh and its own nodal gravity and mass. The WPF viewer requests six modes. The local regression uses three. Open the [conversion guide](../Verification/NativeSnapshot.md) for the CLI workflow. The archived source's iterative setting is not reproduced by the mass option.

## Member inventory
Open Building study > Study and select Members. Select frames, beams, columns, braces, shells, floors or walls to isolate them. Filter by label, story or section. Select a detail row to highlight its mesh. Objects count physical assignments and elements count their segments or triangles. Shell includes both membrane and bending formulations.

Export without analysis using `dotnet run --project src/Hosts/Cli -- --members local/TTS_NSS.mstructural local/Members.csv`. Zero-based indices refer to the frame or triangle array as indicated by Family. Verified means source type or section and geometry agree. Inferred means geometry alone is available. Review retains conflicts and inclined or ambiguous shells. A diagonal line with no declared type is an inferred brace. Legacy files lacking physical links count individual mesh elements.

## Physical model editor

On the Physical model ribbon tab choose one of the following.

- **Edit demo** opens the synthetic three-story example with its existing definitions.
- **Edit file** accepts a version 2 .mstructural document or the supported E2K text profile. [Migrate version 1 files](../Verification/PhysicalV2.md) before editing. Imported subdivisions and prepared models open locked.
- **New model** starts without geometry. The template uses the demo stories, materials and frame and wall sections plus a 150 mm thin slab. Review these example properties before analysis.

Select a row or pick an object in the view. Filter by label, story or type. Drag to orbit, Shift-drag to pan and use the wheel to zoom. Fit resets pan and zoom. Plan projects the whole model onto XY, so choose coincident points by story in the dropdowns.

1. Choose **Point**, give it a unique label on its story, enter global X, Y and Z in meters, set any translation and rotation locks and apply. The story does not set the Z coordinate.
2. Choose **Frame** and pick I and J in order. For **Floor** or **Wall**, pick three or four corners around the perimeter. You can also select the point labels and stories from the property fields. Leave L at Triangle for a three-corner area. Choose the object story and a compatible section, enter a label and apply. Esc returns to selection. The chosen model must already define the required section family.
3. Select a frame to edit its section, design role, local angle in radians, stiffness multipliers or frame assignments described below. Select an area to assign a shell section and uniform membrane and bending modifiers. A membrane has no bending stiffness. Apply validates the whole submission. Changing selection discards unapplied values.
4. Use **Undo** or **Redo** for a whole applied edit. Ctrl+Z and Ctrl+Y operate on document history outside text fields. Delete incident objects before deleting a connected point. A failed submission leaves the document, history and existing results intact.
5. Choose gravity only, gravity with six modes, or story-mass P-Delta with six modes. **Run** analyzes the current revision. **Results** opens a snapshot of that analysis. Editing or navigating history invalidates it. Use gravity only for a model without six independent mass directions.
6. **Save as** writes the current version 2 document. E2K sources remain unchanged. Close and choose No at the discard prompt to return to the editor and save.

Results are previews. Section definition authoring, general end-release combinations, automatic membrane floor transfer and arbitrary planar meshing are outside this editor's scope.

## Frame assignments and results preview

Open Physical model > Edit demo and select a frame. Use Fixed for a tied component, 0 for free, or a positive stiffness in N/m or N m/rad. I and J refer to drawing order. Review both ends together. A free joint degree of freedom still needs structural support. Apply commits one undo step. Save as a physical v2 document.

Offsets in metres locate the clear faces. The rigid factor from 0 to 1 excludes that fraction of the offsets from bending and shear deformation. For rectangles, insertion points run across each row from bottom left (1) through top right (9), with local 2 up and local 3 right. Centroid (10) and shear center (11) coincide. General sections accept 10 only. Stations range from 2 to 10001 and include both clear faces.

```powershell
dotnet run --project src/Hosts/Cli -c Release -- benchmarks/Models/ThreeStory.e2k preview.json --results
```

Read Analysis for the usual output and Results for gravity stations and triangle centroid values. Group by Owner and retain Element for jumps at mesh joints. Distances are in metres from object I. P, V2 and V3 are N. T, M2 and M3 are N m. Shell forces and transverse shear are N/m and shell moments are N m/m. DKT shear is estimated by moment equilibrium. Membrane plate components are zero. No distributed member loads or surface stresses are included.
