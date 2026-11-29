param(
    [Parameter(Mandatory)] [string] $Yadg,
    [Parameter(Mandatory)] [string] $Fixture,
    [int] $InterruptAfterMilliseconds = 900,
    [int] $TemplateCount = 25
)

# M0021 A1 process-boundary check: a real Ctrl+C is delivered to a real yadg build running in its own hidden console.
# The console signalling runs in a separate helper process (eng/test-m0021-ctrl-c-signal.ps1), so this shell's console is untouched.
# The result is recorded as observed: a run that completes before the interruption is inconclusive, not cooperative cancellation.
$ErrorActionPreference = 'Stop'

function Get-OutputHashes([string] $directory) {
    $hashes = @{}
    if (Test-Path -LiteralPath $directory) {
        Get-ChildItem -LiteralPath $directory -Filter '*.docx' -File | ForEach-Object { $hashes[$_.Name] = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash }
    }
    return $hashes
}

$work = Join-Path ([IO.Path]::GetTempPath()) ('yadg-m0021-ctrlc-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work, (Join-Path $work 'YadgTemplates') | Out-Null
Set-Content -LiteralPath (Join-Path $work 'YADG.md') -Value "---`nyadg:`n  version: 1`nvalues:`n  story-value: ""Interrupted story""`n---`n"
1..$TemplateCount | ForEach-Object { Copy-Item -LiteralPath $Fixture -Destination (Join-Path $work ('YadgTemplates\t{0:D2}.docx' -f $_)) }
Set-Content -LiteralPath (Join-Path $work 'content.md') -Value "# Architecture {#architecture}`n`nPrevious prose.`n"

# Previous successful outputs that a cancelled build must not replace.
& $Yadg build --workspace $work | Out-Null
if ($LASTEXITCODE -ne 0) { throw "Baseline build failed with exit $LASTEXITCODE." }
$outputDirectory = Join-Path $work 'YadgPreWords'
$previous = Get-OutputHashes $outputDirectory

Set-Content -LiteralPath (Join-Path $work 'content.md') -Value "# Architecture {#architecture}`n`nChanged prose for the interrupted build.`n"
$stderr = Join-Path $work 'stderr.txt'
$child = Start-Process -FilePath $Yadg -ArgumentList @('build', '--workspace', $work) -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $work 'stdout.txt') -RedirectStandardError $stderr

Start-Sleep -Milliseconds $InterruptAfterMilliseconds
$delivered = -not $child.HasExited
if ($delivered) {
    $signal = Start-Process -FilePath 'pwsh' -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $PSScriptRoot 'test-m0021-ctrl-c-signal.ps1'), '-ProcessId', [string]$child.Id) -WindowStyle Hidden -PassThru
    $signal.WaitForExit()
    if ($signal.ExitCode -ne 0) { throw "Console signal helper failed with exit $($signal.ExitCode)." }
}
$child.WaitForExit()
$exit = $child.ExitCode
$errorText = if (Test-Path -LiteralPath $stderr) { Get-Content -LiteralPath $stderr -Raw } else { '' }
$after = Get-OutputHashes $outputDirectory
$preserved = ($previous.Count -eq $after.Count) -and (@($previous.Keys | Where-Object { $after[$_] -ne $previous[$_] }).Count -eq 0)
$leftover = @(Get-ChildItem -LiteralPath $work -Force -Filter '.yadg-build-stage-*' -ErrorAction SilentlyContinue).Count

$interpretation = if (-not $delivered) { 'inconclusive: the build finished before the interruption was delivered' }
    elseif ($exit -eq 130) { 'cooperative cancellation acknowledged at a safe boundary (130)' }
    elseif ($exit -eq 0) { 'inconclusive: the build completed before a checkpoint acknowledged the request' }
    else { "unexpected exit $exit" }
$result = [ordered]@{
    milestone = 'M0021'; check = 'A1 Ctrl+C process boundary'; workload = "yadg build with $TemplateCount DOCX templates"
    interruptionDelivered = $delivered; exitCode = $exit
    cancelledNoticeOnStderr = ($errorText -match 'cancelled: interruption acknowledged')
    previousOutputCount = $previous.Count; previousOutputPreserved = $preserved; stagingLeftover = $leftover
    interpretation = $interpretation
}
$result | ConvertTo-Json -Depth 4
Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
if ($exit -ne 130 -and $exit -ne 0) { exit 1 }
