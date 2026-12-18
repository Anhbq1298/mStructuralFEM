param([string]$Destination = 'dist/NativePreview')

$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot)
try {
    $dest = $Destination
    foreach ($name in 'Desktop','Cli') {
        dotnet publish "src/Hosts/$name" -c Release --no-restore --no-self-contained -o "$dest/$name"
        if ($LASTEXITCODE) { throw "Publish failed for $name" }
    }
    Copy-Item benchmarks/Models/ThreeStory.e2k,benchmarks/Models/Spectrum.json,docs/UserManual/README.md,docs/Packages.md,benchmarks/Reports/Comparison*.md -Destination $dest
    & "$dest/Cli/mStructural.Cli.exe" "$dest/ThreeStory.e2k" "$dest/Example.json" --mass --modes 24 --spectrum "$dest/Spectrum.json"
    if ($LASTEXITCODE) { throw 'Packaged CLI failed' }
    $response = (Get-Content -Raw "$dest/Example.json" | ConvertFrom-Json).response
    if ($response.Modes.Count -ne 24 -or [Math]::Abs($response.Base[2]-35712) -gt 1e-5) { throw 'Unexpected sample result' }
} finally { Pop-Location }
