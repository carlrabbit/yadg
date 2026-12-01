# M0015 installed-candidate release smoke. It never builds or packs: it installs the exact package supplied and drives the installed shim.
param(
    [Parameter(Mandatory = $true)][string] $PackagePath,
    [string] $EvidenceRoot = (Join-Path (Split-Path -Parent $PSScriptRoot) 'artifacts/release/evidence/M0015'),
    [string] $LibreOfficePath = 'C:\Program Files\LibreOffice\program\soffice.com'
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$sample = Join-Path $repo 'tests/release/m0015-consumer/workspace'
$evidence = [IO.Path]::GetFullPath($EvidenceRoot)
$run = Join-Path $evidence ('run-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
$root = Join-Path $run 'work'
$logs = Join-Path $run 'logs'
$outputs = Join-Path $run 'outputs'
New-Item -ItemType Directory -Force -Path $root, $logs, $outputs | Out-Null
$userProfile = [regex]::Escape($env:USERPROFILE)
$checks = New-Object System.Collections.Generic.List[object]
$hostInfo = [ordered]@{}
$status = 'failed'
$failure = $null

function Add-Check([string] $Name, [bool] $Passed, [string] $Detail) {
    $checks.Add([ordered]@{ name = $Name; passed = $Passed; detail = $Detail })
    if (-not $Passed) { throw "Check failed: $Name. $Detail" }
    Write-Output "PASS $Name"
}

function Save-Log([string] $Name, $Result) {
    $text = "exit=$($Result.ExitCode) seconds=$($Result.Seconds)`r`n--- stdout`r`n$($Result.Stdout)`r`n--- stderr`r`n$($Result.Stderr)"
    $text = [regex]::Replace($text, $userProfile, '%USERPROFILE%', 'IgnoreCase')
    Set-Content -LiteralPath (Join-Path $logs "$Name.txt") -Value $text -Encoding utf8
}

function Invoke-Tool([string] $Exe, [string[]] $Arguments, [string] $Directory, [hashtable] $Environment = @{}) {
    $info = [System.Diagnostics.ProcessStartInfo]::new($Exe)
    foreach ($argument in $Arguments) { $info.ArgumentList.Add($argument) }
    $info.WorkingDirectory = $Directory
    $info.UseShellExecute = $false
    $info.RedirectStandardOutput = $true
    $info.RedirectStandardError = $true
    foreach ($key in $Environment.Keys) { $info.Environment[$key] = [string] $Environment[$key] }
    $timer = [Diagnostics.Stopwatch]::StartNew()
    $process = [System.Diagnostics.Process]::Start($info)
    $stdout = $process.StandardOutput.ReadToEndAsync()
    $stderr = $process.StandardError.ReadToEndAsync()
    if (-not $process.WaitForExit(900000)) { $process.Kill($true); throw "Timed out running $Exe." }
    $process.WaitForExit()
    [pscustomobject]@{ ExitCode = $process.ExitCode; Stdout = $stdout.Result; Stderr = $stderr.Result; Seconds = [math]::Round($timer.Elapsed.TotalSeconds, 2) }
}

function Invoke-Yadg([string] $Name, [string] $Directory, [string[]] $Arguments) {
    $result = Invoke-Tool $script:yadg $Arguments $Directory
    Save-Log $Name $result
    return $result
}

function Get-Sha256([string] $Path) { (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash }

function Get-Tree([string] $Directory) {
    Get-ChildItem -LiteralPath $Directory -Recurse -File | Sort-Object FullName | ForEach-Object {
        [pscustomobject]@{ path = [IO.Path]::GetRelativePath($Directory, $_.FullName).Replace('\', '/'); sha256 = Get-Sha256 $_.FullName }
    }
}

function Read-ZipText($archive, [string] $entryName) {
    $entry = $archive.GetEntry($entryName)
    if ($null -eq $entry) { return $null }
    $reader = [IO.StreamReader]::new($entry.Open())
    try { return $reader.ReadToEnd() } finally { $reader.Dispose() }
}

try {
    # 1. Package identity and hygiene.
    $props = [xml](Get-Content -LiteralPath (Join-Path $repo 'Directory.Build.props') -Raw)
    $version = [string]$props.Project.PropertyGroup.VersionPrefix
    $package = [IO.Path]::GetFullPath($PackagePath)
    Add-Check 'package-path' ((Test-Path -LiteralPath $package -PathType Leaf) -and ([IO.Path]::GetFileName($package) -eq "Yadg.$version.nupkg")) "Expected Yadg.$version.nupkg at $package."
    $packageSha = Get-Sha256 $package
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [IO.Compression.ZipFile]::OpenRead($package)
    try {
        $entries = @($archive.Entries | ForEach-Object { $_.FullName })
        $nuspecEntry = $archive.Entries | Where-Object { $_.FullName -like '*.nuspec' } | Select-Object -First 1
        $reader = [IO.StreamReader]::new($nuspecEntry.Open()); try { [xml] $nuspec = $reader.ReadToEnd() } finally { $reader.Dispose() }
        $meta = $nuspec.package.metadata
        Add-Check 'package-identity' (([string]$meta.id -eq 'Yadg') -and ([string]$meta.version -eq $version)) "Found $($meta.id) $($meta.version)."
        $packageType = @($meta.packageTypes.packageType | ForEach-Object { $_.name })
        Add-Check 'package-dotnet-tool' ($packageType -contains 'DotnetTool') "Package types: $($packageType -join ', ')."
        $hasYadgDll = @($entries | Where-Object { $_ -match '^tools/.*/yadg\.dll$' }).Count -gt 0
        Add-Check 'package-command' $hasYadgDll 'Tool runtime yadg.dll is present.'
        Add-Check 'package-license-readme' (($entries -contains 'LICENSE') -and ($entries -contains 'README.md') -and ($entries -contains 'THIRD-PARTY-NOTICES/DiagramForge/LICENSE')) 'README, MIT and bundled DiagramForge notice are present.'
        $hasDiagramForgeDll = @($entries | Where-Object { $_ -match '^tools/.*/DiagramForge\.dll$' }).Count -gt 0
        Add-Check 'package-bundled-diagramforge' $hasDiagramForgeDll 'DiagramForge runtime is bundled in the tool.'
        $dependencies = @($meta.dependencies.group.dependency + $meta.dependencies.dependency | Where-Object { $_ } | ForEach-Object { [string]$_.id })
        Add-Check 'package-no-separate-diagramforge' (-not ($dependencies -contains 'DiagramForge')) "Dependencies: $($dependencies -join ', ')."
        $forbidden = @($entries | Where-Object { $_ -match '(^|/)(\.git|\.execution|\.review|artifacts|tests|fixtures|bin|obj)/' -or $_ -match 'Microsoft\.Office\.(Interop|Core)' -or $_ -match '(?i)(\.env|credential|secret)' })
        Add-Check 'package-hygiene' ($forbidden.Count -eq 0) "Forbidden entries: $($forbidden -join ', ')."
        $packagedYadg = $archive.Entries | Where-Object { $_.FullName -match '^tools/.*/yadg\.dll$' } | Select-Object -First 1
        $packagedDll = Join-Path $root 'packaged-yadg.dll'
        [IO.Compression.ZipFileExtensions]::ExtractToFile($packagedYadg, $packagedDll, $true)
        $packagedDllSha = Get-Sha256 $packagedDll
    } finally { $archive.Dispose() }
    $hostInfo['package'] = [ordered]@{ id = 'Yadg'; version = $version; sha256 = $packageSha; file = [IO.Path]::GetFileName($package); entryCount = $entries.Count }

    # 2. Isolated installation from exactly this package. The package is self-contained (no NuGet dependencies), so the only source is the candidate directory.
    $candidateFeed = Join-Path $root 'candidate-feed'
    New-Item -ItemType Directory -Force -Path $candidateFeed | Out-Null
    Copy-Item -LiteralPath $package -Destination $candidateFeed
    $nugetConfig = Join-Path $root 'nuget.config'
    Set-Content -LiteralPath $nugetConfig -Encoding utf8 -Value @"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="candidate" value="$candidateFeed" />
  </packageSources>
</configuration>
"@
    $toolPath = Join-Path $root 'tool'
    $install = Invoke-Tool 'dotnet' @('tool', 'install', 'Yadg', '--version', $version, '--tool-path', $toolPath, '--configfile', $nugetConfig) $root @{ NUGET_PACKAGES = (Join-Path $root 'nuget-packages') }
    Save-Log 'install' $install
    Add-Check 'isolated-install' ($install.ExitCode -eq 0) "dotnet tool install exit $($install.ExitCode): $($install.Stderr)"
    $script:yadg = Join-Path $toolPath 'yadg.exe'
    Add-Check 'shim-present' (Test-Path -LiteralPath $script:yadg -PathType Leaf) "Shim at $script:yadg."
    $installedDll = Get-ChildItem -LiteralPath $toolPath -Recurse -Filter 'yadg.dll' | Select-Object -First 1
    Add-Check 'installed-runtime-identity' ((Get-Sha256 $installedDll.FullName) -eq $packagedDllSha) 'Installed yadg.dll matches the packaged yadg.dll byte for byte.'
    $versionResult = Invoke-Yadg 'version' $root @('--version')
    Add-Check 'installed-version' (($versionResult.ExitCode -eq 0) -and ($versionResult.Stdout.Trim() -eq $version) -and ($versionResult.Stderr.Trim() -eq '')) "stdout '$($versionResult.Stdout.Trim())' exit $($versionResult.ExitCode)."
    # Selected runtime evidence: a bounded apphost trace of the installed shim, keeping only the framework selection lines.
    $hostTrace = Join-Path $root 'host-trace.txt'
    $null = Invoke-Tool $script:yadg @('--version') $root @{ COREHOST_TRACE = '1'; COREHOST_TRACEFILE = $hostTrace }
    $chose = @(Get-Content -LiteralPath $hostTrace | Where-Object { $_ -match 'Chose FX version' })
    Set-Content -LiteralPath (Join-Path $logs 'host-trace-framework-selection.txt') -Encoding utf8 -Value $chose
    $selectedRuntime = if (($chose -join "`n") -match 'Microsoft\.NETCore\.App\\(\d+\.\d+\.\d+)\]') { $Matches[1] } else { 'unknown' }
    Add-Check 'selected-runtime-net10' ($selectedRuntime -match '^10\.0\.\d+$') "Installed shim selected Microsoft.NETCore.App $selectedRuntime."
    $hostInfo['installedTool'] = [ordered]@{ path = 'isolated --tool-path (not a global tool)'; runtimeMatchesPackage = $true; selectedFramework = "Microsoft.NETCore.App $selectedRuntime"; selectionEvidence = 'COREHOST_TRACE apphost trace, logs/host-trace-framework-selection.txt' }
    $hostInfo['sdk'] = [ordered]@{ repositoryRoot = (dotnet --version); listSdks = @(dotnet --list-sdks) ; selection = 'repository global.json (stable 10.0 band, prerelease disallowed)' }

    # 3. Startup and help surface, with no workspace.
    $helpCommands = [ordered]@{
        'help-root' = @('--help'); 'help-init' = @('init', '--help'); 'help-check' = @('check', '--help'); 'help-inspect' = @('inspect', '--help')
        'help-inspect-styles' = @('inspect', 'styles', '--help'); 'help-inspect-template' = @('inspect', 'template', '--help'); 'help-build' = @('build', '--help')
        'help-render' = @('render', '--help'); 'help-publish' = @('publish', '--help'); 'help-document' = @('document', '--help')
        'help-presentation' = @('presentation', '--help'); 'help-debug' = @('debug', '--help'); 'help-debug-cancellation' = @('debug', 'cancellation', '--help')
    }
    foreach ($name in $helpCommands.Keys) {
        $help = Invoke-Yadg $name $root $helpCommands[$name]
        Add-Check $name (($help.ExitCode -eq 0) -and ($help.Stdout.Trim().Length -gt 0) -and ($help.Stderr.Trim().Length -eq 0) -and ($help.Seconds -lt 20)) "exit $($help.ExitCode), stdout $($help.Stdout.Length) chars, stderr $($help.Stderr.Length) chars, $($help.Seconds)s."
    }
    $render = Get-Content -LiteralPath (Join-Path $logs 'help-render.txt') -Raw
    Add-Check 'help-renderer-surface' (($render -match 'word') -and ($render -match 'libreoffice') -and ($render -match '--renderer-path')) 'render help names renderer IDs and --renderer-path.'
    $publishHelp = Get-Content -LiteralPath (Join-Path $logs 'help-publish.txt') -Raw
    Add-Check 'help-publish-surface' ($publishHelp -match '--publish-path') 'publish help names --publish-path.'
    $checkHelp = Get-Content -LiteralPath (Join-Path $logs 'help-check.txt') -Raw
    Add-Check 'help-check-surface' (($checkHelp -match '--list') -and ($checkHelp -match '--yolo')) 'check help names --list and --yolo.'

    # 4. Bootstrap: clean init, schema-v1 defaults, no generated output, conflict preserves bytes.
    $bootstrap = Join-Path $root 'bootstrap'
    $init = Invoke-Yadg 'init' $root @('init', '--workspace', $bootstrap)
    Add-Check 'init-success' ($init.ExitCode -eq 0) "init exit $($init.ExitCode): $($init.Stderr)"
    $bootstrapNames = @(Get-ChildItem -LiteralPath $bootstrap | ForEach-Object { $_.Name } | Sort-Object)
    $expectedNames = @('YADG.md', 'YadgTemplates', 'content.md') | Sort-Object
    Add-Check 'init-owned-paths' (($bootstrapNames -join ',') -eq ($expectedNames -join ',')) "Top-level entries: $($bootstrapNames -join ', ')."
    Add-Check 'init-empty-templates' (@(Get-ChildItem -LiteralPath (Join-Path $bootstrap 'YadgTemplates') -Force).Count -eq 0) 'YadgTemplates is empty.'
    $yadgMd = Get-Content -LiteralPath (Join-Path $bootstrap 'YADG.md') -Raw
    Add-Check 'init-schema-defaults' (($yadgMd -match '(?m)^yadg:\s*$') -and ($yadgMd -match '(?m)^\s+version:\s*1\s*$') -and ($yadgMd -cnotmatch '(?m)^(presentations|diagrams|publish|markdown|references|values):') -and ($yadgMd -match 'DOCX') -and ($yadgMd -match 'PPTX')) 'YADG.md has active schema v1 only, optional settings inactive, DOCX and PPTX guidance.'
    Add-Check 'init-no-output' (-not (Test-Path (Join-Path $bootstrap 'YadgPreWords')) -and -not (Test-Path (Join-Path $bootstrap 'YadgPresentations'))) 'No generated output at init.'
    $pristine = Join-Path $root 'bootstrap-pristine'
    Copy-Item -LiteralPath $bootstrap -Destination $pristine -Recurse
    $bootstrapBefore = Get-Tree $bootstrap | ConvertTo-Json -Compress
    $second = Invoke-Yadg 'init-second' $root @('init', '--workspace', $bootstrap)
    Add-Check 'init-conflict-rejected' ($second.ExitCode -ne 0) "second init exit $($second.ExitCode)."
    Add-Check 'init-conflict-preserves-bytes' ((Get-Tree $bootstrap | ConvertTo-Json -Compress) -eq $bootstrapBefore) 'Second init preserved every byte.'
    $hostInfo['bootstrap'] = [ordered]@{ entries = $bootstrapNames; secondInitExit = $second.ExitCode }

    # 5. Mixed workspace from the committed consumer sample and committed template fixtures.
    $ws = Join-Path $root 'workspace'
    New-Item -ItemType Directory -Force -Path $ws | Out-Null
    Copy-Item -Path (Join-Path $sample '*') -Destination $ws -Recurse
    New-Item -ItemType Directory -Force -Path (Join-Path $ws 'YadgTemplates') | Out-Null
    $wordFixture = Join-Path $repo 'tests/fixtures/m0021/word-origin-captioned.docx'
    $deckFixture = Join-Path $repo 'tests/fixtures/m0018/powerpoint-origin.pptx'
    Copy-Item -LiteralPath $wordFixture -Destination (Join-Path $ws 'YadgTemplates/report.docx')
    Copy-Item -LiteralPath $deckFixture -Destination (Join-Path $ws 'YadgTemplates/overview.pptx')
    $fixtureIdentity = [ordered]@{ report_docx = Get-Sha256 $wordFixture; overview_pptx = Get-Sha256 $deckFixture }
    $list = Invoke-Yadg 'workspace-check-list' $ws @('check', '--list')
    Add-Check 'workspace-check-list' (($list.ExitCode -eq 0) -and ($list.Stdout -match 'report\.docx') -and ($list.Stdout -match 'overview')) 'check --list names the DOCX template and the named deck.'
    $check = Invoke-Yadg 'workspace-check' $ws @('check')
    Add-Check 'workspace-check' (($check.ExitCode -eq 0) -and ($check.Stdout -match 'check: valid')) "check exit $($check.ExitCode): $($check.Stderr)"
    $styles = Invoke-Yadg 'inspect-styles' $ws @('inspect', 'styles', '--template', 'report.docx')
    Add-Check 'inspect-styles' ($styles.ExitCode -eq 0) "inspect styles exit $($styles.ExitCode)."
    $template = Invoke-Yadg 'inspect-template' $ws @('inspect', 'template', '--template', 'report.docx')
    Add-Check 'inspect-template' ($template.ExitCode -eq 0) "inspect template exit $($template.ExitCode)."
    $build = Invoke-Yadg 'workspace-build' $ws @('build')
    Add-Check 'workspace-build' ($build.ExitCode -eq 0) "build exit $($build.ExitCode): $($build.Stderr)"
    $deck = Invoke-Yadg 'presentation-build-id' $ws @('presentation', 'build', '--id', 'overview', '--workspace', $ws)
    Add-Check 'presentation-build-id' ($deck.ExitCode -eq 0) "selected deck exit $($deck.ExitCode): $($deck.Stderr)"

    $authoredDocx = Join-Path $ws 'YadgPreWords/report.docx'
    $authoredDeck = Join-Path $ws 'YadgPresentations/overview.pptx'
    Add-Check 'authored-outputs-exist' ((Test-Path $authoredDocx) -and (Test-Path $authoredDeck)) 'Authored DOCX and PPTX exist.'
    $docxArchive = [IO.Compression.ZipFile]::OpenRead($authoredDocx)
    try {
        $documentXml = Read-ZipText $docxArchive 'word/document.xml'
        $svgParts = @($docxArchive.Entries | Where-Object { $_.FullName -match '(^|/)media/[^/]+\.svg$' })
        $svgText = (@($svgParts | ForEach-Object { $r = [IO.StreamReader]::new($_.Open()); try { $r.ReadToEnd() } finally { $r.Dispose() } })) -join "`n"
        Add-Check 'docx-native-svg' (($svgParts.Count -ge 2) -and ($documentXml -match 'svgBlip')) "SVG parts: $($svgParts.Count)."
        Add-Check 'docx-svg-labels' (($svgText -match 'Service') -and ($svgText -match 'Worker') -and ($svgText -match 'Plan') -and ($svgText -match 'Build') -and ($svgText -match 'Release')) 'Built-in and DiagramForge SVG labels, including separate-edge flow nodes, are present.'
        Add-Check 'docx-value-and-no-tags' (($documentXml -match 'Installed YADG 1\.2\.0 release candidate') -and ($documentXml -notmatch '\{\{')) 'Workspace value substituted; no unresolved visible tags in body.'
        Add-Check 'docx-caption-references' (($documentXml -match 'Figure') -and ($documentXml -match 'SEQ')) 'Numbered figure caption fields are present.'
    } finally { $docxArchive.Dispose() }
    $deckArchive = [IO.Compression.ZipFile]::OpenRead($authoredDeck)
    try {
        $slideXml = (@($deckArchive.Entries | Where-Object { $_.FullName -match '^ppt/slides/slide\d+\.xml$' } | ForEach-Object { $r = [IO.StreamReader]::new($_.Open()); try { $r.ReadToEnd() } finally { $r.Dispose() } })) -join "`n"
        $deckSvg = (@($deckArchive.Entries | Where-Object { $_.FullName -match '(^|/)media/[^/]+\.svg$' } | ForEach-Object { $r = [IO.StreamReader]::new($_.Open()); try { $r.ReadToEnd() } finally { $r.Dispose() } })) -join "`n"
        Add-Check 'pptx-native-structure' (($slideXml -match '<p:pic') -and ($slideXml -match 'svgBlip') -and ($slideXml -match '<a:tbl') -and ($slideXml -match 'Narrative overview') -and ($slideXml -notmatch '\{\{')) 'Slides contain native pictures with SVG, a native table, editable title text and no leaked markers.'
        Add-Check 'pptx-svg-labels' (($deckSvg -match 'Edge') -and ($deckSvg -match 'Worker') -and ($deckSvg -match 'Release')) 'Deck SVG labels are present.'
    } finally { $deckArchive.Dispose() }
    $hostInfo['fixtures'] = $fixtureIdentity

    # 6. Direct and selected authoring. Direct mode reads only --config; workspace mode reads YADG.md.
    $direct = Join-Path $root 'direct'
    New-Item -ItemType Directory -Force -Path $direct | Out-Null
    $directConfig = Join-Path $direct 'direct.yaml'
    Set-Content -LiteralPath $directConfig -Encoding utf8 -Value @('yadg:', '  version: 1', 'values:', '  story-value: "Direct installed candidate"', 'diagrams:', '  autoDetect: true')
    $directDocx = Join-Path $direct 'direct-report.docx'
    $directDoc = Invoke-Yadg 'direct-document-build' $ws @('document', 'build', '--template', (Join-Path $ws 'YadgTemplates/report.docx'), '--source', (Join-Path $ws 'content.md'), '--output', $directDocx, '--config', $directConfig)
    Add-Check 'direct-document-build' ($directDoc.ExitCode -eq 0) "direct document exit $($directDoc.ExitCode): $($directDoc.Stderr)"
    $directDeck = Join-Path $direct 'direct-overview.pptx'
    $directPptx = Invoke-Yadg 'direct-presentation-build' $ws @('presentation', 'build', '--template', (Join-Path $ws 'YadgTemplates/overview.pptx'), '--source', (Join-Path $ws 'slides/overview.md'), '--output', $directDeck, '--config', $directConfig)
    Add-Check 'direct-presentation-build' ($directPptx.ExitCode -eq 0) "direct deck exit $($directPptx.ExitCode): $($directPptx.Stderr)"
    $directArchive = [IO.Compression.ZipFile]::OpenRead($directDocx)
    try { $directText = Read-ZipText $directArchive 'word/document.xml' } finally { $directArchive.Dispose() }
    Add-Check 'direct-config-value' ($directText -match 'Direct installed candidate') 'Direct DOCX uses the explicit --config value.'
    # Ambient isolation: a malformed workspace YADG.md must not affect direct mode, but must fail workspace mode.
    $ambient = Join-Path $ws 'YADG.md'
    $ambientBackup = Join-Path $root 'YADG.md.original'
    Copy-Item -LiteralPath $ambient -Destination $ambientBackup
    $savedAmbientSha = Get-Sha256 $ambient
    try {
        Set-Content -LiteralPath $ambient -Encoding utf8 -Value 'not: [valid'
        $isolated = Invoke-Yadg 'direct-ignores-ambient' $ws @('document', 'build', '--template', (Join-Path $ws 'YadgTemplates/report.docx'), '--source', (Join-Path $ws 'content.md'), '--output', (Join-Path $direct 'isolated-report.docx'), '--config', $directConfig)
        Add-Check 'direct-ignores-ambient-yadg' ($isolated.ExitCode -eq 0) "direct build with malformed ambient YADG.md exit $($isolated.ExitCode)."
        $ambientCheck = Invoke-Yadg 'workspace-rejects-malformed-yadg' $ws @('check')
        Add-Check 'workspace-reads-yadg' (($ambientCheck.ExitCode -eq 2) -and ($ambientCheck.Stdout.Trim() -eq '')) "workspace check exit $($ambientCheck.ExitCode) with empty stdout."
    } finally { Copy-Item -LiteralPath $ambientBackup -Destination $ambient -Force }
    Add-Check 'ambient-restored' ((Get-Sha256 $ambient) -eq $savedAmbientSha) 'Workspace YADG.md restored byte for byte.'
    $conflict = Invoke-Yadg 'conflicting-modes' $ws @('presentation', 'build', '--id', 'overview', '--template', (Join-Path $ws 'YadgTemplates/overview.pptx'))
    Add-Check 'conflicting-direct-selected' (($conflict.ExitCode -eq 1) -and ($conflict.Stdout.Trim() -eq '')) "Conflicting mode exit $($conflict.ExitCode) with empty stdout."
    $hostInfo['directAuthoring'] = [ordered]@{ docx = (Get-Sha256 $directDocx); pptx = (Get-Sha256 $directDeck) }

    # 7. CLI streams, exit classes, retired configuration, strict preservation and YOLO behavior on disposable copies.
    $failures = Join-Path $root 'failures'
    New-Item -ItemType Directory -Force -Path $failures | Out-Null
    $invalid = Invoke-Yadg 'invalid-option' $ws @('check', '--no-such-option')
    Add-Check 'invalid-invocation-exit-1' (($invalid.ExitCode -eq 1) -and ($invalid.Stdout.Trim() -eq '') -and ($invalid.Stderr.Trim() -ne '')) "exit $($invalid.ExitCode), empty stdout, stderr on stderr."
    $badConfig = Join-Path $failures 'bad.yaml'
    Set-Content -LiteralPath $badConfig -Encoding utf8 -Value @('yadg:', '  version: 2')
    $badExplicit = Invoke-Yadg 'invalid-explicit-config' $ws @('document', 'build', '--template', (Join-Path $ws 'YadgTemplates/report.docx'), '--source', (Join-Path $ws 'content.md'), '--output', (Join-Path $failures 'never.docx'), '--config', $badConfig)
    Add-Check 'invalid-explicit-config-exit-2' (($badExplicit.ExitCode -eq 2) -and ($badExplicit.Stdout.Trim() -eq '') -and ($badExplicit.Stderr -match 'YADG-') -and -not (Test-Path (Join-Path $failures 'never.docx'))) "exit $($badExplicit.ExitCode), no output file."
    $mermaid = Join-Path $failures 'mermaid'
    Copy-Item -Path $ws -Destination $mermaid -Recurse
    $fence = '```'
    Add-Content -LiteralPath (Join-Path $mermaid 'content.md') -Value ("`n" + $fence + 'mermaid {#legacy caption="Legacy"}' + "`ngraph LR`n  A --> B`n" + $fence)
    $retiredFence = Invoke-Yadg 'retired-mermaid-fence' $mermaid @('check')
    Add-Check 'retired-mermaid-exit-2' (($retiredFence.ExitCode -eq 2) -and ($retiredFence.Stderr -match 'YADG-MIGRATE-MERMAID-001')) "exit $($retiredFence.ExitCode)."
    $producers = Join-Path $failures 'producers'
    Copy-Item -Path $ws -Destination $producers -Recurse
    $producerYaml = (Get-Content -LiteralPath (Join-Path $producers 'YADG.md') -Raw) -replace "(?m)^publish:", "producers: {}`npublish:"
    Set-Content -LiteralPath (Join-Path $producers 'YADG.md') -Encoding utf8 -Value $producerYaml
    $retiredProducers = Invoke-Yadg 'retired-producers-root' $producers @('check')
    Add-Check 'retired-producers-exit-2' (($retiredProducers.ExitCode -eq 2) -and ($retiredProducers.Stderr -match 'YADG-MIGRATE-PRODUCERS-001')) "exit $($retiredProducers.ExitCode)."
    $preserve = Join-Path $failures 'preserve'
    Copy-Item -Path $ws -Destination $preserve -Recurse
    $priorDocx = Get-Sha256 (Join-Path $preserve 'YadgPreWords/report.docx')
    Add-Content -LiteralPath (Join-Path $preserve 'content.md') -Value "`nA [broken target](#no-such-id) is a strict error."
    $strictFail = Invoke-Yadg 'strict-failure-preserves' $preserve @('build')
    Add-Check 'strict-failure-exit-2' ($strictFail.ExitCode -eq 2 -and $strictFail.Stdout.Trim() -eq '') "exit $($strictFail.ExitCode)."
    Add-Check 'strict-failure-preserves-prior-output' ((Get-Sha256 (Join-Path $preserve 'YadgPreWords/report.docx')) -eq $priorDocx) 'Prior authored DOCX bytes are unchanged after strict failure.'
    $yolo = Join-Path $failures 'yolo'
    Copy-Item -Path $ws -Destination $yolo -Recurse
    Add-Content -LiteralPath (Join-Path $yolo 'content.md') -Value "`n- Recoverable list point one`n- Recoverable list point two"
    $strictList = Invoke-Yadg 'strict-list-unresolved' $yolo @('build')
    Add-Check 'strict-unresolved-list-exit-2' ($strictList.ExitCode -eq 2) "strict build exit $($strictList.ExitCode)."
    $yoloBuild = Invoke-Yadg 'yolo-recovery' $yolo @('build', '--yolo')
    Add-Check 'yolo-recovery-exit-0-with-degradation' (($yoloBuild.ExitCode -eq 0) -and ($yoloBuild.Stderr -match '(?i)yolo|degrad|recover|fallback')) "YOLO exit $($yoloBuild.ExitCode); degradation on stderr: $($yoloBuild.Stderr.Trim().Length -gt 0)."
    $fatal = Join-Path $failures 'fatal-diagramforge'
    Copy-Item -Path $ws -Destination $fatal -Recurse
    Add-Content -LiteralPath (Join-Path $fatal 'content.md') -Value ("`n" + $fence + 'diagramforge {#broken}' + "`nthis is not native DiagramForge source`n" + $fence)
    $fatalYolo = Invoke-Yadg 'fatal-diagramforge-yolo' $fatal @('build', '--yolo')
    Add-Check 'fatal-explicit-diagramforge-yolo-exit-2' (($fatalYolo.ExitCode -eq 2) -and ($fatalYolo.Stderr -match 'YADG-DIAGRAMFORGE')) "YOLO exit $($fatalYolo.ExitCode)."
    # A1 chained-edge contract through the installed shim: a chained native flowchart is rejected, not rendered.
    $chainedDir = Join-Path $failures 'chained-flowchart'
    Copy-Item -Path $ws -Destination $chainedDir -Recurse
    $chainedFence = '```'
    Add-Content -LiteralPath (Join-Path $chainedDir 'content.md') -Value ("`n" + $chainedFence + 'diagramforge {#chain-check}' + "`nflowchart LR`n  A[Plan] --> B[Build] --> C[Release]`n" + $chainedFence)
    $chainedBuild = Invoke-Yadg 'chained-flowchart-yolo' $chainedDir @('build', '--yolo')
    Add-Check 'chained-flowchart-rejected-exit-2' (($chainedBuild.ExitCode -eq 2) -and ($chainedBuild.Stderr -match 'YADG-DIAGRAMFORGE-003') -and ($chainedBuild.Stderr -match 'one edge per line') -and ($chainedBuild.Stderr -match 'chain-check')) "YOLO chained build exit $($chainedBuild.ExitCode) with figure and guidance."
    $renderConflict = Invoke-Yadg 'render-word-with-renderer-path' $ws @('render', '--renderer', 'word', '--renderer-path', $LibreOfficePath)
    Add-Check 'render-incompatible-options-exit-1' ($renderConflict.ExitCode -eq 1) "exit $($renderConflict.ExitCode)."

    # 8. Real supported consumers through the installed shim, each in a disposable copy of the authored workspace.
    $officeWord = Join-Path $root 'office-word'
    Copy-Item -Path $ws -Destination $officeWord -Recurse
    $word = Invoke-Yadg 'render-word' $officeWord @('render', '--renderer', 'word')
    Add-Check 'word-finalization' ($word.ExitCode -eq 0 -and (Test-Path (Join-Path $officeWord 'YadgWords/report.docx'))) "Word render exit $($word.ExitCode): $($word.Stderr)"
    $wordVersion = if ($word.Stdout -match '\(([0-9.]+)\)') { $Matches[1] } else { 'unknown' }
    $hostInfo['word'] = [ordered]@{ version = $wordVersion }
    Copy-Item -LiteralPath (Join-Path $officeWord 'YadgWords/report.docx') -Destination (Join-Path $outputs 'finalized-word.docx')
    $officeLo = Join-Path $root 'office-libreoffice'
    Copy-Item -Path $ws -Destination $officeLo -Recurse
    $lo = Invoke-Yadg 'render-libreoffice-verbose' $officeLo @('render', '--renderer', 'libreoffice', '--renderer-path', $LibreOfficePath, '--verbose')
    Add-Check 'libreoffice-finalization' ($lo.ExitCode -eq 0 -and (Test-Path (Join-Path $officeLo 'YadgPdfs/report.pdf'))) "LibreOffice render exit $($lo.ExitCode): $($lo.Stderr)"
    $phases = @('runtime/executable resolution', 'version/runtime discovery', 'UNO connect', 'document load', 'DOCX save', 'PDF export')
    $positions = @($phases | ForEach-Object { $lo.Stderr.IndexOf("phase complete: $_") })
    $ordered = ($positions -notcontains -1)
    for ($i = 1; $ordered -and $i -lt $positions.Count; $i++) { if ($positions[$i] -le $positions[$i - 1]) { $ordered = $false } }
    Add-Check 'libreoffice-verbose-phases-ordered' $ordered 'Verbose LibreOffice phases appear in order.'
    $loVersion = if ($lo.Stdout -match 'LibreOffice ([0-9.]+)') { $Matches[1] } else { 'unknown' }
    $hostInfo['libreOffice'] = [ordered]@{ version = $loVersion; path = $LibreOfficePath }
    Copy-Item -LiteralPath (Join-Path $officeLo 'YadgWords/report.docx') -Destination (Join-Path $outputs 'finalized-libreoffice.docx')
    Copy-Item -LiteralPath (Join-Path $officeLo 'YadgPdfs/report.pdf') -Destination (Join-Path $outputs 'finalized-libreoffice.pdf')
    Copy-Item -LiteralPath $authoredDocx -Destination (Join-Path $outputs 'authored-report.docx')
    Copy-Item -LiteralPath $authoredDeck -Destination (Join-Path $outputs 'overview.pptx')

    # Native deck consumption. Original authored PPTX stays untouched; applications work on copies.
    $consumer = Join-Path $root 'consumer'
    New-Item -ItemType Directory -Force -Path $consumer | Out-Null
    $ppCopy = Join-Path $consumer 'powerpoint-copy.pptx'
    Copy-Item -LiteralPath $authoredDeck -Destination $ppCopy
    $pp = New-Object -ComObject PowerPoint.Application
    try {
        $ppVersion = [string]$pp.Version
        $presentation = $pp.Presentations.Open($ppCopy, $true, $false, $false)
        try {
            $slideCount = $presentation.Slides.Count
            $slideDir = Join-Path $run 'observations/powerpoint'
            New-Item -ItemType Directory -Force -Path $slideDir | Out-Null
            foreach ($i in 3, 4) { $presentation.Slides.Item($i).Export((Join-Path $slideDir "slide$i.png"), 'PNG', 1280, 720) }
        } finally { $presentation.Close() }
    } finally { $pp.Quit() }
    Add-Check 'powerpoint-opens-deck' ($slideCount -eq 5) "PowerPoint $ppVersion opened $slideCount slides."
    $hostInfo['powerPoint'] = [ordered]@{ version = $ppVersion; slides = $slideCount }
    $impressDir = Join-Path $consumer 'impress'
    New-Item -ItemType Directory -Force -Path $impressDir | Out-Null
    Copy-Item -LiteralPath $authoredDeck -Destination (Join-Path $impressDir 'overview.pptx')
    # LibreOffice's first-run profile creation aborts (0xC0000409 in soffice.bin) for long profile paths; observed at about 150+ characters.
    # The Impress profile therefore uses a short disposable directory under the temporary root. The input deck stays in the run folder.
    $impressProfileRoot = Join-Path ([IO.Path]::GetTempPath()) ('yadg-m0015-impress-' + [guid]::NewGuid().ToString('N').Substring(0, 8))
    $profile = 'file:///' + ($impressProfileRoot -replace '\\', '/')
    $impress = Invoke-Tool $LibreOfficePath @("-env:UserInstallation=$profile", '--headless', '--convert-to', 'pdf', 'overview.pptx', '--outdir', $impressDir) $impressDir
    Save-Log 'impress-convert' $impress
    Remove-Item -LiteralPath $impressProfileRoot -Recurse -Force -ErrorAction SilentlyContinue
    Add-Check 'impress-opens-deck' (($impress.ExitCode -eq 0) -and (Test-Path (Join-Path $impressDir 'overview.pdf'))) "Impress conversion exit $($impress.ExitCode)."
    $impressPdf = Join-Path $impressDir 'overview.pdf'
    $impressVersionFile = Join-Path $root 'impress-version.txt'
    $null = Start-Process -FilePath $LibreOfficePath -ArgumentList @('--version') -WorkingDirectory $root -Wait -PassThru -NoNewWindow -RedirectStandardOutput $impressVersionFile
    $impressVersion = (Get-Content -LiteralPath $impressVersionFile -Raw).Trim()
    $hostInfo['impress'] = [ordered]@{ version = $impressVersion; pages = 'converted via isolated profile' }
    foreach ($page in 3, 4) {
        $png = Join-Path $run "observations/impress/slide$page.png"
        $rasterize = Invoke-Tool 'powershell.exe' @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $PSScriptRoot 'export-pdf-page.ps1'), '-Pdf', $impressPdf, '-OutFile', $png, '-Page', "$page") $root
        Save-Log "impress-slide$page-rasterize" $rasterize
        Add-Check "impress-slide$page-rendered" (($rasterize.ExitCode -eq 0) -and (Test-Path $png)) "Impress slide $page rasterized."
    }

    # Downstream-only publication: destination receives the finalized DOCX bytes and keeps unrelated siblings; no build runs.
    $destination = Join-Path $root 'publish-destination'
    New-Item -ItemType Directory -Force -Path $destination | Out-Null
    $sibling = Join-Path $destination 'unrelated-sibling.txt'
    Set-Content -LiteralPath $sibling -Encoding utf8 -Value 'unrelated sibling'
    $siblingSha = Get-Sha256 $sibling
    $publish = Invoke-Yadg 'publish' $officeWord @('publish', '--publish-path', $destination)
    Add-Check 'publish-explicit-destination' ($publish.ExitCode -eq 0) "publish exit $($publish.ExitCode): $($publish.Stderr)"
    $published = Get-ChildItem -LiteralPath $destination -Filter '*.docx' | Select-Object -First 1
    Add-Check 'publish-hash-equals-finalized' ($null -ne $published -and (Get-Sha256 $published.FullName) -eq (Get-Sha256 (Join-Path $officeWord 'YadgWords/report.docx'))) 'Published DOCX is byte-identical to the finalized DOCX.'
    Add-Check 'publish-preserves-sibling' ((Get-Sha256 $sibling) -eq $siblingSha) 'Unrelated sibling file is unchanged.'
    Copy-Item -LiteralPath $published.FullName -Destination (Join-Path $outputs 'published-report.docx')
    $isolation = Join-Path $root 'publish-isolation'
    Copy-Item -Path $officeWord -Destination $isolation -Recurse
    Remove-Item -LiteralPath (Join-Path $isolation 'YadgPreWords'), (Join-Path $isolation 'YadgPresentations'), (Join-Path $isolation 'content.md') -Recurse -Force
    $isolated = Invoke-Yadg 'publish-without-authoring-inputs' $isolation @('publish', '--publish-path', (Join-Path $root 'publish-isolated-destination'))
    Add-Check 'publish-no-build-required' ($isolated.ExitCode -eq 0) "publish with authored inputs removed exit $($isolated.ExitCode)."

    # 9. Local-only push helper against a disposable local feed directory.
    $feed = Join-Path $root 'local-push-feed'
    New-Item -ItemType Directory -Force -Path $feed | Out-Null
    $pushScript = Join-Path $repo 'eng/publish-nuget.ps1'
    $push = Invoke-Tool 'pwsh' @('-NoProfile', '-NonInteractive', '-File', $pushScript, '-Source', $feed, '-PackagePath', $package) $repo
    Save-Log 'local-push' $push
    Add-Check 'local-push-helper' ($push.ExitCode -eq 0) "publish-nuget exit $($push.ExitCode): $($push.Stderr)"
    $pushed = Join-Path $feed "Yadg.$version.nupkg"
    Add-Check 'local-push-identical' ((Test-Path $pushed) -and ((Get-Sha256 $pushed) -eq $packageSha)) 'Local feed copy is byte-identical to the candidate.'
    $missingSource = Invoke-Tool 'pwsh' @('-NoProfile', '-NonInteractive', '-File', $pushScript, '-PackagePath', $package) $repo
    Save-Log 'local-push-missing-source' $missingSource
    Add-Check 'local-push-requires-source' ($missingSource.ExitCode -ne 0) 'publish-nuget refuses to run without an explicit -Source.'

    $status = 'passed'
}
catch {
    $failure = $_.Exception.Message
    Write-Error $failure
}
finally {
    $revision = (git -C $repo rev-parse HEAD).Trim()
    $dirty = @(git -C $repo status --porcelain).Count
    $pinned = (Get-Content -LiteralPath (Join-Path $repo 'eng/diagramforge-pin.json') -Raw | ConvertFrom-Json).revision
    $evidenceRecord = [ordered]@{
        milestone = 'M0015'
        status = $status
        failure = $failure
        candidateRevision = $revision
        workingTreeClean = ($dirty -eq 0)
        diagramForgePin = $pinned
        package = $hostInfo['package']
        host = [ordered]@{ os = [Runtime.InteropServices.RuntimeInformation]::OSDescription; pwsh = $PSVersionTable.PSVersion.ToString(); dotnetSdk = (dotnet --version) ; word = $hostInfo['word']; powerPoint = $hostInfo['powerPoint']; libreOffice = $hostInfo['libreOffice']; impress = $hostInfo['impress'] }
        fixtures = $hostInfo['fixtures']
        checks = $checks
        outputs = @(Get-ChildItem -LiteralPath $outputs -File | ForEach-Object { [ordered]@{ name = $_.Name; sha256 = Get-Sha256 $_.FullName } })
        externalPublication = 'none'
        run = [IO.Path]::GetRelativePath($repo, $run).Replace('\', '/')
    }
    $evidenceRecord | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath (Join-Path $run 'release-evidence.json') -Encoding utf8
    Write-Output "Evidence record: $(Join-Path $run 'release-evidence.json') ($status)."
}
if ($status -ne 'passed') { exit 2 }
exit 0
