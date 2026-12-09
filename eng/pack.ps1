param(
    [string] $OutputPath = (Join-Path (Split-Path -Parent $PSScriptRoot) 'artifacts/package')
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$solution = Join-Path $repo 'Yadg.slnx'
$project = Join-Path $repo 'src/Yadg.Cli/Yadg.Cli.csproj'
$propsPath = Join-Path $repo 'Directory.Build.props'

if (-not (Test-Path -LiteralPath $solution)) { throw "Solution is missing: $solution" }
if (-not (Test-Path -LiteralPath $project)) { throw "CLI project is missing: $project" }
$props = [xml](Get-Content -LiteralPath $propsPath -Raw)
$version = [string]$props.Project.PropertyGroup.VersionPrefix
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw "Central VersionPrefix must be a stable semantic version; found '$version'." }
$expected = Join-Path ([System.IO.Path]::GetFullPath($OutputPath)) "Yadg.$version.nupkg"

$output = [System.IO.Path]::GetFullPath($OutputPath)
New-Item -ItemType Directory -Force -Path $output | Out-Null
Get-ChildItem -LiteralPath $output -Filter 'Yadg.*.nupkg' -File -ErrorAction SilentlyContinue | Remove-Item -Force
Get-ChildItem -LiteralPath $output -Filter 'Yadg.*.snupkg' -File -ErrorAction SilentlyContinue | Remove-Item -Force

# Release candidates must bundle exactly the pinned, clean DiagramForge source.
& (Join-Path $PSScriptRoot 'check-diagramforge.ps1') -Strict
if ($LASTEXITCODE -ne 0) { throw "DiagramForge dependency check failed with exit code $LASTEXITCODE." }

& dotnet restore $solution
if ($LASTEXITCODE -ne 0) { throw "NuGet restore failed with exit code $LASTEXITCODE." }
& dotnet build $solution --configuration Release --no-restore
if ($LASTEXITCODE -ne 0) { throw "Build failed with exit code $LASTEXITCODE." }

# DiagramForge is a pinned ProjectReference but is not a solution member. Build its
# Release output explicitly so a clean solution build never leaves pack dependent
# on a Release DLL from an earlier invocation.
$diagramForgeProject = Join-Path $repo 'third-party/DiagramForge/src/DiagramForge/DiagramForge.csproj'
if (-not (Test-Path -LiteralPath $diagramForgeProject)) { throw "Pinned DiagramForge project is missing: $diagramForgeProject" }
& dotnet build $diagramForgeProject --configuration Release
if ($LASTEXITCODE -ne 0) { throw "DiagramForge Release build failed with exit code $LASTEXITCODE." }

& dotnet pack $project --configuration Release --no-build --output $output
if ($LASTEXITCODE -ne 0) { throw "Pack failed with exit code $LASTEXITCODE." }

$packages = @(Get-ChildItem -LiteralPath $output -Filter '*.nupkg' -File)
if ($packages.Count -ne 1 -or $packages[0].FullName -ne $expected) {
    $names = ($packages | ForEach-Object Name) -join ', '
    throw "Pack must produce exactly one Yadg.$version.nupkg in '$output'; found: $names"
}

# Inspect the produced package: the tool must bundle DiagramForge and its MIT notice, and must not depend on a separate DiagramForge package.
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [System.IO.Compression.ZipFile]::OpenRead($expected)
try {
    $entries = @($archive.Entries | ForEach-Object { $_.FullName })
    if (-not ($entries | Where-Object { $_ -match '^tools/[^/]+/[^/]+/DiagramForge\.dll$' })) { throw "Package $expected does not bundle DiagramForge.dll in its tool runtime." }
    if (-not ($entries -contains 'THIRD-PARTY-NOTICES/DiagramForge/LICENSE')) { throw "Package $expected does not include the DiagramForge MIT notice." }
    foreach ($notice in @('THIRD-PARTY-NOTICES/Heroicons/LICENSE', 'THIRD-PARTY-NOTICES/LiberationFonts/LICENSE')) {
        if (-not ($entries -contains $notice)) { throw "Package $expected does not include required graphics resource notice '$notice'." }
    }
    if ($entries | Where-Object { $_ -match '\.(ttf|otf|woff2?)$' }) { throw "Package $expected must include font metrics only, not font binaries." }
    $nuspec = $archive.Entries | Where-Object { $_.FullName -like '*.nuspec' } | Select-Object -First 1
    $reader = New-Object System.IO.StreamReader($nuspec.Open())
    try { $manifest = $reader.ReadToEnd() } finally { $reader.Dispose() }
    if ($manifest -match '<dependency\s[^>]*id="DiagramForge"') { throw "Package $expected depends on a separate DiagramForge package; it must bundle the pinned source build instead." }
} finally { $archive.Dispose() }

Write-Output $expected
