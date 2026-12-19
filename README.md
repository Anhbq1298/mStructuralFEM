# mStructural native

The active solution is **mStructural.sln**. Build with the .NET 10 SDK. Run the Windows desktop using the .NET 10 Desktop Runtime. Use **Building study > Study** for .mstructural or the supported E2K subset and **P-Delta** for the story mass approximation. **Demo** runs a synthetic three-story building. The original editable truss format remains .mstruct.

```powershell
dotnet build mStructural.sln -c Release
dotnet test mStructural.sln -c Release
./scripts/publish-preview.ps1
```

Startup opens an empty XY plan. Click twice for a frame or choose Point, Column, Floor or Wall in **Draw on plan**. **New** configures levels in a new window. **File > Examples and studies** opens the truss and study workspace. Use the left toolbar to draw and the pencil for coordinate entry.

In **Examples**, use **Physical model → Edit demo** to try physical editing, **Edit file** for a version 2 or supported E2K file, or **New model** for an empty three-story template. See [editing and analysis](docs/UserManual/README.md#physical-model-editor).

[Physical models and v2 migration](docs/Verification/PhysicalV2.md) | [Native project guide](docs/UserManual/README.md) | [Conversion and verification](docs/Verification/NativeSnapshot.md) | [Architecture](docs/Architecture/INDEX.md) | [Roadmap](ROADMAP.md) | [Dependencies](docs/Packages.md)

## Source folders

Open [src](src) on disk or expand **src** in mStructural.sln. The [project map](docs/Architecture/INDEX.md) lists each assembly and its source folder.

- [Presentation](src/Presentation/Desktop), [Rendering](src/Rendering/Viewport) and [App](src/App/Cli) host WPF, the viewport and CLI.
- [API](src/API/StructuralModel.cs) delegates to [Application](src/Application) commands, queries and session history.
- [Geometry](src/Geometry) owns global vector and coordinate operations.
- [Domain](src/Domain) owns immutable objects, units and diagnostics.
- [Infrastructure](src/Infrastructure/Interop) handles persistence and ETABS text.
- [Meshing](src/Meshing) builds the mesh. [Analysis](src/Analysis) runs cases using elements and numerics.
- [Results](src/Analysis/Results) holds responses for reporting and [Design](src/Design) screening.

```powershell
dotnet run --project src/Presentation/Desktop -c Release
dotnet run --project src/App/Cli -c Release -- benchmarks/Models/ThreeStory.e2k example.json
```

## Reference material

The active desktop, CLI and solver projects live in `src/`. Keep `tests/` and `benchmarks/` together for verification. The native build and runtime have no dependency on the [local archive](archive/README.md).

The previous WPF and Python projects and the offline browser are reference copies. Open `archive/offline/index.html` for the browser. The pre-cleanup model, reports and screenshots are in `archive/snapshots/native-94d7093/local/`. These local assets are excluded from Git.
