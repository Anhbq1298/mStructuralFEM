# Icon set

Status: proposal, 19 Dec 2026. Original drawings for mStructuralFEM, grouped by menu. They follow the meaning of the ETABS commands but are not copies of CSI icons (MASTER rule 15). Viewer styling: [UI_FORMS_SPEC.md](UI_FORMS_SPEC.md) §5.1.

## 1. Conventions

- One file per icon: `icons/<group>/<name>.svg`, `viewBox="0 0 24 24"`, `fill="none"`, `stroke="currentColor"`, `stroke-width="1.5"`, round caps and joins. No embedded colours, fonts or raster images.
- Accent: paths that carry the meaning have `class="accent"`. The app recolours them with the theme's accent token (`Brush.IconAccent`), and the rest follows the text colour, so icons work in light and dark themes.
- Sizes: 16 px in menus and context menus, 20 px on toolbars, 24 px on ribbon-style large buttons. The 24 × 24 grid is drawn once and scaled; no per-size redraws unless an icon blurs at 16 px, in which case a `-16` variant is added next to it.
- WPF: the SVGs are converted at build time to `DrawingImage` resources (one `ResourceDictionary` per group) keyed `Icon.<Group>.<Name>`; the accent class maps to a separate `GeometryDrawing` bound to the accent brush. No third-party icon font.
- A new command gets its icon in the same phase as its form (UI_FORMS_SPEC §6); an icon never exists for a command that does not.

## 2. Icons and commands

| Group | Icon | File | Command |
|---|---|---|---|
| File | New model | `icons/file/new-model.svg` | File > New Model |
| File | Open | `icons/file/open.svg` | File > Open |
| File | Save | `icons/file/save.svg` | File > Save |
| File | Import E2K | `icons/file/import-e2k.svg` | File > Import > ETABS .e2k |
| File | Export E2K | `icons/file/export-e2k.svg` | File > Export > ETABS .e2k |
| File | Export report | `icons/file/export-report.svg` | File > Export > Export report |
| Define | Material | `icons/define/material.svg` | Define > Material Properties |
| Define | Frame section | `icons/define/frame-section.svg` | Define > Section Properties > Frame Sections |
| Define | Shell section | `icons/define/shell-section.svg` | Define > Section Properties > Slab and Wall Sections |
| Define | Load pattern | `icons/define/load-pattern.svg` | Define > Load Patterns |
| Define | Load case | `icons/define/load-case.svg` | Define > Load Cases |
| Define | Load combo | `icons/define/load-combo.svg` | Define > Load Combinations |
| Define | Mass source | `icons/define/mass-source.svg` | Define > Mass Source |
| Define | Diaphragm | `icons/define/diaphragm.svg` | Define > Diaphragms |
| Draw | Joint | `icons/draw/joint.svg` | Draw > Joint Objects |
| Draw | Beam | `icons/draw/beam.svg` | Draw > Beam/Column/Brace > Draw Beam |
| Draw | Column | `icons/draw/column.svg` | Draw > Beam/Column/Brace > Draw Column |
| Draw | Brace | `icons/draw/brace.svg` | Draw > Beam/Column/Brace > Draw Brace |
| Draw | Floor | `icons/draw/floor.svg` | Draw > Floor/Wall > Draw Floor |
| Draw | Wall | `icons/draw/wall.svg` | Draw > Floor/Wall > Draw Wall |
| Draw | Opening | `icons/draw/opening.svg` | Draw > Floor/Wall > Draw Opening |
| Draw | Quick beams | `icons/draw/quick-beams.svg` | Draw > Beam/Column/Brace > Quick Draw Beams |
| Draw | Quick floors | `icons/draw/quick-floors.svg` | Draw > Floor/Wall > Quick Draw Floors |
| Draw | Quick columns | `icons/draw/quick-columns.svg` | Draw > Beam/Column/Brace > Quick Draw Columns |
| Edit | Undo | `icons/edit/undo.svg` | Edit > Undo |
| Edit | Redo | `icons/edit/redo.svg` | Edit > Redo |
| Edit | Replicate | `icons/edit/replicate.svg` | Edit > Replicate > Linear |
| Edit | Mirror | `icons/edit/mirror.svg` | Edit > Replicate > Mirror |
| Edit | Radial | `icons/edit/radial.svg` | Edit > Replicate > Radial |
| Edit | Divide | `icons/edit/divide.svg` | Edit > Edit Frames > Divide |
| Edit | Join | `icons/edit/join.svg` | Edit > Edit Frames > Join |
| Edit | Extend | `icons/edit/extend.svg` | Edit > Edit Frames > Extend |
| Edit | Trim | `icons/edit/trim.svg` | Edit > Edit Frames > Trim |
| Edit | Merge joints | `icons/edit/merge-joints.svg` | Edit > Edit Points > Merge |
| Edit | Extrude to frame | `icons/edit/extrude-to-frame.svg` | Edit > Extrude > Points to Frames |
| Edit | Extrude to shell | `icons/edit/extrude-to-shell.svg` | Edit > Extrude > Frames to Shells |
| Select | Pointer | `icons/select/pointer.svg` | Select > Pointer |
| Select | Window | `icons/select/window.svg` | Select > Window |
| Select | Crossing | `icons/select/crossing.svg` | Select > Crossing |
| Select | Auto stack | `icons/select/auto-stack.svg` | Select > Auto Stack |
| Select | Similar stories | `icons/select/similar-stories.svg` | Draw > Similar Stories (status bar) |
| Select | Select by group | `icons/select/select-by-group.svg` | Select > By Group |
| View | Plan | `icons/view/plan.svg` | View > Plan View |
| View | Elevation | `icons/view/elevation.svg` | View > Elevation View |
| View | 3D | `icons/view/3d.svg` | View > 3D View |
| View | Extruded | `icons/view/extruded.svg` | View > Set Display Options > Extruded |
| View | Display options | `icons/view/display-options.svg` | View > Set Display Options |
| View | Colour by | `icons/view/colour-by.svg` | View > Set Display Options > Color by |
| Assign | Fixed support | `icons/assign/fixed-support.svg` | Assign > Joint > Restraints (Fixed) |
| Assign | Pinned support | `icons/assign/pinned-support.svg` | Assign > Joint > Restraints (Pinned) |
| Assign | Spring | `icons/assign/spring.svg` | Assign > Joint > Springs |
| Assign | End release | `icons/assign/end-release.svg` | Assign > Frame > Releases |
| Assign | Local axes | `icons/assign/local-axes.svg` | Assign > Frame > Local Axes |
| Assign | Insertion point | `icons/assign/insertion-point.svg` | Assign > Frame > Insertion Point |
| Assign | Auto mesh | `icons/assign/auto-mesh.svg` | Assign > Shell > Auto Mesh |
| Assign | Modifiers | `icons/assign/modifiers.svg` | Assign > Frame/Shell > Modifiers |
| Assign | Point load | `icons/assign/point-load.svg` | Assign > Joint Loads > Force |
| Assign | Distributed load | `icons/assign/distributed-load.svg` | Assign > Frame Loads > Distributed |
| Assign | Area load | `icons/assign/area-load.svg` | Assign > Shell Loads > Uniform |
| Assign | Diaphragm load | `icons/assign/diaphragm-load.svg` | Assign > Diaphragm Loads (D8) |
| Analyze | Run | `icons/analyze/run.svg` | Analyze > Run Analysis |
| Analyze | Model check | `icons/analyze/model-check.svg` | Analyze > Check Model |
| Analyze | Lock model | `icons/analyze/lock-model.svg` | Analyze > Lock Model |
| Analyze | Unlock model | `icons/analyze/unlock-model.svg` | Analyze > Unlock Model |
| Analyze | Analysis log | `icons/analyze/analysis-log.svg` | Analyze > Analysis Log |
| Analyze | Solver debug | `icons/analyze/solver-debug.svg` | Analyze > Solver Debug Panel |
| Display | Deformed shape | `icons/display/deformed-shape.svg` | Display > Deformed Shape |
| Display | Frame forces | `icons/display/frame-forces.svg` | Display > Force/Stress Diagrams > Frame Forces |
| Display | Shell contours | `icons/display/shell-contours.svg` | Display > Force/Stress Diagrams > Shell Stresses/Forces |
| Display | Mode shape | `icons/display/mode-shape.svg` | Display > Mode Shape |
| Display | Story drift | `icons/display/story-drift.svg` | Display > Story Response Plots |
| Display | Tables | `icons/display/tables.svg` | Display > Show Tables |
