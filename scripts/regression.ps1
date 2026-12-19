# Records or compares the regression outputs used by the refactoring gates.
#   ./scripts/regression.ps1            compare against benchmarks/ExpectedResults/Regression
#   ./scripts/regression.ps1 -Record    replace the stored outputs (needs an ADR once recorded)
param([switch]$Record)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$cli = Join-Path $root 'src/App/Cli/bin/Release/net10.0/mStructural.Cli.dll'
$models = Join-Path $root 'benchmarks/Models'
$expected = Join-Path $root 'benchmarks/ExpectedResults/Regression'
if (-not (Test-Path $cli)) { throw 'Build mStructural.sln -c Release first.' }

$e2k = Join-Path $models 'ThreeStory.e2k'
$cases = [ordered]@{
    'ThreeStory.linear.json'    = @($e2k, '{out}', '--modes', '6', '--results')
    'ThreeStory.pdelta.json'    = @($e2k, '{out}', '--modes', '6', '--mass', '--stability', '--results')
    'ThreeStory.stress.json'    = @($e2k, '{out}', '--limit-pa', '20000000')
    'ThreeStory.spectrum.json'  = @($e2k, '{out}', '--spectrum', (Join-Path $models 'Spectrum.json'))
    'ThreeStory.cases.json'     = @($e2k, '{out}', '--cases', (Join-Path $models 'Phase6.cases.json'))
    'ThreeStory.members.csv'    = @('--members', $e2k, '{out}')
    'ThreeStory.v1.mstructural' = @('--convert', $e2k, '{out}')
    'Pyramid.json'              = @((Join-Path $models 'Pyramid.mstruct'), '{out}')
}

# Case batches serialize an ImmutableDictionary, whose key order changes per process.
# Sort the named blocks as text so that order is ignored and every digit is still compared.
function Set-CanonicalOrder([string]$path) {
    $output = New-Object System.Collections.Generic.List[string]
    $blocks = New-Object 'System.Collections.Generic.SortedDictionary[string,string]' ([StringComparer]::Ordinal)
    $block = $null
    foreach ($line in [IO.File]::ReadAllLines($path)) {
        if ($null -eq $block -and $line -cmatch '^    "([^"]+)": \{$') {
            $key = $Matches[1]
            $block = New-Object System.Collections.Generic.List[string]
            $block.Add($line)
        }
        elseif ($null -ne $block) {
            if ($line -cmatch '^    \},?$') {
                $block.Add('    }')
                $blocks.Add($key, ($block -join "`n"))
                $block = $null
            }
            else { $block.Add($line) }
        }
        else {
            if ($blocks.Count) { $output.Add((@($blocks.Values) -join ",`n")); $blocks.Clear() }
            $output.Add($line)
        }
    }
    if ($null -ne $block) { throw "Unterminated block in $path." }
    [IO.File]::WriteAllText($path, ($output -join "`n"))
}

$work = Join-Path ([IO.Path]::GetTempPath()) ('mstructural-regression-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
$failed = 0
try {
    foreach ($name in $cases.Keys) {
        $actual = Join-Path $work $name
        $arguments = @($cases[$name] | ForEach-Object { if ($_ -eq '{out}') { $actual } else { $_ } })
        & dotnet $cli @arguments | Out-Null
        if ($LASTEXITCODE -ne 0 -or -not (Test-Path $actual)) { throw "CLI failed for $name." }
        if ($name -eq 'ThreeStory.cases.json') { Set-CanonicalOrder $actual }
        $stored = Join-Path $expected $name
        if ($Record) {
            New-Item -ItemType Directory -Force -Path $expected | Out-Null
            Copy-Item $actual $stored -Force
            Write-Output "RECORDED $name"
        }
        elseif (-not (Test-Path $stored)) { Write-Output "MISSING  $name"; $failed++ }
        elseif ((Get-FileHash $actual).Hash -eq (Get-FileHash $stored).Hash) { Write-Output "SAME     $name" }
        else { Write-Output "DIFFERS  $name"; $failed++ }
    }
}
finally { Remove-Item -Recurse -Force $work }
if ($failed) { Write-Output "$failed regression output(s) differ or are missing."; exit 1 }
