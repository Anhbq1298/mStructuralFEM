# Native preview
Use .NET 10 Desktop Runtime on Windows. Run mStructural.Desktop.exe from the Release folder with all neighboring libraries. Select Run to analyze the pyramid. The bottom pane lists joint displacement in m and reactions in N. Shape toggles dashed displacement with an adaptive scale. Drag to orbit, Shift-drag to pan, wheel to zoom.

New starts empty. Joint adds a point at the origin. Select each object, enter coordinates, lock translations and enter signed loads, then **Apply changes** before changing selection or running. Bar initially connects the first available pair. Edit I and J to change endpoints. Use positive E in Pa and area in m². Delete incident bars before removing a joint. For a 2 m test bar lock XYZ at the origin and YZ at the far end. With default properties and Fx = 10000 N expect UX = 0.00005 m. No bending, rotational restraints or self weight.

Save As creates a .mstruct file. Overwrites keep a .bak copy. Model edits autosave to %LOCALAPPDATA%/mStructural.Native. Use one instance at a time. Recovery is offered after an interrupted session. Version 1 stores only geometry, assignments and loads with a checksum. Results recompute on demand. Theme and panel layout are local preferences. Older desktop files require separate conversion.

CLI accepts a .mstruct path and a .json output path. Joint vectors are flattened XYZ triples in listed ID order. Axial values follow bar IDs. Failure returns 1. Use --sample sample.mstruct to write the example.
