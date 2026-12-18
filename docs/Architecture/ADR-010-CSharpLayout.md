# ADR-010 C# layout and shared editing API

The project locations and API assembly are superseded by [ADR-011](ADR-011-Modules.md). Retain .NET 10, WPF and the managed solver. Use [the project map](INDEX.md) for the ten physical layers and the corresponding solution folders. Existing project GUIDs, assemblies and namespaces remain stable. Architecture tests check the namespace independently of the source directory and verify the permitted dependency edges.

The WPF executable stays in Presentation/Desktop. App/Cli is the command-line host. The MCP directory contains a planning note. Keep persistence and text adapters together in Infrastructure/Interop until a separate integration dependency is needed. Rendering is still WPF-based.

The preview C# facade is compiled into Application. It owns no second model. Create it with the same Session used by the physical editor. Serialize accesses to each editing session. Use immutable snapshots for background readers. Positions are in metres. IDs identify physical objects even when story labels repeat.

```csharp
var api = new StructuralModel(session);
var id = api.FrameObj.GetIds().First();
var ends = api.FrameObj.GetPoints(id);
var current = api.FrameObj.GetSection(id);
```

Use PointObj.SetPosition, FrameObj.SetSection or AreaObj.SetProperty for single edits. Pass an immutable command batch to Execute for one validated undo entry. Imported snapshot locks still apply. The API covers a subset of physical operations. It does not guarantee CSI signature compatibility.

## Verification

Run the Release solution build and tests in the README. SessionChecks exercises connectivity, section selection, rollback, undo and redo. Require exact IDs and snapshot identity after rollback. The migration check compares the same prepared model before and after the move. Six-mode linear and story P-Delta JSON and the exported source properties each differed by zero bytes. Absolute and relative tolerances are zero for these deterministic regression comparisons. This measures preservation of existing preview behavior only.

## Responsibility boundaries

Compose services at application boundaries. Use Session for command validation and history, and inject solver implementations where calculations are requested. ElementRegistry supports isolated formulation tests. Keep rendering and UI state in the presentation projects. LayerRules checks project cycles, compiled dependencies, forbidden numerical kernel access from presentation and direct ViewModel control dependencies. Review class responsibilities, appropriate abstractions and engineering logic separately during code review.
