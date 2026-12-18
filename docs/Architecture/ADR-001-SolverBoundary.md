# Immutable snapshots

Only the native projects and verification suite belong to mStructural.sln. Keep the standalone browser, its engine, previous desktop and Python sources under archive/. Native verification uses checked-in synthetic fixtures so it can run without any archived files.

ISolver consumes an immutable Structure and cancellation token. Workspace accepts a completed result only for the same snapshot. A future native adapter must copy input into explicitly owned buffers, convert errors and pass all managed benchmarks. The renderer consumes numeric arrays in model order. Bar and joint IDs currently map one to one to analytical elements and nodes.

## Building path
BuildingStudy dispatches immutable Building data through IBuildingSolver. This separates the six-DOF building workflow from the original editable truss format. CLI and WPF share the same entry point. Browser fixtures belong only to tests. No runtime engine or legacy source references.

## Resolved building snapshot
The optional AnalysisInput is an immutable conversion boundary. Keep physical object labels, story and section assignments, original joint indices and analytical element indices with the source digest. Resolve gravity and mass separately. An external preparation manifest is accepted only during conversion. After loading the native file, the same managed solver computes stiffness, equilibrium, reaction recovery, P-Delta drift terms and modal response without the reference implementations. The archived application and test adapter remain outside the solution.

## Member classification
MemberCatalog derives roles from physical assignments, available section types and every linked element. Preserve source labels and avoid persisting duplicate computed classifications. Newly imported small models retain optional physical links in Members. The field is omitted when absent to preserve existing document digests. Each mesh index must have one owner per family. A direction or normal is axial or horizontal within a normalized component tolerance of 1e-5. A horizontal normal indicates a vertical panel. Use Review for conflicting evidence. These checks describe modeling roles and never change stiffness, mass or loads.
