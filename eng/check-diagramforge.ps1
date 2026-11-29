param(
    # Release candidates: the submodule must be exactly the pinned commit with no modified, staged or untracked files.
    [switch] $Strict
)

# Verifies the embedded DiagramForge dependency without changing it. It never updates the submodule to a new commit.
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$pinPath = Join-Path $PSScriptRoot 'diagramforge-pin.json'
$pin = Get-Content -LiteralPath $pinPath -Raw | ConvertFrom-Json
$submodulePath = [string]$pin.submodulePath
$expected = [string]$pin.revision
if ($expected -notmatch '^[0-9a-f]{40}$') { throw "DiagramForge pin in $pinPath is not a full commit id." }

$gitlinkLine = & git -C $repo ls-files -s -- $submodulePath
if (-not $gitlinkLine) { throw "DiagramForge dependency check failed: the parent repository does not record the submodule '$submodulePath'." }
$gitlink = ($gitlinkLine -split '\s+')[1]
if ($gitlink -ne $expected) {
    throw "DiagramForge dependency check failed: the recorded gitlink $gitlink does not match the pinned revision $expected in eng/diagramforge-pin.json. Do not change the gitlink silently; update the pin deliberately with the reviewed revision."
}

$submodule = Join-Path $repo $submodulePath
if (-not (Test-Path -LiteralPath (Join-Path $submodule '.git'))) {
    throw "DiagramForge dependency check failed: the submodule is not initialized. Run 'git submodule update --init --recursive' (or clone with 'git clone --recurse-submodules'), then retry."
}
$head = (& git -C $submodule rev-parse HEAD).Trim()
if ($head -ne $gitlink) {
    throw "DiagramForge dependency check failed: the submodule is at $head but the parent records $gitlink. Run 'git submodule update --init --recursive' to restore the recorded revision."
}

$status = @(& git -C $submodule status --porcelain --untracked-files=all)
if ($status.Count -gt 0) {
    if ($Strict) {
        throw "DiagramForge dependency check failed: the submodule has modified or untracked files ($($status.Count)). Commit them to the yadg integration branch or discard them before creating a release candidate."
    }
    Write-Warning "DiagramForge has local changes ($($status.Count) path(s)); developer validation continues, but release candidates require a clean submodule."
}

Write-Output "DiagramForge pinned at $gitlink (strict: $($Strict.IsPresent))."
