# M0028 installed-candidate release smoke. It never builds or packs: it installs the exact package supplied and drives the installed shim.
param(
    [Parameter(Mandatory = $true)][string] $PackagePath,
    [string] $EvidenceRoot = (Join-Path (Split-Path -Parent $PSScriptRoot) 'artifacts/release/evidence/M0028'),
    [string] $LibreOfficePath = 'C:\Program Files\LibreOffice\program\soffice.com',
    [switch] $SupplementalOnly,
    [string] $InstalledToolPath,
    [string] $ExpectedPackageSha256
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$sample = Join-Path $repo 'tests/release/m0015-consumer/workspace'
$showcaseSource = Join-Path $repo 'examples/showcase/workspace'
$graphicsGuide = Join-Path $repo 'docs/user/NATIVE-GRAPHICS.md'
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

function Set-ZipText($archive, [string] $entryName, [string] $text) {
    $existing = $archive.GetEntry($entryName)
    if ($null -eq $existing) { throw "Required package entry is missing: $entryName" }
    $existing.Delete()
    $entry = $archive.CreateEntry($entryName)
    $stream = $entry.Open()
    $writer = [IO.StreamWriter]::new($stream, [Text.UTF8Encoding]::new($false))
    try { $writer.Write($text) } finally { $writer.Dispose() }
}

function Get-ZipEntrySha256($entry) {
    $stream = $entry.Open()
    $memory = [IO.MemoryStream]::new()
    try { $stream.CopyTo($memory); [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($memory.ToArray())) }
    finally { $memory.Dispose(); $stream.Dispose() }
}

if ($SupplementalOnly) {
    try {
        if ([string]::IsNullOrWhiteSpace($InstalledToolPath)) { throw '-InstalledToolPath is required with -SupplementalOnly.' }
        if ($ExpectedPackageSha256 -notmatch '^[A-Fa-f0-9]{64}$') { throw 'A 64-character -ExpectedPackageSha256 is required with -SupplementalOnly.' }
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $candidatePackage = [IO.Path]::GetFullPath($PackagePath)
        $candidateSha = Get-Sha256 $candidatePackage
        Add-Check 'supplemental-reviewed-package-hash' ($candidateSha -eq $ExpectedPackageSha256.ToUpperInvariant()) "Package SHA-256=$candidateSha."

        $script:yadg = [IO.Path]::GetFullPath($InstalledToolPath)
        $toolRoot = Split-Path -Parent $script:yadg
        $installedPackage = Get-ChildItem -LiteralPath (Join-Path $toolRoot '.store') -Recurse -File -Filter 'yadg.1.4.0.nupkg' | Select-Object -First 1
        Add-Check 'supplemental-installed-package-identity' ($null -ne $installedPackage -and (Get-Sha256 $installedPackage.FullName) -eq $candidateSha) 'The existing isolated tool store contains byte-identical reviewed candidate bytes.'
        $versionResult = Invoke-Yadg 'supplemental-version' $root @('--version')
        Add-Check 'supplemental-installed-version' ($versionResult.ExitCode -eq 0 -and $versionResult.Stdout.Trim() -eq '1.4.0') "Installed command reported '$($versionResult.Stdout.Trim())'."

        # A. Repair the absent unordered prototype on a disposable showcase copy,
        # then author the complete example strictly through the repaired template.
        $wordRepairInput = Join-Path $root 'repair-docx-missing-unordered.docx'
        $wordRepairOutput = Join-Path $outputs 'repaired-unordered.docx'
        $wordRepairFixture = Join-Path $showcaseSource 'YadgTemplates/report.docx'
        Copy-Item -LiteralPath $wordRepairFixture -Destination $wordRepairInput
        $wordArchive = [IO.Compression.ZipFile]::Open($wordRepairInput, [IO.Compression.ZipArchiveMode]::Update)
        try {
            [xml] $wordDocument = Read-ZipText $wordArchive 'word/document.xml'
            $wordNs = [Xml.XmlNamespaceManager]::new($wordDocument.NameTable)
            $wordNs.AddNamespace('w', 'http://schemas.openxmlformats.org/wordprocessingml/2006/main')
            $paragraphs = @($wordDocument.SelectNodes('//w:body//w:p', $wordNs))
            $start = -1
            $end = -1
            for ($index = 0; $index -lt $paragraphs.Count; $index++) {
                if ($paragraphs[$index].InnerText.Trim() -eq '{{yadg:prototype:bullet-item}}') { $start = $index; break }
            }
            if ($start -lt 0) { throw 'Application-origin showcase has no unordered prototype marker.' }
            for ($index = $start + 1; $index -lt $paragraphs.Count; $index++) {
                if ($paragraphs[$index].InnerText.Trim() -eq '{{/yadg:prototype:bullet-item}}') { $end = $index; break }
            }
            if ($end -lt $start) { throw 'Application-origin showcase unordered prototype has no closing marker.' }
            for ($index = $end; $index -ge $start; $index--) { $paragraphs[$index].ParentNode.RemoveChild($paragraphs[$index]) | Out-Null }
            foreach ($binding in @($wordDocument.SelectNodes('//w:body//w:p[.//w:t[contains(.,"unorderedListItem: bullet-item")]]', $wordNs))) { $binding.ParentNode.RemoveChild($binding) | Out-Null }
            Set-ZipText $wordArchive 'word/document.xml' $wordDocument.OuterXml
        } finally { $wordArchive.Dispose() }
        $wordRepairInputSha = Get-Sha256 $wordRepairInput
        $wordRepair = Invoke-Yadg 'supplemental-repair-docx' $root @('template','repair',$wordRepairInput,'--component','unordered','--output',$wordRepairOutput)
        Add-Check 'supplemental-repair-docx' ($wordRepair.ExitCode -eq 0 -and (Test-Path $wordRepairOutput) -and (Get-Sha256 $wordRepairInput) -eq $wordRepairInputSha) 'Repair created an output and preserved its disposable input bytes.'
        $repairedArchive = [IO.Compression.ZipFile]::OpenRead($wordRepairOutput)
        try {
            $stylesXml = Read-ZipText $repairedArchive 'word/styles.xml'
            $numberingXml = Read-ZipText $repairedArchive 'word/numbering.xml'
            Add-Check 'supplemental-repair-docx-native-numbering' (($stylesXml -match 'YadgRepairUnordered') -and ($numberingXml -match 'w:numFmt w:val="bullet"') -and ([regex]::Matches($numberingXml, '<w:lvl\b').Count -ge 9)) 'Repaired template has its native unordered style and nine-level bullet numbering.'
        } finally { $repairedArchive.Dispose() }
        $repairWorkspace = Join-Path $root 'repair-docx-strict-workspace'
        Copy-Item -Path $showcaseSource -Destination $repairWorkspace -Recurse
        Copy-Item -LiteralPath $wordRepairOutput -Destination (Join-Path $repairWorkspace 'YadgTemplates/report.docx') -Force
        $repairCheck = Invoke-Yadg 'supplemental-repaired-docx-check' $repairWorkspace @('check')
        $repairBuild = Invoke-Yadg 'supplemental-repaired-docx-build' $repairWorkspace @('build')
        Add-Check 'supplemental-repaired-docx-strict-authoring' ($repairCheck.ExitCode -eq 0 -and $repairBuild.ExitCode -eq 0) "Strict check/build exits=$($repairCheck.ExitCode)/$($repairBuild.ExitCode)."
        Copy-Item -LiteralPath (Join-Path $repairWorkspace 'YadgPreWords/report.docx') -Destination (Join-Path $outputs 'repaired-template-authored.docx')

        # B. An existing valid application-origin PPTX destination remains byte-for-byte unchanged.
        $pptFixture = Join-Path $repo 'tests/fixtures/m0018/powerpoint-origin.pptx'
        $pptInput = Join-Path $root 'repair-pptx-missing-content.pptx'
        $pptOccupied = Join-Path $outputs 'repair-pptx-existing-destination.pptx'
        Copy-Item -LiteralPath $pptFixture -Destination $pptInput
        Copy-Item -LiteralPath $pptFixture -Destination $pptOccupied
        $pptArchive = [IO.Compression.ZipFile]::Open($pptInput, [IO.Compression.ZipArchiveMode]::Update)
        try {
            $pptNs = [Xml.XmlNamespaceManager]::new([Xml.NameTable]::new())
            $pptNs.AddNamespace('p', 'http://schemas.openxmlformats.org/presentationml/2006/main')
            $pptNs.AddNamespace('a', 'http://schemas.openxmlformats.org/drawingml/2006/main')
            $targetSlide = $null
            foreach ($entry in @($pptArchive.Entries | Where-Object { $_.FullName -match '^ppt/slides/slide\d+\.xml$' })) {
                if ((Read-ZipText $pptArchive $entry.FullName).Contains('{{slide:content}}')) { $targetSlide = $entry.FullName; break }
            }
            if (-not $targetSlide) { throw 'Application-origin PPTX has no content prototype slide.' }
            [xml] $contentSlide = Read-ZipText $pptArchive $targetSlide
            $contentNs = [Xml.XmlNamespaceManager]::new($contentSlide.NameTable)
            $contentNs.AddNamespace('p', 'http://schemas.openxmlformats.org/presentationml/2006/main')
            $contentNs.AddNamespace('a', 'http://schemas.openxmlformats.org/drawingml/2006/main')
            foreach ($shape in @($contentSlide.SelectNodes('//p:sp[.//a:t[contains(.,"{{")]] | //p:graphicFrame[.//a:t[contains(.,"{{")]]', $contentNs))) { $shape.ParentNode.RemoveChild($shape) | Out-Null }
            Set-ZipText $pptArchive $targetSlide $contentSlide.OuterXml
        } finally { $pptArchive.Dispose() }
        $pptInputSha = Get-Sha256 $pptInput
        $pptOccupiedSha = Get-Sha256 $pptOccupied
        $pptConflict = Invoke-Yadg 'supplemental-repair-pptx-existing-destination' $root @('template','repair',$pptInput,'--layout','content','--output',$pptOccupied)
        Add-Check 'supplemental-repair-pptx-no-overwrite' ($pptConflict.ExitCode -eq 2 -and (Get-Sha256 $pptOccupied) -eq $pptOccupiedSha -and (Get-Sha256 $pptInput) -eq $pptInputSha) "Repair exit=$($pptConflict.ExitCode); existing destination and input hashes were preserved."

        # C. Compare identical native graphic content with canvas-inset 0 and 16.
        $insetSource0 = Join-Path $root 'canvas-inset-zero.md'
        $insetSource16 = Join-Path $root 'canvas-inset-16.md'
        $insetBase = @'
version: 1
::: stack {#root width=260 canvas-inset=0}
  ::: card {#source}
    ## Source
    Body text
  :::
:::
'@
        $insetWith16 = $insetBase.Replace('canvas-inset=0', 'canvas-inset=16')
        Set-Content -LiteralPath $insetSource0 -Value ('```graphic {#canvas-comparison}' + [Environment]::NewLine + $insetBase + [Environment]::NewLine + '```') -Encoding utf8NoBOM -NoNewline
        Set-Content -LiteralPath $insetSource16 -Value ('```graphic {#canvas-comparison}' + [Environment]::NewLine + $insetWith16 + [Environment]::NewLine + '```') -Encoding utf8NoBOM -NoNewline
        $insetSvg0 = Join-Path $outputs 'canvas-inset-zero.svg'
        $insetSvg16 = Join-Path $outputs 'canvas-inset-16.svg'
        $preview0 = Invoke-Yadg 'supplemental-canvas-inset-zero' $root @('graphics','preview','--source',$insetSource0,'--id','canvas-comparison','--output',$insetSvg0)
        $preview16 = Invoke-Yadg 'supplemental-canvas-inset-16' $root @('graphics','preview','--source',$insetSource16,'--id','canvas-comparison','--output',$insetSvg16)
        Add-Check 'supplemental-canvas-previews' ($preview0.ExitCode -eq 0 -and $preview16.ExitCode -eq 0 -and (Test-Path $insetSvg0) -and (Test-Path $insetSvg16)) 'Installed candidate rendered both inset variants.'
        [xml] $svgZero = Get-Content -LiteralPath $insetSvg0 -Raw
        [xml] $svgSixteen = Get-Content -LiteralPath $insetSvg16 -Raw
        $viewZero = @($svgZero.DocumentElement.GetAttribute('viewBox').Split(' ', [StringSplitOptions]::RemoveEmptyEntries) | ForEach-Object { [double]::Parse($_, [Globalization.CultureInfo]::InvariantCulture) })
        $viewSixteen = @($svgSixteen.DocumentElement.GetAttribute('viewBox').Split(' ', [StringSplitOptions]::RemoveEmptyEntries) | ForEach-Object { [double]::Parse($_, [Globalization.CultureInfo]::InvariantCulture) })
        $viewExpanded = $viewSixteen.Count -eq 4 -and $viewZero.Count -eq 4 -and [math]::Abs($viewSixteen[0] - ($viewZero[0] - 16)) -lt 0.001 -and [math]::Abs($viewSixteen[1] - ($viewZero[1] - 16)) -lt 0.001 -and [math]::Abs($viewSixteen[2] - ($viewZero[2] + 32)) -lt 0.001 -and [math]::Abs($viewSixteen[3] - ($viewZero[3] + 32)) -lt 0.001
        $zeroContent = $svgZero.DocumentElement.CloneNode($true)
        $sixteenContent = $svgSixteen.DocumentElement.CloneNode($true)
        foreach ($rootCopy in @($zeroContent, $sixteenContent)) {
            $rootCopy.RemoveAttribute('width'); $rootCopy.RemoveAttribute('height'); $rootCopy.RemoveAttribute('viewBox')
            $background = @($rootCopy.ChildNodes | Where-Object { $_.NodeType -eq [Xml.XmlNodeType]::Element -and $_.LocalName -eq 'rect' } | Select-Object -First 1)
            if ($background.Count -eq 1) { $rootCopy.RemoveChild($background[0]) | Out-Null }
        }
        $contentGeometryUnchanged = $zeroContent.InnerXml -ceq $sixteenContent.InnerXml
        Add-Check 'supplemental-canvas-inset-geometry' ($contentGeometryUnchanged -and $viewExpanded) "Content XML unchanged=$contentGeometryUnchanged; viewBox zero=[$($viewZero -join ',')] inset16=[$($viewSixteen -join ',')]."

        # D. An invalid reconciliation fails before replacing an existing SVG result.
        $invalidSource = Join-Path $root 'invalid-waterfall.md'
        $invalidSvg = Join-Path $outputs 'invalid-waterfall-existing.svg'
        $invalidGraphic = @'
version: 1
::: stack {width=640}
  ::: waterfall {#invalid-waterfall unit=BT}
    | Label | Kind | Value |
    |---|---|---:|
    | Opening | start | 560 |
    | Addition | change | 10 |
    | Subtotal | subtotal | 999 |
    | Closing | end | 999 |
  :::
:::
'@
        Set-Content -LiteralPath $invalidSource -Value ('```graphic {#invalid-waterfall}' + [Environment]::NewLine + $invalidGraphic + [Environment]::NewLine + '```') -Encoding utf8NoBOM -NoNewline
        Set-Content -LiteralPath $invalidSvg -Value '<svg data-preserve="supplemental-sentinel" />' -Encoding utf8NoBOM -NoNewline
        $invalidSvgSha = Get-Sha256 $invalidSvg
        $invalidPreview = Invoke-Yadg 'supplemental-invalid-waterfall' $root @('graphics','preview','--source',$invalidSource,'--id','invalid-waterfall','--output',$invalidSvg)
        Add-Check 'supplemental-invalid-waterfall-preserves-output' ($invalidPreview.ExitCode -eq 2 -and $invalidPreview.Stderr -match 'YADG-GRAPHIC-002' -and (Get-Sha256 $invalidSvg) -eq $invalidSvgSha) "Preview exit=$($invalidPreview.ExitCode); prior output hash unchanged."

        # E. Render the exact four-transition M0027 regression using this installed
        # package, inspect both Office packages, and export one native PowerPoint view.
        $stateSlideSource = Join-Path $root 'm0027-four-transition-state-slide.md'
        $stateSlideText = @'
# M0027 state label regression {#image}

## image {#image}

```diagramforge {#m27-a2-state}
stateDiagram-v2
  Geladen --> Wird_entladen: Kein aktiver Updatelauf und Konsistenzprüfung
  Wird_entladen --> Entladen: Erfolgreich entladen
  Entladen --> Wird_geladen: Laden
  Wird_geladen --> Geladen: Erfolgreich geladen
```
'@
        Set-Content -LiteralPath $stateSlideSource -Value $stateSlideText -Encoding utf8NoBOM -NoNewline
        $stateWorkspace = Join-Path $root 'm0027-state-workspace'
        Copy-Item -Path $showcaseSource -Destination $stateWorkspace -Recurse
        $stateChapterPath = Join-Path $stateWorkspace 'chapters/07-diagrams.md'
        $stateChapterAppend = @'


## M0027 state label regression

```diagramforge {#m27-a2-state}
stateDiagram-v2
  Geladen --> Wird_entladen: Kein aktiver Updatelauf und Konsistenzprüfung
  Wird_entladen --> Entladen: Erfolgreich entladen
  Entladen --> Wird_geladen: Laden
  Wird_geladen --> Geladen: Erfolgreich geladen
```
'@
        Add-Content -LiteralPath $stateChapterPath -Value $stateChapterAppend -Encoding utf8NoBOM -NoNewline
        $stateDocx = Join-Path $outputs 'm0027-four-transition-state.docx'
        $statePptx = Join-Path $outputs 'm0027-four-transition-state.pptx'
        $stateCheck = Invoke-Yadg 'supplemental-m0027-state-workspace-check' $stateWorkspace @('check')
        $stateDocxBuild = Invoke-Yadg 'supplemental-m0027-state-workspace-build' $stateWorkspace @('build')
        $authoredStateDocx = Join-Path $stateWorkspace 'YadgPreWords/report.docx'
        Add-Check 'supplemental-m0027-state-docx-render' ($stateCheck.ExitCode -eq 0 -and $stateDocxBuild.ExitCode -eq 0 -and (Test-Path $authoredStateDocx)) "Installed workspace check/build exits=$($stateCheck.ExitCode)/$($stateDocxBuild.ExitCode)."
        Copy-Item -LiteralPath $authoredStateDocx -Destination $stateDocx
        $statePptxBuild = Invoke-Yadg 'supplemental-m0027-state-pptx-render' $root @('presentation','build','--template',(Join-Path $showcaseSource 'YadgTemplates/overview.pptx'),'--source',$stateSlideSource,'--output',$statePptx)
        Add-Check 'supplemental-m0027-state-pptx-render' ($statePptxBuild.ExitCode -eq 0 -and (Test-Path $statePptx)) "Installed presentation build exit=$($statePptxBuild.ExitCode)."

        $stateSvgText = $null
        $stateDocxArchive = [IO.Compression.ZipFile]::OpenRead($stateDocx)
        try {
            $svgCandidate = @($stateDocxArchive.Entries | Where-Object { $_.FullName -match '(^|/)media/[^/]+\.svg$' } | ForEach-Object { $text = Read-ZipText $stateDocxArchive $_.FullName; if ($text.Contains('Kein aktiver Updatelauf und Konsistenzprüfung')) { $text } }) | Select-Object -First 1
            $stateSvgText = [string]$svgCandidate
        } finally { $stateDocxArchive.Dispose() }
        $stateLabels = @('Kein aktiver Updatelauf und Konsistenzprüfung','Erfolgreich entladen','Laden','Erfolgreich geladen')
        $labelsRetained = $null -ne $stateSvgText -and @($stateLabels | Where-Object { -not $stateSvgText.Contains($_) }).Count -eq 0
        [xml] $stateSvgXml = $stateSvgText
        $stateSvgRoot = $stateSvgXml.DocumentElement
        $stateView = @($stateSvgRoot.GetAttribute('viewBox').Split(' ', [StringSplitOptions]::RemoveEmptyEntries) | ForEach-Object { [double]::Parse($_, [Globalization.CultureInfo]::InvariantCulture) })
        $shiftGroup = $stateSvgXml.SelectSingleNode('//*[local-name()="g" and @data-label-extent="shift"]')
        $shiftMatch = if ($null -ne $shiftGroup) { [regex]::Match($shiftGroup.GetAttribute('transform'), 'translate\((?<x>-?[0-9.]+),(?<y>-?[0-9.]+)\)') } else { [regex]::Match('', 'x') }
        $longLabel = $stateSvgXml.SelectSingleNode('//*[local-name()="text" and contains(.,"Kein aktiver Updatelauf und Konsistenzprüfung")]')
        $longLabelX = if ($null -ne $longLabel -and $shiftMatch.Success) { [double]::Parse($longLabel.GetAttribute('x'), [Globalization.CultureInfo]::InvariantCulture) + [double]::Parse($shiftMatch.Groups['x'].Value, [Globalization.CultureInfo]::InvariantCulture) } else { [double]::NaN }
        $markerPathCount = [regex]::Matches($stateSvgText, 'marker-end="url\(#arrowhead\)"').Count
        $containedAndBounded = $stateView.Count -eq 4 -and $stateView[2] -gt 0 -and $stateView[3] -gt 0 -and $shiftMatch.Success -and $longLabelX -ge $stateView[0] -and $longLabelX -lt ($stateView[0] + $stateView[2]) -and $markerPathCount -eq 4
        Add-Check 'supplemental-m0027-state-labels-and-bounds' ($labelsRetained -and $containedAndBounded) "All transition labels retained=$labelsRetained; long-label x after bounded extent shift=$longLabelX; viewBox=[$($stateView -join ',')]; transition paths=$markerPathCount."

        $statePptxArchive = [IO.Compression.ZipFile]::OpenRead($statePptx)
        try {
            $stateSlideText = (@($statePptxArchive.Entries | Where-Object { $_.FullName -match '^ppt/slides/slide\d+\.xml$' } | ForEach-Object { Read-ZipText $statePptxArchive $_.FullName })) -join "`n"
            $pptxSvgParts = @($statePptxArchive.Entries | Where-Object { $_.FullName -match '^ppt/media/[^/]+\.svg$' })
            $pptxStateSvg = @($pptxSvgParts | ForEach-Object { $text = Read-ZipText $statePptxArchive $_.FullName; if ($text.Contains('Kein aktiver Updatelauf und Konsistenzprüfung')) { $text } }) | Select-Object -First 1
            $pptxLabelsRetained = $null -ne $pptxStateSvg -and @($stateLabels | Where-Object { -not $pptxStateSvg.Contains($_) }).Count -eq 0
            $pptxBoundedExtent = $null -ne $pptxStateSvg -and $pptxStateSvg.Contains('data-label-extent="shift"') -and [regex]::Matches($pptxStateSvg, 'marker-end="url\(#arrowhead\)"').Count -eq 4
            Add-Check 'supplemental-m0027-state-pptx-svg' (($stateSlideText -match '<p:pic') -and ($stateSlideText -match 'svgBlip') -and $pptxLabelsRetained -and $pptxBoundedExtent) "Editable PowerPoint SVG retained all transition labels=$pptxLabelsRetained, bounded label shift=$pptxBoundedExtent."
        } finally { $statePptxArchive.Dispose() }
        Copy-Item -LiteralPath $stateDocx -Destination (Join-Path $outputs 'state-regression.docx')
        Copy-Item -LiteralPath $statePptx -Destination (Join-Path $outputs 'state-regression.pptx')

        $powerPoint = New-Object -ComObject PowerPoint.Application
        try {
            $powerPointVersion = [string]$powerPoint.Version
            $statePresentation = $powerPoint.Presentations.Open($statePptx, $true, $false, $false)
            try {
                $stateSlideCount = $statePresentation.Slides.Count
                $statePng = Join-Path $outputs 'm0027-four-transition-state-powerpoint.png'
                $statePresentation.Slides.Item(1).Export($statePng, 'PNG', 1280, 720)
            } finally { $statePresentation.Close() }
        } finally { $powerPoint.Quit() }
        Add-Check 'supplemental-m0027-state-powerpoint-consumer' ($stateSlideCount -eq 1 -and (Test-Path $statePng)) "PowerPoint $powerPointVersion opened/exported the one-slide installed render."

        $status = 'passed'
    } catch {
        $failure = $_.Exception.Message
        Write-Error $failure
    } finally {
        $supplementalRecord = [ordered]@{
            milestone = 'M0028'
            qualification = 'supplemental-only'
            status = $status
            failure = $failure
            candidatePackageSha256 = if (Test-Path -LiteralPath $PackagePath) { Get-Sha256 $PackagePath } else { $null }
            installedCommand = $InstalledToolPath
            installedPackageSha256 = if ($null -ne $installedPackage) { Get-Sha256 $installedPackage.FullName } else { $null }
            checks = $checks
            outputs = @(Get-ChildItem -LiteralPath $outputs -File | ForEach-Object { [ordered]@{ name = $_.Name; sha256 = Get-Sha256 $_.FullName } })
            run = [IO.Path]::GetRelativePath($repo, $run).Replace('\', '/')
        }
        $supplementalRecord | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath (Join-Path $run 'supplemental-evidence.json') -Encoding utf8
        Write-Output "Supplemental evidence: $(Join-Path $run 'supplemental-evidence.json') ($status)."
    }
    if ($status -ne 'passed') { exit 2 }
    exit 0
}

try {
    # 0. Authorized target locus and central release version.
    Add-Check 'host-windows-x64' (([Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([Runtime.InteropServices.OSPlatform]::Windows)) -and ([Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString() -eq 'X64')) "OS=$([Runtime.InteropServices.RuntimeInformation]::OSDescription); architecture=$([Runtime.InteropServices.RuntimeInformation]::OSArchitecture)."
    $hostInfo['platform'] = [ordered]@{ os = [Runtime.InteropServices.RuntimeInformation]::OSDescription; osArchitecture = [Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString(); processArchitecture = [Runtime.InteropServices.RuntimeInformation]::ProcessArchitecture.ToString() }

    # 1. Package identity and hygiene.
    $props = [xml](Get-Content -LiteralPath (Join-Path $repo 'Directory.Build.props') -Raw)
    $version = [string]$props.Project.PropertyGroup.VersionPrefix
    $versionSuffix = [string]$props.Project.PropertyGroup.VersionSuffix
    Add-Check 'central-release-version' (($version -eq '1.4.0') -and [string]::IsNullOrEmpty($versionSuffix)) "VersionPrefix=$version; VersionSuffix='$versionSuffix'."
    $readmeSource = Get-Content -LiteralPath (Join-Path $repo 'README.md') -Raw
    $changelogSource = Get-Content -LiteralPath (Join-Path $repo 'CHANGELOG.md') -Raw
    Add-Check 'release-documentation-version' (($readmeSource -match 'dotnet tool install --global Yadg --version 1\.4\.0') -and ($changelogSource -match '(?m)^### YADG 1\.4\.0\r?$') -and ($changelogSource -notmatch '(?m)^## 1\.4\.0\s+—')) 'README install version and Unreleased 1.4.0 changelog agree; no release date is assigned.'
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
        Add-Check 'package-readme-license-identity' (((Read-ZipText $archive 'README.md') -eq (Get-Content -LiteralPath (Join-Path $repo 'README.md') -Raw)) -and ((Read-ZipText $archive 'LICENSE') -eq (Get-Content -LiteralPath (Join-Path $repo 'LICENSE') -Raw))) 'Packaged README and license match the candidate source files.'
        $packageType = @($meta.packageTypes.packageType | ForEach-Object { $_.name })
        Add-Check 'package-dotnet-tool' ($packageType -contains 'DotnetTool') "Package types: $($packageType -join ', ')."
        $hasYadgDll = @($entries | Where-Object { $_ -match '^tools/.*/yadg\.dll$' }).Count -gt 0
        Add-Check 'package-command' $hasYadgDll 'Tool runtime yadg.dll is present.'
        Add-Check 'package-license-readme-notices' (($entries -contains 'LICENSE') -and ($entries -contains 'README.md') -and ($entries -contains 'THIRD-PARTY-NOTICES/DiagramForge/LICENSE') -and ($entries -contains 'THIRD-PARTY-NOTICES/Heroicons/LICENSE') -and ($entries -contains 'THIRD-PARTY-NOTICES/LiberationFonts/LICENSE')) 'README, MIT, Heroicons MIT, Liberation Fonts OFL and DiagramForge notices are present.'
        $noticeChecks = @(
            @('THIRD-PARTY-NOTICES/DiagramForge/LICENSE', (Join-Path $repo 'third-party/DiagramForge/LICENSE')),
            @('THIRD-PARTY-NOTICES/Heroicons/LICENSE', (Join-Path $repo 'src/Yadg.Core/Graphics/Resources/Heroicons-LICENSE.txt')),
            @('THIRD-PARTY-NOTICES/LiberationFonts/LICENSE', (Join-Path $repo 'src/Yadg.Core/Graphics/Resources/LiberationFonts-LICENSE.txt'))
        )
        $noticesMatch = $true
        foreach ($notice in $noticeChecks) { if ((Read-ZipText $archive $notice[0]) -ne (Get-Content -LiteralPath $notice[1] -Raw)) { $noticesMatch = $false } }
        Add-Check 'package-notice-source-identity' $noticesMatch 'All three packaged notices match their repository originals byte-for-text.'
        $hasDiagramForgeDll = @($entries | Where-Object { $_ -match '^tools/.*/DiagramForge\.dll$' }).Count -gt 0
        Add-Check 'package-bundled-diagramforge' $hasDiagramForgeDll 'DiagramForge runtime is bundled in the tool.'
        $dependencies = @($meta.dependencies.group.dependency + $meta.dependencies.dependency | Where-Object { $_ } | ForEach-Object { [string]$_.id })
        Add-Check 'package-no-separate-diagramforge' (-not ($dependencies -contains 'DiagramForge')) "Dependencies: $($dependencies -join ', ')."
        $forbidden = @($entries | Where-Object { $_ -match '(^|/)(\.git|\.execution|\.review|artifacts|tests|fixtures|bin|obj)/' -or $_ -match 'Microsoft\.Office\.(Interop|Core)' -or $_ -match '(?i)(\.env|credential|secret)' })
        Add-Check 'package-hygiene' ($forbidden.Count -eq 0) "Forbidden entries: $($forbidden -join ', ')."
        $fontBinaries = @($entries | Where-Object { $_ -match '(?i)\.(ttf|otf|woff2?)$' })
        Add-Check 'package-no-font-binaries' ($fontBinaries.Count -eq 0) 'Package includes no font binaries.'
        $runtimeEntries = @($entries | Where-Object { $_ -match '^tools/net10\.0/any/' })
        Add-Check 'package-framework-dependent-runtime' ($runtimeEntries.Count -gt 0 -and @($entries | Where-Object { $_ -match '^tools/.*/yadg\.runtimeconfig\.json$' }).Count -gt 0) 'Tool contains the net10.0 framework-dependent runtime payload.'
        $toolSettings = $archive.Entries | Where-Object { $_.FullName -match '^tools/net10\.0/any/DotnetToolSettings\.xml$' } | Select-Object -First 1
        $toolSettingsText = if ($toolSettings) { Read-ZipText $archive $toolSettings.FullName } else { '' }
        Add-Check 'package-yadg-command-entrypoint' (($toolSettingsText -match 'name="yadg"') -and ($toolSettingsText -match 'entryPoint="yadg\.dll"')) 'Tool metadata exposes the yadg command through yadg.dll.'
        $packagedYadg = $archive.Entries | Where-Object { $_.FullName -match '^tools/.*/yadg\.dll$' } | Select-Object -First 1
        $packagedDll = Join-Path $root 'packaged-yadg.dll'
        [IO.Compression.ZipFileExtensions]::ExtractToFile($packagedYadg, $packagedDll, $true)
        $packagedDllSha = Get-Sha256 $packagedDll
        $peStream = [IO.File]::OpenRead($packagedDll)
        try { $peReader = [System.Reflection.PortableExecutable.PEReader]::new($peStream); try { $assemblyArchitecture = $peReader.PEHeaders.CoffHeader.Machine.ToString() } finally { $peReader.Dispose() } }
        finally { $peStream.Dispose() }
        Add-Check 'package-x64-assembly' ($assemblyArchitecture -eq 'Amd64') "Packaged yadg.dll PE machine is $assemblyArchitecture."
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
        'help-presentation' = @('presentation', '--help'); 'help-graphics-preview' = @('graphics', 'preview', '--help'); 'help-template-repair' = @('template', 'repair', '--help'); 'help-debug' = @('debug', '--help'); 'help-debug-cancellation' = @('debug', 'cancellation', '--help')
    }
    foreach ($name in $helpCommands.Keys) {
        $help = Invoke-Yadg $name $root $helpCommands[$name]
        Add-Check $name (($help.ExitCode -eq 0) -and ($help.Stdout.Trim().Length -gt 0) -and ($help.Stderr.Trim().Length -eq 0) -and ($help.Seconds -lt 20)) "exit $($help.ExitCode), stdout $($help.Stdout.Length) chars, stderr $($help.Stderr.Length) chars, $($help.Seconds)s."
    }
    $render = Get-Content -LiteralPath (Join-Path $logs 'help-render.txt') -Raw
    Add-Check 'help-renderer-surface' (($render -match 'word') -and ($render -match 'libreoffice') -and ($render -match '--renderer-path')) 'render help names renderer IDs and --renderer-path.'
    $rootHelp = Get-Content -LiteralPath (Join-Path $logs 'help-root.txt') -Raw
    Add-Check 'help-root-release-surface' (($rootHelp -match 'graphics') -and ($rootHelp -match 'presentation')) 'Root help exposes graphics preview and presentations.'
    $initHelp = Get-Content -LiteralPath (Join-Path $logs 'help-init.txt') -Raw
    Add-Check 'help-init-example-surface' ($initHelp -match '--example') 'init help exposes the packaged example option.'
    $publishHelp = Get-Content -LiteralPath (Join-Path $logs 'help-publish.txt') -Raw
    Add-Check 'help-publish-surface' ($publishHelp -match '--publish-path') 'publish help names --publish-path.'
    $checkHelp = Get-Content -LiteralPath (Join-Path $logs 'help-check.txt') -Raw
    Add-Check 'help-check-surface' (($checkHelp -match '--list') -and ($checkHelp -match '--yolo')) 'check help names --list and --yolo.'
    $previewHelp = Get-Content -LiteralPath (Join-Path $logs 'help-graphics-preview.txt') -Raw
    Add-Check 'help-graphics-preview-surface' (($previewHelp -match '--source') -and ($previewHelp -match '--output') -and ($previewHelp -match '--workspace') -and ($previewHelp -match '--config')) 'Installed graphics preview help documents explicit input, config/workspace and output options.'
    $repairHelp = Get-Content -LiteralPath (Join-Path $logs 'help-template-repair.txt') -Raw
    Add-Check 'help-template-repair-surface' (($repairHelp -match '--component') -and ($repairHelp -match '--layout') -and ($repairHelp -match '--dry-run') -and ($repairHelp -match '--output')) 'Installed repair help documents supported selectors and transactional output options.'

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

    # 4b. Extract the exact twenty-file packaged example and prove it matches the committed source tree.
    $exampleWorkspace = Join-Path $root 'example-workspace'
    $exampleInit = Invoke-Yadg 'init-example' $root @('init', '--example', '--workspace', $exampleWorkspace)
    Add-Check 'init-example-success' (($exampleInit.ExitCode -eq 0) -and ($exampleInit.Stdout -match '20 files')) "init --example exit $($exampleInit.ExitCode): $($exampleInit.Stderr)"
    $sourceTree = @(Get-Tree $showcaseSource)
    $extractedTree = @(Get-Tree $exampleWorkspace)
    Add-Check 'init-example-20-file-identity' (($sourceTree.Count -eq 20) -and ($extractedTree.Count -eq 20) -and ((ConvertTo-Json -InputObject $sourceTree -Compress) -eq (ConvertTo-Json -InputObject $extractedTree -Compress))) "Source/extracted counts $($sourceTree.Count)/$($extractedTree.Count); every path and SHA-256 compared."
    Add-Check 'init-example-no-generated-output' (@('YadgPreWords','YadgPresentations','YadgWords','YadgPdfs' | ForEach-Object { Test-Path (Join-Path $exampleWorkspace $_) } | Where-Object { $_ }).Count -eq 0) 'Example extraction creates no generated output directories.'
    $exampleCheckList = Invoke-Yadg 'example-check-list' $exampleWorkspace @('check', '--list')
    Add-Check 'example-check-list' ($exampleCheckList.ExitCode -eq 0) "Example check --list exit $($exampleCheckList.ExitCode)."
    $exampleCheck = Invoke-Yadg 'example-check' $exampleWorkspace @('check')
    Add-Check 'example-strict-check' (($exampleCheck.ExitCode -eq 0) -and ($exampleCheck.Stdout -match 'check: valid') -and ($exampleCheck.Stderr.Trim() -eq '')) "Example strict check exit $($exampleCheck.ExitCode): $($exampleCheck.Stderr)"
    $exampleBuild = Invoke-Yadg 'example-build' $exampleWorkspace @('build')
    Add-Check 'example-strict-build' (($exampleBuild.ExitCode -eq 0) -and ($exampleBuild.Stderr.Trim() -eq '')) "Example strict build exit $($exampleBuild.ExitCode): $($exampleBuild.Stderr)"
    $exampleDocx = Join-Path $exampleWorkspace 'YadgPreWords/report.docx'
    $exampleDeck = Join-Path $exampleWorkspace 'YadgPresentations/overview.pptx'
    Add-Check 'example-authored-output-pairs' ((Test-Path $exampleDocx) -and (Test-Path $exampleDeck)) 'The example build authored the DOCX and PPTX outputs.'
    $chapterCount = @(Get-ChildItem -LiteralPath (Join-Path $exampleWorkspace 'chapters') -Filter '*.md' -File).Count
    $slideSource = Get-Content -LiteralPath (Join-Path $exampleWorkspace 'slides/overview.md') -Raw
    $slideCount = [regex]::Matches($slideSource, '(?m)^#\s+').Count
    $atlasSource = Get-Content -LiteralPath (Join-Path $exampleWorkspace 'chapters/10-diagram-atlas.md') -Raw
    $diagramForgeCount = [regex]::Matches($atlasSource, '(?m)^```diagramforge\s+').Count
    Add-Check 'example-content-inventory' (($chapterCount -eq 11) -and ($slideCount -eq 20) -and ($diagramForgeCount -eq 22)) "Chapters=$chapterCount, slide headings=$slideCount, atlas DiagramForge fences=$diagramForgeCount."
    $layoutIds = @([regex]::Matches($slideSource, '(?m)^#\s+.*?\{#(?<id>[A-Za-z0-9_-]+)\}') | ForEach-Object { $_.Groups['id'].Value } | Sort-Object -Unique)
    Add-Check 'example-layout-selector-inventory' ($layoutIds.Count -eq 16) "Distinct slide layout selectors: $($layoutIds.Count); repeated image layout is expected."
    $hostInfo['example'] = [ordered]@{
        extractedFiles = $extractedTree
        chapterCount = $chapterCount
        slideCount = $slideCount
        diagramForgeAtlasCount = $diagramForgeCount
        distinctSlideLayoutSelectors = $layoutIds
        sourceDocxTemplateSha256 = Get-Sha256 (Join-Path $showcaseSource 'YadgTemplates/report.docx')
        sourcePptxTemplateSha256 = Get-Sha256 (Join-Path $showcaseSource 'YadgTemplates/overview.pptx')
        authoredDocxSha256 = if (Test-Path $exampleDocx) { Get-Sha256 $exampleDocx } else { $null }
        authoredPptxSha256 = if (Test-Path $exampleDeck) { Get-Sha256 $exampleDeck } else { $null }
    }

    # 4c. Execute all seven complete, displayed graphics examples from the supplied reference.
    $guideText = Get-Content -LiteralPath $graphicsGuide -Raw
    $displayBlocks = [regex]::Matches($guideText, '(?ms)^````markdown\s*\r?\n(?<body>.*?)\r?\n````\s*$')
    $graphicsExamples = New-Object System.Collections.Generic.List[object]
    foreach ($display in $displayBlocks) {
        $fenceMatch = [regex]::Match($display.Groups['body'].Value, '(?ms)^```graphic\s+\{#(?<id>[A-Za-z0-9_-]+)[^}]*\}\s*\r?\n(?<body>.*?)^```\s*$')
        if ($fenceMatch.Success) { $graphicsExamples.Add([ordered]@{ id = $fenceMatch.Groups['id'].Value; text = $fenceMatch.Value; body = $fenceMatch.Groups['body'].Value }) }
    }
    Add-Check 'graphics-guide-example-inventory' ($graphicsExamples.Count -eq 9) "Extracted $($graphicsExamples.Count) complete display examples from NATIVE-GRAPHICS.md."
    $acceptedSources = [ordered]@{
        'interest-workflow' = 'B-interest-workflow.md'
        'cashflow-lineage' = 'D-record-lineage.md'
        'collateral-capacity' = 'E-collateral-capacity.md'
        'technical-capabilities' = 'F-technical-capabilities.md'
    }
    foreach ($exampleId in $acceptedSources.Keys) {
        $referencePath = Join-Path (Join-Path $repo 'docs/research/native-graphics-references') $acceptedSources[$exampleId]
        $referenceText = Get-Content -LiteralPath $referencePath -Raw
        $referenceFence = [regex]::Match($referenceText, '(?ms)^```graphic\s+\{[^}]+\}\s*\r?\n(?<body>.*?)^```\s*$')
        $guideBody = ($graphicsExamples | Where-Object id -eq $exampleId | Select-Object -First 1).body -replace "`r`n", "`n"
        $acceptedBody = $referenceFence.Groups['body'].Value -replace "`r`n", "`n"
        Add-Check "doc-source-identity-$exampleId" ($referenceFence.Success -and ($guideBody.TrimEnd("`n") -ceq $acceptedBody.TrimEnd("`n"))) "Guide example body matches the accepted source $($acceptedSources[$exampleId]) byte-for-byte apart from line endings/final newline."
    }
    $docExamples = Join-Path $root 'native-graphics-doc-examples'
    New-Item -ItemType Directory -Force -Path $docExamples | Out-Null
    foreach ($example in $graphicsExamples) {
        $source = Join-Path $docExamples "$($example.id).md"
        $output = Join-Path $outputs "preview-$($example.id).svg"
        Set-Content -LiteralPath $source -Encoding utf8 -Value $example.text
        $preview = Invoke-Yadg "doc-preview-$($example.id)" $root @('graphics', 'preview', '--source', $source, '--id', $example.id, '--output', $output)
        Add-Check "doc-preview-$($example.id)" (($preview.ExitCode -eq 0) -and (Test-Path $output) -and ((Get-Content -LiteralPath $output -Raw) -match '<svg')) "Preview exit $($preview.ExitCode); SVG=$([bool](Test-Path $output)); diagnostics=$($preview.Stderr.Trim())."
        if ($example.id -in @('capacity','aligned-cards')) { Add-Check "doc-preview-$($example.id)-no-warning" ($preview.Stderr.Trim() -eq '') "Expected no warning; received '$($preview.Stderr.Trim())'." }
    }
    # Exercise default preview from an invalid ambient workspace, then explicit workspace/direct themes.
    $capacityExample = $graphicsExamples | Where-Object id -eq 'capacity' | Select-Object -First 1
    Add-Check 'capacity-example-found' ($null -ne $capacityExample) 'Quickstart capacity source is available.'
    $noAmbient = Join-Path $root 'preview-no-ambient'
    New-Item -ItemType Directory -Force -Path $noAmbient | Out-Null
    Set-Content -LiteralPath (Join-Path $noAmbient 'source.md') -Encoding utf8 -Value $capacityExample.text
    Set-Content -LiteralPath (Join-Path $noAmbient 'YADG.md') -Encoding utf8 -Value 'not: [valid'
    $ambientPreview = Invoke-Yadg 'preview-ignores-ambient-yadg' $noAmbient @('graphics','preview','--source','source.md','--id','capacity','--output','default-light.svg')
    Add-Check 'preview-no-ambient-config' (($ambientPreview.ExitCode -eq 0) -and (Test-Path (Join-Path $noAmbient 'default-light.svg'))) "Default preview with malformed ambient YADG.md exit $($ambientPreview.ExitCode)."
    $workspacePreview = Invoke-Yadg 'preview-explicit-workspace' $root @('graphics','preview','--source',(Join-Path $docExamples 'capacity.md'),'--id','capacity','--workspace',$exampleWorkspace,'--output',(Join-Path $outputs 'preview-capacity-workspace-light.svg'))
    Add-Check 'preview-explicit-workspace-config' (($workspacePreview.ExitCode -eq 0) -and (Test-Path (Join-Path $outputs 'preview-capacity-workspace-light.svg'))) "Workspace-configured preview exit $($workspacePreview.ExitCode)."
    $defaultWorkspaceSame = (Get-Sha256 (Join-Path $noAmbient 'default-light.svg')) -eq (Get-Sha256 (Join-Path $outputs 'preview-capacity-workspace-light.svg'))
    Add-Check 'preview-default-workspace-light-equivalence' $defaultWorkspaceSame 'Default and explicit workspace light theme produce byte-identical preview SVG.'
    Copy-Item -LiteralPath (Join-Path $noAmbient 'default-light.svg') -Destination (Join-Path $outputs 'preview-capacity-default-light.svg')
    $yamlBlocks = [regex]::Matches($guideText, '(?ms)^```yaml\s*\r?\n(?<body>.*?)\r?\n```\s*$')
    $darkConfigBlock = $yamlBlocks | Where-Object { $_.Groups['body'].Value -match '(?m)^\s+theme:\s+dark\s*$' } | Select-Object -First 1
    $customConfigBlock = $yamlBlocks | Where-Object { $_.Groups['body'].Value -match 'theme:\s+themes/technical\.json' } | Select-Object -First 1
    $themeJsonBlock = [regex]::Matches($guideText, '(?ms)^```json\s*\r?\n(?<body>.*?)\r?\n```\s*$') | Where-Object { $_.Groups['body'].Value -match 'accentSurface' } | Select-Object -First 1
    Add-Check 'graphics-guide-theme-snippets' (($null -ne $darkConfigBlock) -and ($null -ne $customConfigBlock) -and ($null -ne $themeJsonBlock)) 'Dark and custom JSON/YAML theme snippets are present in the guide.'
    $darkConfig = Join-Path $docExamples 'authoring-dark.yaml'
    Set-Content -LiteralPath $darkConfig -Encoding utf8 -Value $darkConfigBlock.Groups['body'].Value
    $darkPreview = Invoke-Yadg 'preview-explicit-dark-config' $root @('graphics','preview','--source',(Join-Path $docExamples 'capacity.md'),'--id','capacity','--config',$darkConfig,'--output',(Join-Path $outputs 'preview-capacity-dark.svg'))
    Add-Check 'preview-explicit-dark-config' (($darkPreview.ExitCode -eq 0) -and (Test-Path (Join-Path $outputs 'preview-capacity-dark.svg'))) "Dark-theme preview exit $($darkPreview.ExitCode): $($darkPreview.Stderr)."
    $customDir = Join-Path $docExamples 'custom-theme'
    New-Item -ItemType Directory -Force -Path (Join-Path $customDir 'themes') | Out-Null
    Set-Content -LiteralPath (Join-Path $customDir 'capacity.md') -Encoding utf8 -Value $capacityExample.text
    Set-Content -LiteralPath (Join-Path $customDir 'authoring.yaml') -Encoding utf8 -Value $customConfigBlock.Groups['body'].Value
    Set-Content -LiteralPath (Join-Path $customDir 'themes/technical.json') -Encoding utf8 -Value $themeJsonBlock.Groups['body'].Value
    $customPreview = Invoke-Yadg 'preview-custom-theme' $root @('graphics','preview','--source',(Join-Path $customDir 'capacity.md'),'--id','capacity','--config',(Join-Path $customDir 'authoring.yaml'),'--output',(Join-Path $outputs 'preview-capacity-custom.svg'))
    Add-Check 'preview-custom-theme' (($customPreview.ExitCode -eq 0) -and (Test-Path (Join-Path $outputs 'preview-capacity-custom.svg'))) "Custom-theme preview exit $($customPreview.ExitCode): $($customPreview.Stderr)."
    $darkThemeDistinct = (Get-Sha256 (Join-Path $outputs 'preview-capacity-dark.svg')) -ne (Get-Sha256 (Join-Path $outputs 'preview-capacity-workspace-light.svg'))
    $customThemeDistinct = (Get-Sha256 (Join-Path $outputs 'preview-capacity-custom.svg')) -ne (Get-Sha256 (Join-Path $outputs 'preview-capacity-workspace-light.svg'))
    Add-Check 'graphics-theme-selection-changes-svg' ($darkThemeDistinct -and $customThemeDistinct) 'Dark and custom documented theme selection produce distinct SVG bytes from workspace light.'
    # One fatal identity error must leave an existing preview byte-for-byte unchanged; one accepted G recovery must remain visible.
    $duplicateSource = Join-Path $docExamples 'duplicate.md'
    Set-Content -LiteralPath $duplicateSource -Encoding utf8 -Value ($capacityExample.text + "`n" + $capacityExample.text)
    $protectedPreview = Join-Path $docExamples 'protected.svg'
    Set-Content -LiteralPath $protectedPreview -Encoding utf8 -Value 'protected prior output'
    $protectedSha = Get-Sha256 $protectedPreview
    $duplicate = Invoke-Yadg 'preview-duplicate-identity' $root @('graphics','preview','--source',$duplicateSource,'--id','capacity','--output',$protectedPreview)
    Add-Check 'preview-duplicate-preserves-output' (($duplicate.ExitCode -ne 0) -and ($duplicate.Stderr -match 'YADG-GRAPHIC-') -and ((Get-Sha256 $protectedPreview) -eq $protectedSha)) "Duplicate preview exit $($duplicate.ExitCode); prior output preserved."
    $recoverySource = Join-Path $repo 'docs/research/native-graphics-references/G-content-preserving-recovery.md'
    $recoveryPreview = Join-Path $outputs 'preview-content-recovery.svg'
    $recovery = Invoke-Yadg 'preview-content-recovery' $root @('graphics','preview','--source',$recoverySource,'--id','content-recovery','--output',$recoveryPreview)
    Add-Check 'preview-content-recovery' (($recovery.ExitCode -eq 0) -and (Test-Path $recoveryPreview) -and ($recovery.Stderr.Trim().Length -gt 0)) "Recovery fixture exit $($recovery.ExitCode); expected visible warnings: $($recovery.Stderr.Trim())."
    $hostInfo['nativeGraphicsExamples'] = [ordered]@{
        examples = @($graphicsExamples | ForEach-Object { [ordered]@{ id = $_.id; inputSha256 = Get-Sha256 (Join-Path $docExamples "$($_.id).md"); outputSha256 = Get-Sha256 (Join-Path $outputs "preview-$($_.id).svg"); diagnostics = (Get-Content -LiteralPath (Join-Path $logs "doc-preview-$($_.id).txt") -Raw) } })
        defaultNoAmbientOutputSha256 = Get-Sha256 (Join-Path $noAmbient 'default-light.svg')
        workspaceLightOutputSha256 = Get-Sha256 (Join-Path $outputs 'preview-capacity-workspace-light.svg')
        darkThemeOutputSha256 = Get-Sha256 (Join-Path $outputs 'preview-capacity-dark.svg')
        customThemeOutputSha256 = Get-Sha256 (Join-Path $outputs 'preview-capacity-custom.svg')
        recoveryDiagnostics = $recovery.Stderr
    }

    # The atlas and slide preview payloads must be the exact SVG byte sequences embedded by the installed authoring path.
    $atlasPreview = Join-Path $outputs 'preview-atlas-native-graphics.svg'
    $slidePreview = Join-Path $outputs 'preview-slide-native-graphics.svg'
    $atlasRender = Invoke-Yadg 'preview-showcase-atlas' $exampleWorkspace @('graphics','preview','--source','chapters/10-diagram-atlas.md','--id','atlas-native-graphics','--workspace',$exampleWorkspace,'--output',$atlasPreview)
    Add-Check 'preview-showcase-atlas' (($atlasRender.ExitCode -eq 0) -and (Test-Path $atlasPreview)) "Atlas native graphic preview exit $($atlasRender.ExitCode): $($atlasRender.Stderr)."
    $slideRender = Invoke-Yadg 'preview-showcase-slide' $exampleWorkspace @('graphics','preview','--source','slides/overview.md','--id','slide-native-graphics','--workspace',$exampleWorkspace,'--output',$slidePreview)
    Add-Check 'preview-showcase-slide' (($slideRender.ExitCode -eq 0) -and (Test-Path $slidePreview)) "Companion slide native graphic preview exit $($slideRender.ExitCode): $($slideRender.Stderr)."
    $docxArchive = [IO.Compression.ZipFile]::OpenRead($exampleDocx)
    try {
        $docxXml = @($docxArchive.Entries | Where-Object { $_.FullName -match '^word/.*\.xml$' } | ForEach-Object { Read-ZipText $docxArchive $_.FullName }) -join "`n"
        $docxSvgEntries = @($docxArchive.Entries | Where-Object { $_.FullName -match '(^|/)media/[^/]+\.svg$' })
        $atlasSha = Get-Sha256 $atlasPreview
        $docxAtlasMatch = @($docxSvgEntries | Where-Object { (Get-ZipEntrySha256 $_) -eq $atlasSha }).Count -gt 0
        Add-Check 'showcase-docx-svg-embedding' (($docxSvgEntries.Count -ge 6) -and ($docxXml -match 'svgBlip') -and $docxAtlasMatch) "DOCX SVG count=$($docxSvgEntries.Count); exact atlas SVG embedded=$docxAtlasMatch."
        $showcaseSvgText = (@($docxSvgEntries | ForEach-Object { Read-ZipText $docxArchive $_.FullName })) -join "`n"
        Add-Check 'showcase-docx-user-and-chart-svg' (($showcaseSvgText -match 'Authored SVG') -and ($showcaseSvgText -match 'Addition A') -and ($showcaseSvgText -match 'Discharge') -and ($showcaseSvgText -match 'Contract') -and ($showcaseSvgText -match 'Default')) 'DOCX embeds the authored SVG fence, reconciled waterfall and discrete timeline SVG pictures.'
        $intentionalDocxExamples = @('{{section:architecture}}', '{{content:cover-summary}}', '{{figure:authoring-boundary}}')
        $docxXmlWithoutExamples = $docxXml
        foreach ($literal in $intentionalDocxExamples) { $docxXmlWithoutExamples = $docxXmlWithoutExamples.Replace($literal, '') }
        Add-Check 'showcase-docx-no-unresolved-tags' ($docxXmlWithoutExamples -notmatch '\{\{') 'No unresolved controls remain after accounting for the three literal controls shown in a code example.'
        $missingDocxExamples = @($intentionalDocxExamples | Where-Object { -not $docxXml.Contains($_) })
        Add-Check 'showcase-docx-literal-control-examples' ($missingDocxExamples.Count -eq 0) "Literal template-control examples preserved: $($intentionalDocxExamples.Count - $missingDocxExamples.Count)/$($intentionalDocxExamples.Count)."
    } finally { $docxArchive.Dispose() }
    $deckArchive = [IO.Compression.ZipFile]::OpenRead($exampleDeck)
    try {
        $slideEntries = @($deckArchive.Entries | Where-Object { $_.FullName -match '^ppt/slides/slide\d+\.xml$' })
        $slideXml = @($slideEntries | ForEach-Object { Read-ZipText $deckArchive $_.FullName }) -join "`n"
        $deckSvgEntries = @($deckArchive.Entries | Where-Object { $_.FullName -match '^ppt/media/[^/]+\.svg$' })
        $slideSha = Get-Sha256 $slidePreview
        $deckSlideMatch = @($deckSvgEntries | Where-Object { (Get-ZipEntrySha256 $_) -eq $slideSha }).Count -gt 0
        Add-Check 'showcase-pptx-20-slides' ($slideEntries.Count -eq 20) "Authored PPTX slide count=$($slideEntries.Count)."
        Add-Check 'showcase-pptx-native-structure' (($slideXml -match '<p:pic') -and ($slideXml -match 'svgBlip') -and ($slideXml -match '<a:tbl') -and ($slideXml -match 'Three ways to create an SVG figure') -and ($slideXml -notmatch '\{\{')) 'Showcase has editable text/table objects, native pictures and no unresolved controls.'
        Add-Check 'showcase-pptx-svg-embedding' (($deckSvgEntries.Count -ge 6) -and $deckSlideMatch) "PPTX SVG count=$($deckSvgEntries.Count); exact companion-slide SVG embedded=$deckSlideMatch."
        $showcaseDeckSvg = (@($deckSvgEntries | ForEach-Object { Read-ZipText $deckArchive $_.FullName })) -join "`n"
        Add-Check 'showcase-pptx-user-and-chart-svg' (($showcaseDeckSvg -match 'Authored SVG') -and ($showcaseDeckSvg -match 'Addition A') -and ($showcaseDeckSvg -match 'Discharge') -and ($showcaseDeckSvg -match 'Contract') -and ($showcaseDeckSvg -match 'Default')) 'PPTX embeds the authored SVG fence, reconciled waterfall and discrete timeline SVG pictures.'
    } finally { $deckArchive.Dispose() }
    Copy-Item -LiteralPath $exampleDocx -Destination (Join-Path $outputs 'authored-showcase.docx')
    Copy-Item -LiteralPath $exampleDeck -Destination (Join-Path $outputs 'authored-showcase.pptx')

    # 4c. Repair selected missing resources in disposable copies of existing application-origin fixtures.
    $repairDocInput = Join-Path $root 'repair-docx-missing-unordered.docx'
    $repairDocOutput = Join-Path $outputs 'repair-docx-unordered.docx'
    $wordRepairFixture = Join-Path $showcaseSource 'YadgTemplates/report.docx'
    Copy-Item -LiteralPath $wordRepairFixture -Destination $repairDocInput
    $wordArchive = [IO.Compression.ZipFile]::Open($repairDocInput, [IO.Compression.ZipArchiveMode]::Update)
    try {
        [xml] $stylesXml = Read-ZipText $wordArchive 'word/styles.xml'
        $wordNamespaces = [Xml.XmlNamespaceManager]::new($stylesXml.NameTable)
        $wordNamespaces.AddNamespace('w', 'http://schemas.openxmlformats.org/wordprocessingml/2006/main')
        foreach ($style in @($stylesXml.SelectNodes('//w:style[starts-with(@w:styleId,"ListBullet")]', $wordNamespaces))) { $style.ParentNode.RemoveChild($style) | Out-Null }
        Set-ZipText $wordArchive 'word/styles.xml' $stylesXml.OuterXml
        # The showcase template has a valid bound unordered prototype that correctly
        # outranks its named style. Remove the complete unordered prototype and only
        # its binding from this disposable fixture so repair is genuinely exercised.
        [xml] $documentXml = Read-ZipText $wordArchive 'word/document.xml'
        $documentNamespaces = [Xml.XmlNamespaceManager]::new($documentXml.NameTable)
        $documentNamespaces.AddNamespace('w', 'http://schemas.openxmlformats.org/wordprocessingml/2006/main')
        $prototypeParagraphs = @($documentXml.SelectNodes('//w:body//w:p', $documentNamespaces))
        $prototypeStart = -1
        $prototypeEnd = -1
        for ($index = 0; $index -lt $prototypeParagraphs.Count; $index++) {
            if ($prototypeParagraphs[$index].InnerText.Trim() -eq '{{yadg:prototype:bullet-item}}') { $prototypeStart = $index; break }
        }
        if ($prototypeStart -lt 0) { throw 'Showcase Word template has no unordered-list prototype to remove from the disposable repair fixture.' }
        for ($index = $prototypeStart + 1; $index -lt $prototypeParagraphs.Count; $index++) {
            if ($prototypeParagraphs[$index].InnerText.Trim() -eq '{{/yadg:prototype:bullet-item}}') { $prototypeEnd = $index; break }
        }
        if ($prototypeEnd -lt $prototypeStart) { throw 'Showcase Word unordered-list prototype has no closing marker.' }
        for ($index = $prototypeEnd; $index -ge $prototypeStart; $index--) { $prototypeParagraphs[$index].ParentNode.RemoveChild($prototypeParagraphs[$index]) | Out-Null }
        foreach ($paragraph in @($documentXml.SelectNodes('//w:body//w:p[.//w:t[contains(.,"unorderedListItem: bullet-item")]]', $documentNamespaces))) { $paragraph.ParentNode.RemoveChild($paragraph) | Out-Null }
        Set-ZipText $wordArchive 'word/document.xml' $documentXml.OuterXml
    } finally { $wordArchive.Dispose() }
    $repairDocOriginalSha = Get-Sha256 $repairDocInput
    $repairDocDry = Invoke-Yadg 'repair-docx-unordered-dry-run' $root @('template','repair',$repairDocInput,'--component','unordered','--dry-run')
    Add-Check 'repair-docx-unordered-dry-run' (($repairDocDry.ExitCode -eq 0) -and -not (Test-Path $repairDocOutput) -and ((Get-Sha256 $repairDocInput) -eq $repairDocOriginalSha)) "Dry run exit=$($repairDocDry.ExitCode); input preserved and no output created."
    $repairDoc = Invoke-Yadg 'repair-docx-unordered' $root @('template','repair',$repairDocInput,'--component','unordered','--output',$repairDocOutput)
    Add-Check 'repair-docx-unordered' (($repairDoc.ExitCode -eq 0) -and (Test-Path $repairDocOutput) -and ((Get-Sha256 $repairDocInput) -eq $repairDocOriginalSha)) "Repair exit=$($repairDoc.ExitCode); input hash unchanged."
    $repairDocArchive = [IO.Compression.ZipFile]::OpenRead($repairDocOutput)
    try {
        $repairedStylesXml = Read-ZipText $repairDocArchive 'word/styles.xml'
        $repairedNumberingXml = Read-ZipText $repairDocArchive 'word/numbering.xml'
        Add-Check 'repair-docx-native-unordered-numbering' (($repairedStylesXml -match 'YadgRepairUnordered') -and ($repairedNumberingXml -match 'w:numFmt w:val="bullet"') -and ([regex]::Matches($repairedNumberingXml,'<w:lvl\b').Count -ge 9)) 'Repaired DOCX contains the selected native unordered style and nine-level bullet numbering.'
    } finally { $repairDocArchive.Dispose() }
    $repairDocConflictBefore = Get-Sha256 $repairDocOutput
    $repairDocConflict = Invoke-Yadg 'repair-docx-unordered-no-overwrite' $root @('template','repair',$repairDocInput,'--component','unordered','--output',$repairDocOutput)
    Add-Check 'repair-docx-no-overwrite' (($repairDocConflict.ExitCode -eq 2) -and ((Get-Sha256 $repairDocOutput) -eq $repairDocConflictBefore)) 'Repair refuses an existing destination and preserves its bytes.'
    $repairDocWorkspace = Join-Path $root 'repair-docx-authoring'
    Copy-Item -Path $exampleWorkspace -Destination $repairDocWorkspace -Recurse
    Copy-Item -LiteralPath $repairDocOutput -Destination (Join-Path $repairDocWorkspace 'YadgTemplates/report.docx') -Force
    $repairDocCheck = Invoke-Yadg 'repair-docx-strict-authoring-check' $repairDocWorkspace @('check')
    $repairDocBuild = Invoke-Yadg 'repair-docx-strict-authoring-build' $repairDocWorkspace @('build')
    Add-Check 'repair-docx-strict-authoring' (($repairDocCheck.ExitCode -eq 0) -and ($repairDocBuild.ExitCode -eq 0)) "Repaired template strict check/build exits=$($repairDocCheck.ExitCode)/$($repairDocBuild.ExitCode)."
    Copy-Item -LiteralPath $repairDocOutput -Destination (Join-Path $outputs 'repaired-unordered.docx')

    $repairPptInput = Join-Path $root 'repair-pptx-missing-content-prototype.pptx'
    $repairPptOutput = Join-Path $outputs 'repair-pptx-content-prototype.pptx'
    $pptRepairFixture = Join-Path $repo 'tests/fixtures/m0018/powerpoint-origin.pptx'
    Copy-Item -LiteralPath $pptRepairFixture -Destination $repairPptInput
    $pptArchive = [IO.Compression.ZipFile]::Open($repairPptInput, [IO.Compression.ZipArchiveMode]::Update)
    try {
        $drawingNamespaces = [Xml.XmlNamespaceManager]::new([Xml.NameTable]::new())
        $drawingNamespaces.AddNamespace('p', 'http://schemas.openxmlformats.org/presentationml/2006/main')
        $drawingNamespaces.AddNamespace('a', 'http://schemas.openxmlformats.org/drawingml/2006/main')
        $targetEntry = $null
        foreach ($entry in @($pptArchive.Entries | Where-Object { $_.FullName -match '^ppt/slides/slide\d+\.xml$' })) {
            $slideText = Read-ZipText $pptArchive $entry.FullName
            if ($slideText.Contains('{{slide:content}}')) { $targetEntry = $entry.FullName; break }
        }
        if (-not $targetEntry) { throw 'Application-origin PowerPoint fixture has no content prototype slide.' }
        [xml] $contentSlideXml = Read-ZipText $pptArchive $targetEntry
        $drawingNamespaces = [Xml.XmlNamespaceManager]::new($contentSlideXml.NameTable)
        $drawingNamespaces.AddNamespace('p', 'http://schemas.openxmlformats.org/presentationml/2006/main')
        $drawingNamespaces.AddNamespace('a', 'http://schemas.openxmlformats.org/drawingml/2006/main')
        foreach ($markerShape in @($contentSlideXml.SelectNodes('//p:sp[.//a:t[contains(.,"{{")]] | //p:graphicFrame[.//a:t[contains(.,"{{")]]', $drawingNamespaces))) { $markerShape.ParentNode.RemoveChild($markerShape) | Out-Null }
        Set-ZipText $pptArchive $targetEntry $contentSlideXml.OuterXml
    } finally { $pptArchive.Dispose() }
    $repairPptOriginalSha = Get-Sha256 $repairPptInput
    $repairPptDry = Invoke-Yadg 'repair-pptx-content-dry-run' $root @('template','repair',$repairPptInput,'--layout','content','--dry-run')
    Add-Check 'repair-pptx-content-dry-run' (($repairPptDry.ExitCode -eq 0) -and -not (Test-Path $repairPptOutput) -and ((Get-Sha256 $repairPptInput) -eq $repairPptOriginalSha)) "Dry run exit=$($repairPptDry.ExitCode); input preserved and no output created."
    $repairPpt = Invoke-Yadg 'repair-pptx-content-layout-only' $root @('template','repair',$repairPptInput,'--layout','content','--output',$repairPptOutput)
    Add-Check 'repair-pptx-layout-only' (($repairPpt.ExitCode -eq 0) -and (Test-Path $repairPptOutput) -and ((Get-Sha256 $repairPptInput) -eq $repairPptOriginalSha)) "--layout-only repair exit=$($repairPpt.ExitCode); input hash unchanged."
    $repairPptArchive = [IO.Compression.ZipFile]::OpenRead($repairPptOutput)
    try {
        $repairedSlideXml = (@($repairPptArchive.Entries | Where-Object { $_.FullName -match '^ppt/slides/slide\d+\.xml$' } | ForEach-Object { Read-ZipText $repairPptArchive $_.FullName })) -join "`n"
        Add-Check 'repair-pptx-native-prototype' (($repairedSlideXml -match '\{\{slide:content\}\}') -and ($repairedSlideXml -match '\{\{content\}\}')) 'Repair created a complete native content prototype with slide and region markers.'
    } finally { $repairPptArchive.Dispose() }
    $repairPptWorkspace = Join-Path $root 'repair-pptx-authoring'
    New-Item -ItemType Directory -Force -Path $repairPptWorkspace | Out-Null
    $repairPptSource = Join-Path $repairPptWorkspace 'source.md'
    Set-Content -LiteralPath $repairPptSource -Encoding utf8 -Value "# Repaired content`n`n- First item`n- Second item"
    $repairPptAuthored = Join-Path $outputs 'repaired-content-list.pptx'
    $repairPptBuild = Invoke-Yadg 'repair-pptx-strict-authoring-build' $repairPptWorkspace @('presentation','build','--template',$repairPptOutput,'--source',$repairPptSource,'--output',$repairPptAuthored)
    Add-Check 'repair-pptx-strict-authoring' (($repairPptBuild.ExitCode -eq 0) -and (Test-Path $repairPptAuthored)) "Strict authoring from repaired native prototype exit=$($repairPptBuild.ExitCode)."
    Copy-Item -LiteralPath $repairPptOutput -Destination (Join-Path $outputs 'repaired-content-prototype.pptx')

    # 4d. Exercise local SVG files through the installed command in both formats on a disposable showcase copy.
    $localSvgWorkspace = Join-Path $root 'local-svg-showcase'
    Copy-Item -Path $exampleWorkspace -Destination $localSvgWorkspace -Recurse
    $localSvgDirectory = Join-Path $localSvgWorkspace 'assets'
    New-Item -ItemType Directory -Force -Path $localSvgDirectory | Out-Null
    $localSvgPath = Join-Path $localSvgDirectory 'user.svg'
    $localSvgText = '<svg xmlns="http://www.w3.org/2000/svg" width="120" height="40" viewBox="0 0 120 40"><rect x="1" y="1" width="118" height="38" fill="#F2F6FA" stroke="#607D98"/><text x="8" y="26" font-family="sans-serif" font-size="16" fill="#244B70">Local SVG</text></svg>'
    [IO.File]::WriteAllText($localSvgPath, $localSvgText, [Text.UTF8Encoding]::new($false))
    $localSvgSha = Get-Sha256 $localSvgPath
    Add-Content -LiteralPath (Join-Path $localSvgWorkspace 'chapters/07-diagrams.md') -Encoding utf8 -Value "`n`n![Local vector example](../assets/user.svg){#local-vector}"
    Add-Content -LiteralPath (Join-Path $localSvgWorkspace 'slides/overview.md') -Encoding utf8 -Value "`n`n# A local vector file {#image}`n`n## image {#image}`n`n![Local vector example](../assets/user.svg){#slide-local-vector}"
    $localSvgCheck = Invoke-Yadg 'local-svg-showcase-check' $localSvgWorkspace @('check')
    Add-Check 'local-svg-showcase-check' (($localSvgCheck.ExitCode -eq 0) -and ($localSvgCheck.Stderr.Trim() -eq '')) "Disposable local SVG check exit=$($localSvgCheck.ExitCode): $($localSvgCheck.Stderr)."
    $localSvgBuild = Invoke-Yadg 'local-svg-showcase-build' $localSvgWorkspace @('build')
    Add-Check 'local-svg-showcase-build' (($localSvgBuild.ExitCode -eq 0) -and ($localSvgBuild.Stderr.Trim() -eq '')) "Disposable local SVG build exit=$($localSvgBuild.ExitCode): $($localSvgBuild.Stderr)."
    $localSvgDocx = Join-Path $localSvgWorkspace 'YadgPreWords/report.docx'
    $localSvgDeck = Join-Path $localSvgWorkspace 'YadgPresentations/overview.pptx'
    $localDocxArchive = [IO.Compression.ZipFile]::OpenRead($localSvgDocx)
    try {
        $localDocxSvg = @($localDocxArchive.Entries | Where-Object { $_.FullName -match '(^|/)media/[^/]+\.svg$' })
        $localDocxMatch = @($localDocxSvg | Where-Object { (Get-ZipEntrySha256 $_) -eq $localSvgSha }).Count -eq 1
        Add-Check 'local-svg-docx-exact-content' $localDocxMatch 'DOCX embeds the local UTF-8 SVG source byte-for-byte.'
    } finally { $localDocxArchive.Dispose() }
    $localDeckArchive = [IO.Compression.ZipFile]::OpenRead($localSvgDeck)
    try {
        $localDeckSvg = @($localDeckArchive.Entries | Where-Object { $_.FullName -match '^ppt/media/[^/]+\.svg$' })
        $localDeckMatch = @($localDeckSvg | Where-Object { (Get-ZipEntrySha256 $_) -eq $localSvgSha }).Count -eq 1
        Add-Check 'local-svg-pptx-exact-content' $localDeckMatch 'PPTX embeds the local UTF-8 SVG source byte-for-byte.'
    } finally { $localDeckArchive.Dispose() }
    $localSvgBeforeDocx = Get-Sha256 $localSvgDocx
    $localSvgBeforeDeck = Get-Sha256 $localSvgDeck
    [IO.File]::WriteAllText($localSvgPath, '<!DOCTYPE svg [<!ENTITY x "y">]><svg xmlns="http://www.w3.org/2000/svg" width="10" height="10"><text>&x;</text></svg>', [Text.UTF8Encoding]::new($false))
    foreach ($yolo in @($false, $true)) {
        $unsafeArgs = @('build')
        if ($yolo) { $unsafeArgs += '--yolo' }
        $mode = if ($yolo) { 'yolo' } else { 'strict' }
        $unsafeSvg = Invoke-Yadg "local-svg-unsafe-$mode" $localSvgWorkspace $unsafeArgs
        Add-Check "local-svg-unsafe-$mode-rejected" (($unsafeSvg.ExitCode -eq 2) -and ($unsafeSvg.Stderr -match 'YADG-SVG-')) "Unsafe local SVG exit=$($unsafeSvg.ExitCode); diagnostics=$($unsafeSvg.Stderr.Trim())."
        Add-Check "local-svg-$mode-preserves-output" (((Get-Sha256 $localSvgDocx) -eq $localSvgBeforeDocx) -and ((Get-Sha256 $localSvgDeck) -eq $localSvgBeforeDeck)) 'Existing DOCX and PPTX outputs remain byte-identical after unsafe SVG rejection.'
    }
    Copy-Item -LiteralPath $localSvgDocx -Destination (Join-Path $outputs 'local-svg-showcase.docx')
    Copy-Item -LiteralPath $localSvgDeck -Destination (Join-Path $outputs 'local-svg-showcase.pptx')

    # 5. Mixed workspace from the committed consumer sample and committed template fixtures.
    $ws = Join-Path $root 'workspace'
    New-Item -ItemType Directory -Force -Path $ws | Out-Null
    Copy-Item -Path (Join-Path $sample '*') -Destination $ws -Recurse
    $releaseStoryValue = "Installed YADG $version release candidate"
    $sampleConfig = Join-Path $ws 'YADG.md'
    $sampleConfigText = Get-Content -LiteralPath $sampleConfig -Raw
    $sampleConfigText = [regex]::Replace($sampleConfigText, '(?m)^  story-value:\s*"[^"]*"\s*$', "  story-value: `"$releaseStoryValue`"", 1)
    Set-Content -LiteralPath $sampleConfig -Encoding utf8 -Value $sampleConfigText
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
        $documentText = Read-ZipText $docxArchive 'word/document.xml'
        $svgParts = @($docxArchive.Entries | Where-Object { $_.FullName -match '(^|/)media/[^/]+\.svg$' })
        $svgText = (@($svgParts | ForEach-Object { $r = [IO.StreamReader]::new($_.Open()); try { $r.ReadToEnd() } finally { $r.Dispose() } })) -join "`n"
        $hasNativeSvgBlip = $documentText.IndexOf('svgBlip', [StringComparison]::OrdinalIgnoreCase) -ge 0
        Add-Check 'docx-native-svg' (($svgParts.Count -ge 2) -and $hasNativeSvgBlip) "SVG parts: $($svgParts.Count); native SVG reference: $hasNativeSvgBlip."
        Add-Check 'docx-svg-labels' (($svgText -match 'Service') -and ($svgText -match 'Worker') -and ($svgText -match 'Plan') -and ($svgText -match 'Build') -and ($svgText -match 'Release')) 'Built-in and DiagramForge SVG labels, including separate-edge flow nodes, are present.'
        Add-Check 'docx-value-and-no-tags' (($documentText -match [regex]::Escape($releaseStoryValue)) -and ($documentText -notmatch '\{\{')) 'Workspace value substituted; no unresolved visible tags in body.'
        Add-Check 'docx-caption-references' (($documentText -match 'Figure') -and ($documentText -match 'SEQ')) 'Numbered figure caption fields are present.'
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
    $directStoryValue = "Direct YADG $version release candidate"
    Set-Content -LiteralPath $directConfig -Encoding utf8 -Value @('yadg:', '  version: 1', 'values:', "  story-value: `"$directStoryValue`"", 'diagrams:', '  autoDetect: true')
    $directDocx = Join-Path $direct 'direct-report.docx'
    $directDoc = Invoke-Yadg 'direct-document-build' $ws @('document', 'build', '--template', (Join-Path $ws 'YadgTemplates/report.docx'), '--source', (Join-Path $ws 'content.md'), '--output', $directDocx, '--config', $directConfig)
    Add-Check 'direct-document-build' ($directDoc.ExitCode -eq 0) "direct document exit $($directDoc.ExitCode): $($directDoc.Stderr)"
    $directDeck = Join-Path $direct 'direct-overview.pptx'
    $directPptx = Invoke-Yadg 'direct-presentation-build' $ws @('presentation', 'build', '--template', (Join-Path $ws 'YadgTemplates/overview.pptx'), '--source', (Join-Path $ws 'slides/overview.md'), '--output', $directDeck, '--config', $directConfig)
    Add-Check 'direct-presentation-build' ($directPptx.ExitCode -eq 0) "direct deck exit $($directPptx.ExitCode): $($directPptx.Stderr)"
    $directArchive = [IO.Compression.ZipFile]::OpenRead($directDocx)
    try { $directText = Read-ZipText $directArchive 'word/document.xml' } finally { $directArchive.Dispose() }
    Add-Check 'direct-config-value' ($directText -match [regex]::Escape($directStoryValue)) 'Direct DOCX uses the explicit --config value.'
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

    # 8. Real supported consumers use the installed mixed-format showcase as the single native consumer target.
    $officeWord = Join-Path $root 'office-word'
    Copy-Item -Path $exampleWorkspace -Destination $officeWord -Recurse
    $authoredDocx = Join-Path $exampleWorkspace 'YadgPreWords/report.docx'
    $authoredDeck = Join-Path $exampleWorkspace 'YadgPresentations/overview.pptx'
    $word = Invoke-Yadg 'render-word' $officeWord @('render', '--renderer', 'word')
    Add-Check 'word-finalization' ($word.ExitCode -eq 0 -and (Test-Path (Join-Path $officeWord 'YadgWords/report.docx'))) "Word render exit $($word.ExitCode): $($word.Stderr)"
    $wordVersion = if ($word.Stdout -match '\(([0-9.]+)\)') { $Matches[1] } else { 'unknown' }
    $hostInfo['word'] = [ordered]@{ version = $wordVersion }
    Copy-Item -LiteralPath (Join-Path $officeWord 'YadgWords/report.docx') -Destination (Join-Path $outputs 'finalized-word.docx')
    $officeLo = Join-Path $root 'office-libreoffice'
    Copy-Item -Path $exampleWorkspace -Destination $officeLo -Recurse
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
            $slideTargets = [ordered]@{
                'native-graphics' = 'Three ways to create an SVG figure'
                'authored-vector' = 'An authored vector picture'
                'balance-bridge' = 'Reconcile a balance'
                'event-slots' = 'Compare discrete event slots'
                'text-grid' = 'The source-controlled workspace'
                'diagramforge' = 'A wireframe is a design sketch'
                'updated-comparison' = 'Choose the diagram path for the job'
            }
            $slidePages = [ordered]@{}
            for ($i = 1; $i -le $slideCount; $i++) {
                $slide = $presentation.Slides.Item($i)
                $text = New-Object System.Collections.Generic.List[string]
                foreach ($shape in $slide.Shapes) {
                    if ($shape.HasTextFrame -eq -1 -and $shape.TextFrame.HasText -eq -1) { $text.Add([string]$shape.TextFrame.TextRange.Text) }
                }
                $slideText = $text -join "`n"
                foreach ($targetName in $slideTargets.Keys) {
                    if (-not $slidePages.Contains($targetName) -and $slideText -match [regex]::Escape($slideTargets[$targetName])) { $slidePages[$targetName] = $i }
                }
            }
            foreach ($targetName in $slideTargets.Keys) {
                $page = $slidePages[$targetName]
                Add-Check "powerpoint-target-$targetName" ($null -ne $page) "Located '$($slideTargets[$targetName])' at slide $page from actual slide text."
                $presentation.Slides.Item([int]$page).Export((Join-Path $slideDir "$targetName.png"), 'PNG', 1280, 720)
            }
        } finally { $presentation.Close() }
    } finally { $pp.Quit() }
    Add-Check 'powerpoint-opens-showcase' ($slideCount -eq 20) "PowerPoint $ppVersion opened the 20-slide showcase."
    $hostInfo['powerPoint'] = [ordered]@{ version = $ppVersion; slides = $slideCount; representativeSlides = $slidePages }
    $impressDir = Join-Path $consumer 'impress'
    New-Item -ItemType Directory -Force -Path $impressDir | Out-Null
    Copy-Item -LiteralPath $authoredDeck -Destination (Join-Path $impressDir 'overview.pptx')
    # LibreOffice's first-run profile creation aborts (0xC0000409 in soffice.bin) for long profile paths; observed at about 150+ characters.
    # The Impress profile therefore uses a short disposable directory under the temporary root. The input deck stays in the run folder.
    $impressProfileRoot = Join-Path ([IO.Path]::GetTempPath()) ('yadg-m0028-impress-' + [guid]::NewGuid().ToString('N').Substring(0, 8))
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
    foreach ($targetName in $slidePages.Keys) {
        $page = [int]$slidePages[$targetName]
        $png = Join-Path $run "observations/impress/$targetName.png"
        $rasterize = Invoke-Tool 'powershell.exe' @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $PSScriptRoot 'export-pdf-page.ps1'), '-Pdf', $impressPdf, '-OutFile', $png, '-Page', "$page") $root
        Save-Log "impress-$targetName-rasterize" $rasterize
        Add-Check "impress-$targetName-rendered" (($rasterize.ExitCode -eq 0) -and (Test-Path $png)) "Impress slide $page rasterized for $targetName."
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
    $generatedNames = @('YadgPreWords', 'YadgPresentations', 'content.md')
    $generatedInputs = @($generatedNames | ForEach-Object { Join-Path $isolation $_ } | Where-Object { Test-Path -LiteralPath $_ })
    if ($generatedInputs.Count -gt 0) { Remove-Item -LiteralPath $generatedInputs -Recurse -Force }
    $isolated = Invoke-Yadg 'publish-without-authoring-inputs' $isolation @('publish', '--publish-path', (Join-Path $root 'publish-isolated-destination'))
    Add-Check 'publish-no-build-required' ($isolated.ExitCode -eq 0) "publish with authored inputs removed exit $($isolated.ExitCode)."

    # 9. Local-only push helper against a disposable local feed directory.
    $feed = Join-Path $root 'local-push-feed'
    New-Item -ItemType Directory -Force -Path $feed | Out-Null
    $pushScript = Join-Path $repo 'eng/publish-nuget.ps1'
    $push = Invoke-Tool 'pwsh' @('-NoProfile', '-NonInteractive', '-File', $pushScript, '-Source', $feed, '-PackagePath', $package) $repo @{ NUGET_API_KEY = '' }
    Save-Log 'local-push' $push
    Add-Check 'local-push-helper' ($push.ExitCode -eq 0) "publish-nuget exit $($push.ExitCode): $($push.Stderr)"
    $pushed = Join-Path $feed "Yadg.$version.nupkg"
    Add-Check 'local-push-identical' ((Test-Path $pushed) -and ((Get-Sha256 $pushed) -eq $packageSha)) 'Local feed copy is byte-identical to the candidate.'
    $missingSource = Invoke-Tool 'pwsh' @('-NoProfile', '-NonInteractive', '-File', $pushScript, '-PackagePath', $package) $repo @{ NUGET_API_KEY = '' }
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
    $statusLines = @(git -C $repo status --porcelain --untracked-files=all)
    $preservedUserUntracked = @($statusLines | Where-Object { $_ -match '^\?\? \.guide-sync/pending/M0018-presentations\.md$' })
    $candidateChanges = @($statusLines | Where-Object { $_ -notmatch '^\?\? \.guide-sync/pending/M0018-presentations\.md$' })
    $dirty = $candidateChanges.Count
    $pinned = (Get-Content -LiteralPath (Join-Path $repo 'eng/diagramforge-pin.json') -Raw | ConvertFrom-Json).revision
    $documentationHashes = @('README.md','CHANGELOG.md','docs/user/NATIVE-GRAPHICS.md','docs/user/MARKDOWN-AUTHORING.md','docs/user/CONFIGURATION.md','docs/engineering/RELEASE.md' | ForEach-Object { [ordered]@{ path = $_; sha256 = Get-Sha256 (Join-Path $repo $_) } })
    $evidenceRecord = [ordered]@{
        milestone = 'M0028'
        status = $status
        failure = $failure
        candidateRevision = $revision
        workingTreeClean = ($dirty -eq 0)
        preservedPreExistingUntrackedState = $preservedUserUntracked.Count -gt 0
        diagramForgePin = $pinned
        package = $hostInfo['package']
        host = [ordered]@{ os = [Runtime.InteropServices.RuntimeInformation]::OSDescription; architecture = $hostInfo['platform']; pwsh = $PSVersionTable.PSVersion.ToString(); dotnetSdk = (dotnet --version) ; word = $hostInfo['word']; powerPoint = $hostInfo['powerPoint']; libreOffice = $hostInfo['libreOffice']; impress = $hostInfo['impress'] }
        installedTool = $hostInfo['installedTool']
        example = $hostInfo['example']
        nativeGraphicsExamples = $hostInfo['nativeGraphicsExamples']
        fixtures = $hostInfo['fixtures']
        candidateDocumentation = $documentationHashes
        checks = $checks
        outputs = @(Get-ChildItem -LiteralPath $outputs -File | ForEach-Object { [ordered]@{ name = $_.Name; sha256 = Get-Sha256 $_.FullName } })
        nativeObservations = if (Test-Path (Join-Path $run 'observations')) { @(Get-Tree (Join-Path $run 'observations')) } else { @() }
        externalPublication = 'none'
        run = [IO.Path]::GetRelativePath($repo, $run).Replace('\', '/')
    }
    $evidenceRecord | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath (Join-Path $run 'release-evidence.json') -Encoding utf8
    Write-Output "Evidence record: $(Join-Path $run 'release-evidence.json') ($status)."
}
if ($status -ne 'passed') { exit 2 }
exit 0
