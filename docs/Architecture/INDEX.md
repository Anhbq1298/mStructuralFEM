# Native source map

[Architecture specification](Specification.md) | [Operation coverage](Coverage.md) | [Migration and evidence](ADR-011-Modules.md)

Open [mStructural.sln](../../mStructural.sln) and expand **src**. The eleven solution folders group projects by layer. On disk, start at [src](../../src). Existing project filenames are retained, so the project shown as mStructural.Model is in Domain, mStructural.Solver in Analysis/AnalysisCases and mStructural.Persistence in Infrastructure/Interop.

| Folder under src | Project | Root namespace | Direct project dependencies |
|---|---|---|---|
| [Application](../../src/Application/mStructural.Application.csproj) | mStructural.Application | Structural.Application | Model, Cases, Meshing |
| [Infrastructure/Interop](../../src/Infrastructure/Interop/mStructural.Persistence.csproj) | mStructural.Persistence | Structural.Application.Interop | Application, Model, Meshing, Units |
| [Domain](../../src/Domain/mStructural.Model.csproj) | mStructural.Model | Structural.Core.Domain | Diagnostics, Geometry |
| [Analysis/Numerics](../../src/Analysis/Numerics/mStructural.Numerics.csproj) | mStructural.Numerics | Structural.Core.Numerics | None |
| [Domain/Diagnostics](../../src/Domain/Diagnostics/mStructural.Diagnostics.csproj) | mStructural.Diagnostics | Structural.Core.Diagnostics | None |
| [Analysis/AnalysisCases](../../src/Analysis/AnalysisCases/mStructural.Solver.csproj) | mStructural.Solver | Structural.Analysis.AnalysisCases | Cases, Model, Numerics, Elements, Results, Units |
| [Presentation/Desktop](../../src/Presentation/Desktop/mStructural.Desktop.csproj) | mStructural.Desktop | Structural.Hosts.Desktop | API, Application, Persistence, Solver, Viewport |
| [App/Cli](../../src/App/Cli/mStructural.Cli.csproj) | mStructural.Cli | Structural.Hosts.Cli | Application, Persistence, Solver, DesignCodes |
| [Rendering/Viewport](../../src/Rendering/Viewport/mStructural.Viewport.csproj) | mStructural.Viewport | Structural.Hosts.Viewport | Model, Results |
| [Analysis/Elements](../../src/Analysis/Elements/mStructural.Elements.csproj) | mStructural.Elements | Structural.Analysis.Elements | Model |
| [Analysis/Results](../../src/Analysis/Results/mStructural.Results.csproj) | mStructural.Results | Structural.Analysis.Results | Model |
| [Meshing](../../src/Meshing/mStructural.Meshing.csproj) | mStructural.Meshing | Structural.Analysis.Meshing | Model, Units |
| [Domain/Units](../../src/Domain/Units/mStructural.Units.csproj) | mStructural.Units | Structural.Core.Units | None |
| [Design/DesignCodes](../../src/Design/DesignCodes/mStructural.DesignCodes.csproj) | mStructural.DesignCodes | Structural.Design.DesignCodes | Results, Model |
| [Geometry](../../src/Geometry/mStructural.Geometry.csproj) | mStructural.Geometry | Structural.Core.Domain | None |
| [API](../../src/API/mStructural.API.csproj) | mStructural.API | Structural.Application.StructuralAPI | Application |
| [Analysis/Cases](../../src/Analysis/Cases/mStructural.Cases.csproj) | mStructural.Cases | Structural.Analysis.AnalysisCases | Model, Results |

The [StructuralModel API](../../src/API/StructuralModel.cs) shares a session with the physical editor. Inside mStructural.Application, [commands](../../src/Application/Commands/ModelCommand.cs) produce immutable edits, [session](../../src/Application/Session/Session.cs) owns history and result publication, and [queries](../../src/Application/Queries/StudyQuery.cs) run building studies. Their namespaces end in Commands, Sessions and Queries. Interop is compiled separately. [App/Mcp](../../src/App/Mcp/README.md) is a planning note.

[LayerRules](../../tests/Architecture/LayerRules.cs) checks source paths, solution nesting, project references, compiled dependencies and namespaces. WPF is confined to Desktop and Viewport. See [ADR-011](ADR-011-Modules.md) for migration notes.

## Object and result folders

| Family | Physical object | Commands | API | Results |
|---|---|---|---|---|
| Point | [PointObject](../../src/Domain/Objects/Points/PointObject.cs) | [Points](../../src/Application/Commands/Points) | [PointObjects](../../src/API/Points/PointObjects.cs) | [BuildingResult](../../src/Analysis/Results/Building/BuildingResult.cs) displacement and reaction arrays |
| Frame | [FrameObject](../../src/Domain/Objects/Frames/FrameObject.cs) | [Frames](../../src/Application/Commands/Frames) | [FrameObjects](../../src/API/Frames/FrameObjects.cs) | [Actions and stations](../../src/Analysis/Results/Frames) |
| Area | [AreaObject](../../src/Domain/Objects/Areas/AreaObject.cs) | [Areas](../../src/Application/Commands/Areas) | [AreaObjects](../../src/API/Areas/AreaObjects.cs) | [Shell forces](../../src/Analysis/Results/Areas) |
| Link | [LinkObject](../../src/Domain/Objects/Links/LinkObject.cs) | Unsupported | Unsupported | Validation blocks analysis |

See [definitions](../../src/Domain/Properties), [analytical records](../../src/Domain/Analytical), [element formulations](../../src/Analysis/Elements), [all results](../../src/Analysis/Results) and [desktop ViewModels](../../src/Presentation/Desktop/ViewModels).

## Decisions and conventions
- [ADR-012 Domain composition and refactoring baseline](ADR-012-Composition.md)
- [ADR-013 Forms and the model lock](ADR-013-Forms.md)
- [ADR-015 One model and one solver path](ADR-015-OneModel.md)
- [ADR-016 Keys and names of definitions](ADR-016-KeysAndNames.md)
- [ADR-017 ViewModels of the editor](ADR-017-EditorViewModels.md)
- [ADR-018 From assigned loads to the solver](ADR-018-LoadPath.md)
- [ADR-019 Case runs and stiffness under load](ADR-019-CasesAndPreload.md)
- [ADR-014 Automatic mesh, quad shell and reordered factor](ADR-014-Meshing.md)
- [ADR-011 Module boundaries and result provenance](ADR-011-Modules.md)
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
