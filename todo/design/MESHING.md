# Meshing: the analytical model compiler

Status: proposal, 19 Dec 2026, commit `e5033bb`. Phase P7: mapped, cookie-cut and frame auto mesh first, then the general quality-optimised all-quad mesher with the D10 quad element (`../MASTER_PROMPT.md` §8). UI: `UI_FORMS_SPEC.md` §7 (Frame Auto Mesh, Shell Auto Mesh, Automatic Mesh Settings).

## 1. Why it changes

`Meshing.Build` today fan-triangulates each area from its first corner and does not subdivide. With the constant-strain T3 membrane that gives stiff, direction-dependent walls and floors (the "triangle artifacts"). The target builds the best mesh it can by itself: conforming, all-quadrilateral, optimised for element quality, with a map from every analytical node and element back to its physical object. Quality limits are targets of an automatic improvement loop, not a list of problems for the user to fix.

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
- `p`: hard points and features: column points, wall ends, opening corners and re-entrant corners, with a local size `h_p` = refine factor × `h_global` (default 0.5, on by default; the user can turn it off per area).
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
5. **Irregular points.** A point more than the alignment tolerance (default 0.25·h) off a row or column gets its own line only if that line does not leave a strip narrower than 0.3·h. Otherwise the faces around it are meshed by the general mesher (§3.6 item 2) with the point as a fixed node: all-quad, every column on a node.
6. **Analysis only.** Partition lines never change the physical model, are not exported to E2K and are not stored; the mesh preview draws them dashed.

Until the D10 quad element passes its gate, mapped faces are split into triangles as §3.6 says.

### 3.5.2 Membrane floors are not meshed

A floor whose shell section has modelling type membrane (deck sections count as membrane) is not meshed: it adds no regions, elements, nodes or stiffness. It takes no part in the cookie-cut of its neighbours, so its edges split nothing unless a beam or wall lies on them; its beams, walls and columns are meshed as usual. Its gravity surface loads go to the supporting beams and walls by the section's distribution (D4: one-way to the supporting edges across the span, two-way by tributary area) and are compiled as line and point loads on the frame and wall meshes. Its mass goes to the same supports by the same distribution and so reaches the story diaphragm (D9). A diaphragm acts on the support nodes at that story; nothing is reported for a membrane floor, because the model check only reports ill-conditioned joints and DOFs (`solver/ILL_CONDITIONING.md`). The preview shows membrane floors hatched and unmeshed, and the E2K export keeps their section and distribution unchanged.

### 3.6 Region meshers

The area's auto-mesh method picks the mesher (UI names in brackets):

1. **Mapped** (Mapped; Cookie-cut + maximum size). A region whose boundary splits into exactly 4 sides at its 4 sharpest corners (interior angle below 160°), with node counts `n1 = n3` and `n2 = n4`, gets a structured grid by transfinite (Coons) interpolation:
   `x(ξ,η) = (1−η)·b(ξ) + η·t(ξ) + (1−ξ)·l(η) + ξ·r(η) − [(1−ξ)(1−η)·x00 + ξ(1−η)·x10 + (1−ξ)η·x01 + ξη·x11]`
   Otherwise the region falls back to the general mesher and the report says why. Before the D10 quad element exists, mapped quads are split along their shorter diagonal into two triangles, and the fallback is item 4 below (triangles); the general all-quad mesher arrives with that element.
2. **General, quality-optimised all-quad** (P7, with the D10 element). For every region that is not mapped:
   1. **Triangulate for quads.** Frontal-Delaunay triangulation from the size field, with every hard point and constrained edge embedded, aiming at right isosceles triangles whose legs are about `h`, so that pairs recombine into near-square quads (the frontal-Delaunay-for-quads approach). Each region's boundary node count is made even through the count classes of §3.4, which makes the triangle count even and a perfect matching possible.
   2. **Blossom-Quad recombination.** Minimum-cost perfect matching on the graph of triangles sharing an interior edge, with cost = 1 − quality of the quad the pair would form. The matching is implemented in the repository (weighted perfect matching, Edmonds type; the graph has degree ≤ 3, so a sparse implementation is practical; profile in P7). If no perfect matching exists, leftover triangles are paired along a path of edge flips; if that also fails, the region gets the uniform split (each quad → 4, each triangle → 3 quads at edge midpoints and centroids, on a mesh built at `2h` with even edge counts), so the result is all-quad in every case.
   3. **Topological cleanup.** Remove doublets (interior node of valence 2) and diamonds (quad with two opposite valence-3 nodes); flip and collapse to bring interior valence toward 4, and boundary valence toward 2 on straight edges and 1 at convex corners.
   4. **Geometric optimisation.** Untangle first (maximise the smallest Jacobian until no element is inverted). Then angle-based smoothing of free interior nodes, then a quality-driven local optimisation that moves each free node to maximise the worst scaled Jacobian of its patch. Hard points and region boundary nodes stay fixed, because neighbouring regions share them.
   5. **Repair loop.** Every element is measured against the targets of §5. An element that misses a target triggers local repair: remove a cavity of elements around it, refine the size field there, remesh the cavity with steps 1–4, and try flips and collapses. The loop repeats until every element meets the targets or a full round brings no improvement (and stops after a set number of rounds). The user is never asked to fix elements.
   6. **Geometry warnings only.** Where the geometry itself makes a target impossible (two lines closer than about `0.3·h`, a boundary angle sharper than the minimum angle target, a sliver between near-coincident edges), the mesher still builds the best mesh it can and reports one warning that names the objects and the place causing it, not the elements.
3. **Scaffold quad** (last-resort fallback, all-quad). Used only if item 2 cannot produce a valid mesh for a region (for example a matching or untangling failure the repair loop cannot clear); the report says which region and why:
   1. Constrained Delaunay triangulation of the hard points only (columns, region boundary vertices, opening corners, wall ends), as a scaffold that is never an analysis mesh.
   2. Split each scaffold triangle into 3 quads through its centroid and edge midpoints; shared midpoints keep the quads conforming and every hard point a quad corner.
   3. Refine each quad bilinearly with counts from the count classes of §3.4, then run item 2 steps 3–5 on the result.
4. **Triangles** (only when the user picks it): constrained Delaunay triangulation from the size field (item 2 step 1 without the quad target), with a warning about T3 membrane stiffness. Before the D10 quad element, this is also the fallback for regions that are not mapped.
5. **No auto mesh**: a 3- or 4-node area becomes one element.

Licences: implement triangulation, matching and optimisation in the repository or use a permissively licensed library. Triangle (Shewchuk) and Blossom V are not under permissive licences; gmsh is GPL and is used only as an external reference (§7), never linked.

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
| Global maximum size, gradation, refine factor at hard points | Automatic Mesh Settings | 1.0 m, 0.3, 0.5 |
| Quality targets (§5) | Automatic Mesh Settings, advanced | §5 values |
| Area method: No auto mesh, Mapped, Cookie-cut + maximum size, General | Shell Auto Mesh | Floors: Cookie-cut (mapped where faces qualify, General elsewhere); walls: Mapped |
| Area shape: Quad only, Triangles | Shell Auto Mesh | Quad only (after D10 lands) |
| Cut at points (with partition lines through aligned points, §3.5.1), cut at lines, refine at hard points | Shell Auto Mesh | on, on, on |
| Frame: none, or min segments, max length, at intersections, at intermediate joints | Frame Auto Mesh | at intersections and joints |

## 5. Quality targets

Computed per element in its own plane. These are the targets the repair loop (§3.6 item 2 step 5) works to; they are settings, but the user does not act on individual elements.

| Metric | Definition | Target |
|---|---|---|
| Corner angles | quad interior angles | 45° to 135° |
| Aspect ratio | longest side / shortest side | ≤ 3 |
| Scaled Jacobian | smallest det J at a corner divided by the product of the two edge lengths there (1 for a square) | ≥ 0.5 |
| Jacobian ratio | min / max of det J at the four corners | ≥ 0.4 |
| Skew | deviation of the angle between the two mid-edge lines from 90° | ≤ 30° |
| Warping | largest node distance from the best-fit plane / √area | ≤ 0.02 |
| Triangle minimum angle | only in Triangles mode | ≥ 30° |

An inverted element is never output. The result summary gives element and node counts and a histogram per metric, plus the share of elements meeting every target; geometry warnings (§3.6 item 2 step 6) name the objects that cause them.

## 6. Failure handling

Every failure is a `Diagnostic` naming the object and position: unmerged near-duplicate points, self-intersecting boundary, opening outside its area, internal line partly outside, edge count mismatch blocking a mapped mesh (falls back to General, information), a region that needed the scaffold fallback (information), geometry that makes a quality target impossible (warning naming the objects). No silent fallback that changes results without a report line.

## 7. Verification

| Check | Method | Pass |
|---|---|---|
| Conformity | Property tests on random rectangles, L-shapes and openings with random internal lines: for every shared edge, both sides hold the same node IDs | 100 % |
| Area conservation | Σ element area vs object area minus openings | relative 1e-12 |
| Mapped exactness | 4 × 6 m rectangle, 4 × 6 divisions | 24 quads at exact coordinates |
| Determinism | Compile twice, and with shuffled input order | Byte-identical model |
| Quality | Reference set: L-shaped floor, floor with 8 column points and 2 openings, wall with a door, sloped ramp | Every element meets every §5 target, or a geometry warning names the cause; no inverted element |
| Repair loop | Seeded bad elements (a deliberately distorted patch) inside a reference floor | Loop brings them within targets; terminates; output stable between runs |
| Irregular column grid | One slab polygon with 12 columns at random positions (fixed seed in the test data), two openings, no beams | All-quad; every column a node; every element meets the §5 targets; no scaffold fallback needed |
| Flat slab | One polygon around a 3 × 3-bay column grid, 1.5 m overhang, one slanted edge, one column 0.4 m off its row, no beams | Every column on a node; interior and overhang faces mapped; the off-row column handled by §3.5.1 step 5; every element meets the §5 targets; the same slab in ETABS (E2K) gives equal total reaction and mid-panel deflection within 5 % |
| Load conservation | Uniform load on every reference floor | Σ nodal loads = q × net area |
| Structural convergence | Simply supported Navier plate; Scordelis-Lo roof; MacNeal-Harder distorted patch; cantilever wall in-plane bending (needs D10 element) | Navier centre deflection within 1 % of the series solution on a 16 × 16 mesh; Scordelis-Lo 0.3024 within 2 % on 16 × 16; MacNeal-Harder pass bands written into `docs/Verification` from a cited reference before the D10 element work in P7 starts; monotonic convergence on every refinement series |
| External, gmsh | Same geometry and size in gmsh with Frontal-Delaunay for quads and Blossom recombination, run as a separate tool | Median and 5th percentile of minimum corner angle and scaled Jacobian equal to gmsh's or better (within 5 %); no claim of identical meshes |
| External, ETABS | Same floor exported by E2K, meshed by ETABS at a similar maximum size, uniform load | Total reaction equal; mid-panel deflection within 5 %; the difference reported, not tuned away |
