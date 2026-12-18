param([string]$Destination = 'dist/NativePreview')

$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot)
try {
    $dest = $Destination
    foreach ($name in 'Desktop','Cli') {
        $layer = if ($name -eq 'Desktop') { 'Presentation' } else { 'App' }
        dotnet publish "src/$layer/$name" -c Release --no-restore --no-self-contained -o "$dest/$name"
        if ($LASTEXITCODE) { throw "Publish failed for $name" }
    }
    Copy-Item benchmarks/Models/Phase6.cases.json,benchmarks/Models/ThreeStory.e2k,benchmarks/Models/Spectrum.json,docs/UserManual/README.md,docs/Packages.md,benchmarks/Reports/Comparison*.md -Destination $dest
    & "$dest/Cli/mStructural.Cli.exe" "$dest/ThreeStory.e2k" "$dest/Example.json" --mass --modes 24 --spectrum "$dest/Spectrum.json"
    if ($LASTEXITCODE) { throw 'Packaged CLI failed' }
    $response = (Get-Content -Raw "$dest/Example.json" | ConvertFrom-Json).response
    if ($response.Modes.Count -ne 24 -or [Math]::Abs($response.Base[2]-35712) -gt 1e-5) { throw 'Unexpected sample result' }
    & "$dest/Cli/mStructural.Cli.exe" "$dest/ThreeStory.e2k" "$dest/CaseResults.json" --cases "$dest/Phase6.cases.json"
    if ($LASTEXITCODE) { throw 'Packaged case batch failed' }
    $batch = Get-Content -Raw "$dest/CaseResults.json" | ConvertFrom-Json
    $base = $batch.Combinations.Service.Upper.Base
    if ($batch.Cases.Spectrum.Peaks.Count -ne 2 -or $base.Count -ne 6 -or
        [Math]::Abs($base[0] + 1000) -gt 1e-6 -or [Math]::Abs($base[2] - 35712) -gt 1e-6) {
        throw 'Unexpected case combination or spectrum result'
    }
} finally { Pop-Location }
