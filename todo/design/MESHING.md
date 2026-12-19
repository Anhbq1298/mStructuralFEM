# Meshing: the analytical model compiler

Status: proposal, 19 Dec 2026, commit `e5033bb`. Phases 5 (mapped, cookie-cut, frame auto mesh) and 5c (general quad-dominant, with the D10 quad element). UI: `UI_FORMS_SPEC.md` §7 (Frame Auto Mesh, Shell Auto Mesh, Automatic Mesh Settings).

## 1. Why it changes

`Meshing.Build` today fan-triangulates each area from its first corner and does not subdivide. With the constant-strain T3 membrane that gives stiff, direction-dependent walls and floors (the "triangle artifacts"). The target produces conforming, mostly quadrilateral meshes from a size field, and keeps a map from every analytical node and element back to its physical object.

## 2. Inputs and outputs

| In | Out |
|---|---|
| `PhysicalModel` snapshot (points, lines, areas, openings, stories, diaphragms, auto-mesh assignments) | `AnalyticalModel`: nodes, elements, constraints, compiled `ElementLoad`s |
| `MeshSettings` (global maximum size, gradation, quality thresholds) | Owner map: node and element → `PhysicalOwner(ObjectId, parametric position)` |
| Model tolerance (`docs/Conventions/Tolerances.md`) | `CompileReport`: diagnostics and `MeshQuality` per element |

The compiler is pure code in `mStructural.Meshing` with no UI dependency.

## 3. Pipeline: points, then edges, then regions

Each shared entity is meshed exactly once, at the lowest dimension where it exists. A higher dimension only reads what a lower one produced. That is why neighbouring floors, walls and frames conform without edge constraints.

### 3.1 Points (0D)

Collect physical joints, frame ends and intermediate joints, column points inside slabs (cookie-cut at points), opening corners and user mesh points. Merge points closer than the model tolerance; a merge is reported with both source IDs. Each point gets a `MeshPointId` in `ObjectId` order.

### 3.2 Edge graph (1D)

Build one global 3D edge graph for the whole model (each area's regions are worked out later in its own plane, §3.5) from frame axes, area boundary edges, opening edges and the internal lines a cookie-cut option asks for (beams and walls lying in a floor, within tolerance). Split every edge at every point on it and at every intersection. An edge is keyed by its two end `MeshPointId`s only (geometric identity), so the same physical segment shared by a slab, a wall and a beam is one edge; its carriers (line, area edges) are kept as a list on the edge, never as part of the key.

Intersections use robust predicates (adaptive `orient2d`/`orient3d`, Shewchuk's public-domain method) in `mStructural.Geometry`, so nearly collinear lines never produce slivers from round-off.

### 3.3 Size field

`h(x) = min( h_global, h_object, min_p [ h_p + g·|x − p| ] )`, where an absent object size and an empty set of feature points count as +∞, so `h_global` is always the bound

- `h_global`: Automatic Mesh Settings, maximum element size.
- `h_object`: the area's or frame's own maximum size, if assigned.
- `p`: feature points (column points, opening corners, re-entrant corners) with a local size `h_p` (refine factor × `h_global`, refinement only where the user asks for it).
- `g`: gradation, default 0.3, so neighbouring elements differ in size by at most about 30 %.

### 3.4 Edge discretization

For each edge of length `L`, `n = max(n_min, ceil(∫ ds / h))` segments, nodes placed at equal increments of `∫ ds / h` (uniform when `h` is constant). Frame rules (minimum number of segments, maximum segment length) set `n_min` and cap the spacing on frame carriers. Every user of the edge reads the same node list, reversed when its orientation differs. **This is the conformity rule.**

Mappers that need equal counts on opposite sides (mapped faces, scaffold quads in §3.6) tie those sides into one **count class** (union-find over edges). Every edge in a class takes the class count `n = max over its edges of ceil(∫ ds / h)`, so opposite sides always match. A class can run across many faces and refine some of them below `h`; the quality report shows where.

### 3.5 Regions (2D) and cookie-cut

For each area: project to its own plane (floors to XY at story elevation; walls and sloped areas to a local `u, v` frame with `u` along the first edge), build the arrangement of its boundary, openings and internal lines, and take each face inside the area and outside every opening as a region. Internal lines that end inside the area (a beam stopping mid-slab) stay as constrained edges of that region. Non-planar 4-node areas: warping beyond the threshold (§5) is reported; such an area is meshed in its best-fit plane and the error is shown with the object.

### 3.5.1 Flat slabs: partition lines through column points

Case: one floor polygon drawn around all columns, with overhangs and no beams. Without help the whole slab is one region, and a column only gets a node if the mesher happens to place one there. With "cut at points" on, the compiler adds **virtual partition lines** so that every column sits on a region corner:

1. **Group the hard points** inside the area (column points; also wall ends and opening corners) into rows and columns along the slab's directions: a grid system's axes where the points lie on its lines within tolerance, otherwise the two directions that align most points.
2. **Draw one line per row and per column**, through the points, extended both ways to the slab boundary and stopped at openings. Lines are edges of the edge graph (§3.2), so they are split and discretized once like any other edge.
3. **Faces.** Interior faces between column lines are 4-sided with a column at each corner and get a mapped mesh. Overhang strips between the outer column line and the slab edge are 4-sided as long as the edge is straight, slanted or not (transfinite interpolation follows a slanted edge), and get a mapped mesh too. Faces that are not 4-sided (a corner cut by a chamfer, a curved or stepped edge) go to the general mesher.
4. **Counts per strip.** Each column strip and row strip gets one segment count, `n = ceil(width / h)`, used by every face in that strip, so opposite sides of every face match and shared edges conform.
5. **Irregular points.** A point more than the alignment tolerance (default 0.25·h) off a row or column gets its own line only if that line does not leave a strip narrower than 0.3·h. Otherwise the faces around it are meshed by the scaffold-quad method (§3.6 item 3) with the point as a fixed node, which gives an all-quad mesh with every column on a node.
6. **Analysis only.** Partition lines never change the physical model, are not exported to E2K and are not stored; the mesh preview draws them dashed.

Until Phase 5c, mapped faces are split into triangles as §3.6 says.

### 3.6 Region meshers

The area's auto-mesh method picks the mesher (UI names in brackets):

1. **Mapped** (Mapped; Cookie-cut + maximum size). A region whose boundary splits into exactly 4 sides at its 4 sharpest corners (interior angle below 160°), with node counts `n1 = n3` and `n2 = n4`, gets a structured grid by transfinite (Coons) interpolation:
   `x(ξ,η) = (1−η)·b(ξ) + η·t(ξ) + (1−ξ)·l(η) + ξ·r(η) − [(1−ξ)(1−η)·x00 + ξ(1−η)·x10 + (1−ξ)η·x01 + ξη·x11]`
   Otherwise the region falls back to the general mesher and the report says why. In Phase 5, before the D10 quad element exists, mapped quads are split along their shorter diagonal into two triangles, and the fallback is steps 2.1–2.2 below (triangles only); recombination into quads arrives with Phase 5c.
2. **Quad-dominant** (General, Phase 5c):
   1. Constrained Delaunay triangulation of the boundary and internal edge nodes (incremental Bowyer–Watson, constraint recovery by edge flips), holes removed by flood fill from the boundary.
   2. Interior points inserted from the size field (frontal-Delaunay or circumcentre insertion) until every triangle is below `√3·h` and above the minimum angle.
   3. Recombination: pair triangles across interior edges into quads, best quad quality first (greedy, quality-ordered). A perfect matching (Blossom) can replace the greedy step later if quality statistics call for it; the result contract does not change.
   4. Optional all-quad split (Quad only): each quad → 4 quads, each remaining triangle → 3 quads, at edge midpoints and centroids. To keep the target size and conformity, every edge bounding such a region is discretized (§3.4) with an even number of segments; steps 1–3 use every second boundary node at size `2h`, and the split puts back exactly the shared edge nodes in between.
   5. Smoothing: Laplacian moves of interior nodes, accepted only if the worst quality of the elements around the node does not drop. Boundary and constrained nodes never move.
3. **Scaffold quad** (irregular hard points, all-quad, Phase 5c). Used for faces around columns that do not line up (§3.5.1 step 5), and by General when the shape is Quad only and the region has hard points:
   1. Scaffold: constrained Delaunay triangulation of the hard points only (columns, region boundary vertices, opening corners, wall ends), with Steiner points added only if a scaffold triangle's smallest angle is under 20°. The scaffold is never an analysis mesh.
   2. Split each scaffold triangle into 3 quads through its centroid and its edge midpoints. Neighbouring triangles share the midpoint of their common edge, so the quads conform, and every hard point is a quad corner.
   3. Refine each quad bilinearly to the target size. Segment counts come from the count classes of §3.4 (opposite sides of each quad in one class), so refined quads conform across scaffold edges and with neighbouring regions.
   4. Smooth interior free nodes only (Laplacian, or angle-based where Laplacian lowers quality), accepting a move only if the worst quality around the node does not drop. Columns, hard points and boundary nodes never move.
   5. Quality report as §5 (aspect ratio, corner angles, Jacobian ratio). The result has no triangles. In Phase 5, before the quad element, the region uses steps 2.1–2.2 (triangles) instead.
4. **Triangles** (only when the user picks it): steps 2.1–2.2 alone, with a warning about T3 membrane stiffness.
5. **No auto mesh**: a 3- or 4-node area becomes one element.

Licences: implement CDT and recombination in the repository or use a permissively licensed library. Triangle (Shewchuk) and Blossom V are not under permissive licences; gmsh is GPL and is used only as an external reference (§7), never linked.

### 3.7 Frames

A frame is split at: every edge node it shares with shells (forced, because conformity needs it; reported as information if the frame's auto mesh is off), intersections with other frames (if "at intersections"), intermediate joints, and its own number of segments or maximum length. Output stations never become nodes. Releases, offsets and insertion points stay with the end sub-elements they belong to.

### 3.8 Joints, diaphragms and virtual joints

- A mesh node at a physical joint is that joint. Every other node is a virtual joint with owner `(area or frame ObjectId, parametric u, v or s)`.
- Nodes of a floor at a story with a diaphragm join that diaphragm instance (rigid: constraint in `DofMap`; semi-rigid: membrane only). D8/D9 lateral loads use these nodes, physical and virtual.

### 3.9 Numbering and determinism

Objects are processed in `ObjectId` order; edges in key order; boundary nodes by (edge key, parameter); interior nodes in insertion order of a deterministic algorithm (no iteration over hash sets, no random seeds). `NodeId` and `ElementId` are assigned sequentially in that order. The same input on the same build gives a byte-identical analytical model; shuffling object order in the input file gives the same mesh.

## 4. Settings

| Setting | Where | Default |
|---|---|---|
| Global maximum size, gradation, quality thresholds | Automatic Mesh Settings | 1.0 m, 0.3, §5 |
| Area method: No auto mesh, Mapped, Cookie-cut + maximum size, General | Shell Auto Mesh | Floors: Cookie-cut; walls: Mapped |
| Area shape: Quad only, Quad-dominant, Triangles | Shell Auto Mesh | Quad only (after D10 lands) |
| Cut at points (with partition lines through aligned points, §3.5.1), cut at lines, refine around openings | Shell Auto Mesh | on, on, off |
| Frame: none, or min segments, max length, at intersections, at intermediate joints | Frame Auto Mesh | at intersections and joints |

## 5. Quality metrics

Computed per element in its own plane; thresholds are settings.

| Metric | Definition | Warn | Error |
|---|---|---|---|
| Aspect ratio | quad: longest side / shortest side; triangle: longest edge × perimeter / (4√3 × area), 1 for equilateral | > 4 | > 10 |
| Corner angles | quad interior angles | < 45° or > 135° | < 15° or > 165° |
| Minimum angle | triangle | < 20° | < 10° |
| Warping | largest node distance from the best-fit plane / √area | > 0.02 | > 0.1 |
| Jacobian ratio | min / max of det J at the four corners of the bilinear map | < 0.4 | ≤ 0 (inverted, always an error) |

An inverted element stops compilation. Others are reported with their owner object and shown in the mesh quality view.

## 6. Failure handling

Every failure is a `Diagnostic` naming the object and position: unmerged near-duplicate points, self-intersecting boundary, opening outside its area, internal line partly outside, edge count mismatch blocking a mapped mesh (falls back, information), inverted element (error). No silent fallback that changes results without a report line.

## 7. Verification

| Check | Method | Pass |
|---|---|---|
| Conformity | Property tests on random rectangles, L-shapes and openings with random internal lines: for every shared edge, both sides hold the same node IDs | 100 % |
| Area conservation | Σ element area vs object area minus openings | relative 1e-12 |
| Mapped exactness | 4 × 6 m rectangle, 4 × 6 divisions | 24 quads at exact coordinates |
| Determinism | Compile twice, and with shuffled input order | Byte-identical model |
| Quality | Reference set: L-shaped floor, floor with 8 column points and 2 openings, wall with a door, sloped ramp | No error; warnings listed and stable |
| Irregular column grid | One slab polygon with 12 columns at random positions (fixed seed in the test data), two openings, no beams | All-quad (no triangles); every column a node; conforming across scaffold edges; no inverted element; worst corner angle and aspect ratio reported and stable between runs |
| Flat slab | One polygon around a 3 × 3-bay column grid, 1.5 m overhang, one slanted edge, one column 0.4 m off its row, no beams | Every column on a node; interior and overhang faces mapped; the off-row column handled by §3.5.1 step 5; no element past the error thresholds; the same slab in ETABS (E2K) gives equal total reaction and mid-panel deflection within 5 % |
| Load conservation | Uniform load on every reference floor | Σ nodal loads = q × net area |
| Structural convergence | Simply supported Navier plate; Scordelis-Lo roof; MacNeal-Harder distorted patch; cantilever wall in-plane bending (needs D10 element) | Navier centre deflection within 1 % of the series solution on a 16 × 16 mesh; Scordelis-Lo 0.3024 within 2 % on 16 × 16; MacNeal-Harder pass bands written into `docs/Verification` from a cited reference before Phase 5c; monotonic convergence on every refinement series |
| External, gmsh | Same geometry and size in gmsh (Delaunay + recombination), used as a separate tool | Quality histograms comparable; no claim of identical meshes |
| External, ETABS | Same floor exported by E2K, meshed by ETABS at a similar maximum size, uniform load | Total reaction equal; mid-panel deflection within 5 %; the difference reported, not tuned away |
