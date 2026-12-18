# Native building study

Use **Building study ? Demo** for a three-story model. [Linear comparison](benchmarks/Reports/Comparison.md) ? [Mass P-Delta](benchmarks/Reports/Comparison.mass.md) ? [Reproduce](docs/Verification/Building.md) ? [Results window](docs/Building.png). Run scripts/publish-preview.ps1 after building to stage a local framework-dependent preview.

# mStructural native preview

Open **mStructural.sln** for the independent .NET 10 truss application. Windows, C# only. Development preview for analytical comparison. No design certification.

```powershell
dotnet build mStructural.sln -c Release
dotnet test mStructural.sln -c Release --no-build
dotnet run --project src/mStructural.Desktop -c Release --no-build
dotnet run --project src/mStructural.Cli -c Release --no-build -- benchmarks/Models/Pyramid.mstruct result.json
```

[User guide](docs/UserManual/README.md) ? [Screenshot](docs/Desktop.png) ? [Dark](docs/Dark.png) ? [Architecture](docs/Architecture/INDEX.md) ? [Verification](docs/Verification/INDEX.md) ? [References](docs/References.md) ? [Packages](docs/Packages.md) ? [Roadmap](ROADMAP.md)

## Existing local distribution

The following legacy assets are separate from the native source commit.

# mStructural offline

## Windows desktop preview

Open [the WPF desktop app](desktop/dist/mStructural.exe) in this workspace or build [mStructural.slnx](mStructural.slnx) with the .NET 10 SDK. The MVVM application runs stiffness assembly, mass matrices, modal solution and nonlinear iteration in C#. A local Python process is still required for model preparation, load generation and result recovery. See [desktop setup and remaining differences](desktop/README.md).

## Browser version

Open [index.html](index.html) in 64-bit Chrome or Edge. Keep `engine/` and `frontend/` beside it. Both folders are required for offline analysis. Export your results before closing the tab.

For sharing, use the [offline ZIP](archive/development/dist/mStructural-Offline.zip). Extract it completely before opening the HTML file. It includes the TTS NSS example, so share only with authorized users.

Read the [known numerical differences](archive/development/validation/VALIDATION.md) before interpreting results. The desktop comparison found differences in reaction outputs and response-spectrum estimates.

The [archive](archive/README.md) holds the development environment, original solver source, tests and previous builds. The offline app runs independently of it.
