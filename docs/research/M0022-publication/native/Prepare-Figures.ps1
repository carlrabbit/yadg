param([Parameter(Mandatory=$true)][string]$OutputPath)
$ErrorActionPreference = 'Stop'
$repo = (& git -C $PSScriptRoot rev-parse --show-toplevel).Trim()
if ($LASTEXITCODE -ne 0) { throw 'Cannot locate YADG checkout.' }
$pin = (Get-Content (Join-Path $repo 'eng/diagramforge-pin.json') -Raw | ConvertFrom-Json).revision
if ($pin -ne 'cbb84ee62df8c9680a6d1b597d388b18c7b6e862') { throw 'Proof plans must be reviewed against a changed DiagramForge pin.' }
& (Join-Path $repo 'eng/check-diagramforge.ps1')
$themeDir = Join-Path $PSScriptRoot '../../M0022-diagram-atlas/themes'
$output = [IO.Path]::GetFullPath($OutputPath)
if (Test-Path -LiteralPath $output) { throw 'Use a fresh output directory.' }
$project = Join-Path ([IO.Path]::GetTempPath()) ('yadg-proof-figures-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $project | Out-Null
try {
    $ref = [Security.SecurityElement]::Escape((Join-Path $repo 'src/Yadg.Core/Yadg.Core.csproj'))
    @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <PlatformTarget>x64</PlatformTarget>
  </PropertyGroup>
  <ItemGroup><ProjectReference Include="$ref" /></ItemGroup>
</Project>
"@ | Set-Content (Join-Path $project 'Figures.csproj')
    Copy-Item (Join-Path $PSScriptRoot 'PrepareFigures.cs.txt') (Join-Path $project 'Program.cs')
    & dotnet run --project (Join-Path $project 'Figures.csproj') -- $PSScriptRoot $themeDir $output
    $result = $LASTEXITCODE
    if (Test-Path $output) {
        @("YADG revision: $(& git -C $repo rev-parse HEAD)", "DiagramForge revision: $pin", "SDK: $(& dotnet --version)") | Set-Content (Join-Path $output 'environment.txt')
    }
    if ($result -ne 0) { throw "Proof illustration preparation failed ($result); retain actual files and diagnostics." }
} finally { Remove-Item -LiteralPath $project -Recurse -Force }
