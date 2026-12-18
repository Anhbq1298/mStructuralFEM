# Native source map

Open [mStructural.sln](../../mStructural.sln) and expand **src**. The ten solution folders group projects by layer. On disk, start at [src](../../src). Existing project filenames are retained, so the project shown as mStructural.Model is in Domain/Model, mStructural.Solver in Analysis/AnalysisCases and mStructural.Persistence in Infrastructure/Interop.

| Folder under src | Project | Root namespace | Direct project dependencies |
|---|---|---|---|
| [Presentation/Desktop](../../src/Presentation/Desktop/mStructural.Desktop.csproj) | mStructural.Desktop | Structural.Hosts.Desktop | Application, Viewport |
| [Rendering/Viewport](../../src/Rendering/Viewport/mStructural.Viewport.csproj) | mStructural.Viewport | Structural.Hosts.Viewport | Application |
| [App/Cli](../../src/App/Cli/mStructural.Cli.csproj) | mStructural.Cli | Structural.Hosts.Cli | Application |
| [Application](../../src/Application/mStructural.Application.csproj) | mStructural.Application | Structural.Application | Persistence, Solver, DesignCodes, Meshing |
| [Infrastructure/Interop](../../src/Infrastructure/Interop/mStructural.Persistence.csproj) | mStructural.Persistence | Structural.Application.Interop | Model, Meshing, Units |
| [Design/DesignCodes](../../src/Design/DesignCodes/mStructural.DesignCodes.csproj) | mStructural.DesignCodes | Structural.Design.DesignCodes | Results, Model |
| [Analysis/AnalysisCases](../../src/Analysis/AnalysisCases/mStructural.Solver.csproj) | mStructural.Solver | Structural.Analysis.AnalysisCases | Model, Numerics, Elements, Results, Units |
| [Analysis/Elements](../../src/Analysis/Elements/mStructural.Elements.csproj) | mStructural.Elements | Structural.Analysis.Elements | Model |
| [Analytical/Meshing](../../src/Analytical/Meshing/mStructural.Meshing.csproj) | mStructural.Meshing | Structural.Analysis.Meshing | Model, Units |
| [Results/Recovery](../../src/Results/Recovery/mStructural.Results.csproj) | mStructural.Results | Structural.Analysis.Results | Model |
| [Domain/Model](../../src/Domain/Model/mStructural.Model.csproj) | mStructural.Model | Structural.Core.Domain | Diagnostics |
| [Domain/Units](../../src/Domain/Units/mStructural.Units.csproj) | mStructural.Units | Structural.Core.Units | None |
| [Domain/Diagnostics](../../src/Domain/Diagnostics/mStructural.Diagnostics.csproj) | mStructural.Diagnostics | Structural.Core.Diagnostics | None |
| [Analysis/Numerics](../../src/Analysis/Numerics/mStructural.Numerics.csproj) | mStructural.Numerics | Structural.Core.Numerics | None |

The [StructuralModel API](../../src/Application/StructuralAPI/StructuralModel.cs) shares a session with the physical editor. Inside mStructural.Application, [commands](../../src/Application/Commands/ModelCommand.cs) produce immutable edits, [session](../../src/Application/Session/Session.cs) owns history and result publication, and [queries](../../src/Application/Queries/BuildingStudy.cs) run building studies. Their namespaces end in Commands, Sessions and Queries. Interop is compiled separately. [App/Mcp](../../src/App/Mcp/README.md) is a planning note.

[LayerRules](../../tests/Architecture/LayerRules.cs) checks source paths, solution nesting, project references, compiled dependencies and namespaces. WPF is confined to Desktop and Viewport. See [ADR-006](ADR-006-SourceLayout.md) for migration notes.

## Object and result folders

| Family | Physical object | Commands | API | Results |
|---|---|---|---|---|
| Point | [PointObject](../../src/Domain/Model/Objects/Points/PointObject.cs) | [Points](../../src/Application/Commands/Points) | [PointObjects](../../src/Application/StructuralAPI/Points/PointObjects.cs) | [BuildingResult](../../src/Results/Recovery/Building/BuildingResult.cs) displacement and reaction arrays |
| Frame | [FrameObject](../../src/Domain/Model/Objects/Frames/FrameObject.cs) | [Frames](../../src/Application/Commands/Frames) | [FrameObjects](../../src/Application/StructuralAPI/Frames/FrameObjects.cs) | [Actions and stations](../../src/Results/Recovery/Frames) |
| Area | [AreaObject](../../src/Domain/Model/Objects/Areas/AreaObject.cs) | [Areas](../../src/Application/Commands/Areas) | [AreaObjects](../../src/Application/StructuralAPI/Areas/AreaObjects.cs) | [Shell forces](../../src/Results/Recovery/Areas) |
| Link | [LinkObject](../../src/Domain/Model/Objects/Links/LinkObject.cs) | Unsupported | Unsupported | Validation blocks analysis |

See [definitions](../../src/Domain/Model/Definitions), [analytical records](../../src/Domain/Model/Analytical), [element formulations](../../src/Analysis/Elements), [all results](../../src/Results/Recovery) and [desktop ViewModels](../../src/Presentation/Desktop/ViewModels).

## Decisions and conventions
- [ADR-010 C# layout and shared editing API](ADR-010-CSharpLayout.md)

- [ADR-001 Solver boundary](ADR-001-SolverBoundary.md)
- [ADR-002 Unit system](ADR-002-UnitSystem.md)
- [ADR-003 Sparse storage](ADR-003-SparseStorage.md)
- [ADR-004 Physical and analytical models](ADR-004-PhysicalAnalytical.md)
- [ADR-005 Commands](ADR-005-Commands.md)
- [ADR-007 Frame and shell results](ADR-007-ElementResults.md)
- [ADR-008 Cases, MITC3 and floor constraints](ADR-008-CasesAndShells.md)
- [ADR-009 ETABS source properties](ADR-009-SourceProperties.md)
- [Diagnostic codes](../Conventions/ErrorCodes.md)
- [Units](../Conventions/Units.md), [axes](../Conventions/LocalAxes.md), [signs](../Conventions/SignConventions.md), [labels](../Conventions/Labels.md), [tolerances](../Conventions/Tolerances.md)
- [Packages](../Packages.md) and [references](../References.md)
