param(
    [Parameter(Mandatory=$true)][string]$OutputPath
)
$ErrorActionPreference = 'Stop'
$repo = (& git -C $PSScriptRoot rev-parse --show-toplevel).Trim()
if ($LASTEXITCODE -ne 0) { throw 'Cannot locate YADG checkout.' }
$expected = 'cbb84ee62df8c9680a6d1b597d388b18c7b6e862'
$gitlink = (& git -C $repo rev-parse HEAD:third-party/DiagramForge).Trim()
if ($LASTEXITCODE -ne 0 -or $gitlink -ne $expected) { throw "Unexpected gitlink: $gitlink" }
$sub = Join-Path $repo 'third-party/DiagramForge'
$actual = (& git -C $sub rev-parse HEAD).Trim()
if ($LASTEXITCODE -ne 0 -or $actual -ne $expected) { throw "Submodule is not at $expected" }
$dirty = & git -C $sub status --porcelain
if ($LASTEXITCODE -ne 0 -or $dirty) { throw 'Submodule must be clean.' }
$projectRef = Join-Path $repo 'src/Yadg.Core/Yadg.Core.csproj'
if (-not (Test-Path -LiteralPath $projectRef)) { throw 'Yadg.Core project not found.' }
$output = [IO.Path]::GetFullPath($OutputPath)
if (Test-Path -LiteralPath $output) { throw 'Use a fresh output directory; no overwrite.' }
Get-Command dotnet -ErrorAction Stop | Out-Null
$project = Join-Path ([IO.Path]::GetTempPath()) ('yadg-atlas-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $project | Out-Null
try {
    New-Item -ItemType Directory -Path $output | Out-Null
    $revision = (& git -C $repo rev-parse HEAD).Trim()
    @("YADG revision: $revision", "DiagramForge revision: $actual", "SDK: $(& dotnet --version)") | Set-Content (Join-Path $output 'environment.txt')
    $escaped = [Security.SecurityElement]::Escape($projectRef)
    @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <PlatformTarget>x64</PlatformTarget>
  </PropertyGroup>
  <ItemGroup><ProjectReference Include="$escaped" /></ItemGroup>
</Project>
"@ | Set-Content (Join-Path $project 'Probe.csproj')
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Probe.cs.txt') -Destination (Join-Path $project 'Program.cs')
    & dotnet run --project (Join-Path $project 'Probe.csproj') -- $PSScriptRoot $output
    if ($LASTEXITCODE -ne 0) { throw "Atlas probe failed with exit $LASTEXITCODE; retain output and diagnostics." }
} finally {
    Remove-Item -LiteralPath $project -Recurse -Force
}
