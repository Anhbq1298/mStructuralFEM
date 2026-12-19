# ADR-011 Native module boundaries and result provenance

Accepted. Supersedes physical project paths and the embedded API decision in ADR-010. Keep mStructural.sln, C#/.NET 10, WPF, existing document versions and existing project GUIDs. Rebuild consumers after updating project references.

## Decisions

- Extract API, Geometry and Cases assemblies. Preserve existing public C# namespaces. Cases owns request types, dispatch, contracts and spectrum combination. Application depends on these contracts and Meshing. The concrete Solver and DesignCodes are supplied at the hosts.
- StudyQuery accepts IBuildingReader and IBuildingSolver. The desktop composition root registers BuildingReader. The earlier BuildingStudy entry point is a compatibility adapter in Persistence retaining its original namespace. The CLI uses its loader. A read-only scene callback supplies model and response to the truss viewport.
- Move object families, properties, assignments, stories and loads directly under Domain. Point and area assignment projections are immutable and excluded from JSON. Existing v2 fields remain authoritative. Frame settings retain their existing optional representation. Keep shared analytical value records under Domain/Analytical to avoid a circular model dependency. Results are under Analysis/Results. App hosts the CLI and MCP planning note. Tests remain in Verification and Architecture.
- A successful physical transaction publishes one snapshot after releasing the session lock. History moves publish only when state changes. Event handlers run on the caller thread after commit. Subscribers must marshal UI updates and handle their errors. An observer failure cannot undo the commit.
- PhysicalEditor and API share the asynchronous analysis path. Results.FrameForce resolves the stable ID against the matching revision, then uses the unique story and label in that revision. It returns immutable physical station samples for linear static and story P-Delta. A new edit, undo, redo or pending analysis invalidates the current output. A returned result retains its own revision.

## Verification

Run dotnet build mStructural.sln -c Release and dotnet test mStructural.sln -c Release. The axial test fixes the I end of a 4 m horizontal cantilever and applies 10000 N along positive global X at J with zero gravity. Section equilibrium requires +10000 N at 0, 2 and 4 m. Absolute force tolerance is 1e-8 N plus relative 1e-10. Stations, identities, event counts and area membrane factors require exact equality. The migration comparison uses identical prepared inputs, six modes, linear and story P-Delta JSON and a separate property export. Require zero byte differences. Observed axial force error was 0 N at each location. All three files matched the immediate pre-migration PointApi22 build byte-for-byte. The earlier pre-point export has fewer fields and is unsuitable as the property baseline. These preview checks establish native regression coverage only.

## Blank startup

App composes a fresh physical Session directly. The truss host is resolved on demand under Examples. The default empty model is independent of demo files. Grid projection and picking share a single pan, scale and origin. PlanDrawing constructs an atomic command batch with SI coordinates. Point identity is reused only for a single coincident match on the requested story. Physical validation still applies to empty drafts. Only native zero-point drafts skip the analytical mesh requirement in v2 storage.

BlankModelChecks expects zero objects on startup, exact versioned round trips, a 3.5 m first level, six shared joints, two frames and four triangles from the combined fixture. All discrete and representable coordinate comparisons use zero absolute and relative tolerance. Interaction uses a separate 1e-9 m joint match tolerance. This preview does not split crossings or automatically assign supports.

## Physical editor navigation

The menu and vertical drawing toolbar invoke the same selection, plan drawing and precision entry handlers. The selected plan mode remains authoritative. Prepared models disable editing commands. Model Explorer projects the current session into a hierarchy and filtered object list. The Properties tab holds the same editor and read-only source inspector. The 3D base grid uses the camera projection used for joint placement and picking. It has no analytical meaning.

Verify a fresh plan with the six left tool buttons and a 3D transition. The synthetic sequence expects two frames, two areas and seven points after joint reuse. Compare integer counts exactly. Check the pencil command, history, keyboard traversal, dense selection and source inspection in light and dark themes.
