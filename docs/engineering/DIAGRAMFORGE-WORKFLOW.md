# DiagramForge maintenance workflow

Use this runbook to resume dependency maintenance without prior conversation context. The [active contract](../specs/DIAGRAMFORGE.md) defines supported behavior; [integration research](../research/diagramforge-integration.md) retains the rationale for choosing a fork-backed source submodule instead of self-packaged NuGet. Built-in character-grid diagrams remain a separate engine. There is no automatic upstream adoption.

## Ownership and sources of truth

| Item | Location |
|---|---|
| Upstream | https://github.com/jongalloway/DiagramForge |
| Owner fork / submodule origin | https://github.com/carlrabbit/DiagramForge |
| Long-lived integration branch | `yadg` on the fork |
| Parent path | `third-party/DiagramForge` |
| Exact revision | Parent gitlink (mode 160000) and `eng/diagramforge-pin.json` |
| Build boundary | `src/Yadg.Core/Yadg.Core.csproj` ProjectReference to the fork's `src/DiagramForge/DiagramForge.csproj` |
| Adapter boundary | `DiagramForgeAdapter`, `DiagramForgeThemeConfiguration`, `DiagramForgeSvgValidator`, existing DOCX/PPTX SVG embedding |
| Package boundary | `eng/pack.ps1`, bundled DiagramForge.dll and MIT notice |

A branch name is not a pin. The fork can advance without changing a checked-out YADG version. Keep earlier published pins reachable from the integration history; never rebase or force-push `yadg`. Do not vendor the fork or create a separate dependency package for routine updates.

## 1. Fresh checkout and preflight

Use Git and the normal YADG Windows/.NET toolchain. A GitHub ZIP does not contain submodule contents.

```powershell
git clone --recurse-submodules https://github.com/carlrabbit/yadg
cd yadg
# For an existing checkout, after ensuring local work is saved:
git submodule update --init --recursive
$sub = 'third-party/DiagramForge'
$pinFile = 'eng/diagramforge-pin.json'
$old = (Get-Content $pinFile -Raw | ConvertFrom-Json).revision
git status --short
git -C $sub status --short
git -C $sub remote -v
git -C $sub fetch origin
git -C $sub rev-parse HEAD
git -C $sub merge-base --is-ancestor $old origin/yadg
./eng/check-diagramforge.ps1 -Strict
```

Check exit status of each Git command, particularly the ancestry check (0 means reachable); stop on failure. Start with a clean parent and submodule, normally detached at the exact pin. Verify origin is the owner fork and ensure authorized write access if needed. Do not use `git submodule update --remote`. Create a fresh parent change branch from the intended baseline, e.g. `git switch -c update/diagramforge-topic` (use an unused name).

Planner: identify the old pin, fork tip, intended upstream revision or local fix and why it is needed. Inspect actual upstream changes; do not assume the latest version or that old layout limitations still apply.

## 2. Choose a candidate

### A. Local engine fix

Start from the exact pinned revision on an unused branch:

```powershell
git -C $sub switch -c fix/yadg-diagramforge $old
```

Edit inside the submodule and run relevant native DiagramForge tests. Before committing, the parent pin still matches HEAD and `./eng/validate.ps1` accepts a dirty submodule. Stage all intended source/test files, including new files (replace placeholders):

```powershell
git -C $sub status --short
git -C $sub add -- <changed-file-paths>
git -C $sub diff --cached
git -C $sub commit -m "fix: describe the change"
```

If `origin/yadg` has advanced beyond the starting pin, merge that history into the candidate before final validation. Review the additional changes, not just the local fix.

### B. Incorporate upstream developments

Verify or add the upstream remote (only add if absent):

```powershell
git -C $sub remote -v
git -C $sub remote add upstream https://github.com/jongalloway/DiagramForge.git
git -C $sub fetch upstream --tags
git -C $sub fetch origin
git -C $sub switch -c update/yadg-diagramforge origin/yadg
```

Select a specific full upstream commit SHA after reviewing changes from the current YADG pin and fork integration history. Inspect API, native syntax/themes, SVG features, build/dependency/license changes and relevant fixes.

```powershell
$upstreamRevision = '<reviewed-upstream-commit-sha>'
git -C $sub show --stat $upstreamRevision
git -C $sub log --oneline origin/yadg..$upstreamRevision
git -C $sub merge $upstreamRevision
```

Resolve conflicts deliberately, retaining necessary fork fixes; use an ordinary merge (fast-forward when possible), not a reset. If needed, make YADG adapter/validator compatibility changes on the parent change branch. Do not introduce another diagram engine or packaging layer.

### C. Adopt an existing fork commit

Select an explicit full SHA on `origin/yadg`, inspect its diff from the current pin and check out that commit:

```powershell
git -C $sub fetch origin
$candidate = '<reviewed-fork-commit-sha>'
git -C $sub merge-base --is-ancestor $candidate origin/yadg
# Require exit 0 before continuing.
git -C $sub switch --detach $candidate
```

No fork push is required if the selected commit is already reachable.

## 3. Align the parent candidate BEFORE validation

For all scenarios the final submodule HEAD is the candidate. Verify it is clean. The canonical checker compares the **parent index** gitlink, pin JSON and submodule HEAD: once HEAD changes it rejects even developer validation until all three agree. Do not bypass it. From the parent root:

```powershell
$candidate = (git -C $sub rev-parse HEAD).Trim()
$pin = Get-Content $pinFile -Raw | ConvertFrom-Json
$pin.revision = $candidate
$pin | ConvertTo-Json | Set-Content -LiteralPath $pinFile -Encoding utf8
git add -- $sub $pinFile
git diff --cached --submodule=log
./eng/check-diagramforge.ps1 -Strict
```

Keep these staged together; this is not yet a parent commit or publication. Review old/new full SHAs and confirm only intended metadata changed. Run relevant native tests (inspect the current fork's test projects and README; initially `tests/DiagramForge.Tests` is the unit suite), followed by:

```powershell
./eng/validate.ps1
./eng/pack.ps1
```

The pack script requires a clean exact submodule and checks the bundled DLL, license and absence of a separate DiagramForge package dependency. Install from the local candidate package into a disposable tool path; check version/help and author one representative DOCX and PPTX with a native diagram, verifying actual SVG parts and placement. Reuse existing fixture/template patterns. Do not publish.

**Validation strategy:** test changed contracts compositionally (M0021 A3/A4). Test native source-to-SVG behavior in the fork/adapter, native themes/diagnostics and passive SVG validation in YADG, and the handoff to existing SVG embedding. Use normal regressions to protect captions/references, box diagrams, image layout and unrelated workflows. Repeat native Office consumption only for materially changed/new SVG features or demonstrated compatibility issues; reuse valid prior evidence otherwise. No mandatory full diagram-family × Office × template-origin matrix, new caption prototype or automatic human gate just because the pin changed. Release-readiness has its own acceptance requirements. Record actual results, unresolved limitations and changed syntax/theme behavior. Return material changes to licensing/dependencies/public semantics to planning.

## 4. Publish the fork first, then the parent

For A/B, confirm the tested candidate includes the current `origin/yadg` history before pushing:

```powershell
git -C $sub fetch origin
git -C $sub merge-base --is-ancestor origin/yadg $candidate
# Require exit 0. If the branch moved, merge and repeat affected validation.
git -C $sub push origin HEAD:yadg
git -C $sub fetch origin
git -C $sub merge-base --is-ancestor $candidate origin/yadg
# Require exit 0 for all three scenarios (C needs no push).
```

Alternatively use a reviewed fork PR targeting `yadg` if branch policy requires it. Confirm the exact tested commit remains reachable; if the merge creates a different selected commit, align and validate that final pin. Never force-push. Only after the fork commit is reachable, stage intended parent compatibility/docs changes, verify the strict pin again and commit gitlink + JSON together:

```powershell
git diff --cached --submodule=log
./eng/check-diagramforge.ps1 -Strict
git commit -m "Update pinned DiagramForge revision"
git push --recurse-submodules=check -u origin HEAD
```

Open the normal parent PR. Describe old/new pin, upstream revision and fork fixes, reason for update, compatibility impact and actual checks. Update user-facing native reference/limitations if needed; retain historical research and milestone records as historical rather than pretending they describe the new pin. No separate dependency NuGet, new feed or release publication is needed.

## 5. Restore and rollback

Before abandoning a candidate, preserve local changes/commits on a branch; do not reset/clean unrelated work. If the update is not committed in the parent, restore only the candidate gitlink and JSON to the intended parent HEAD, then restore the recorded submodule checkout:

```powershell
git restore --source=HEAD --staged --worktree -- $pinFile
git restore --source=HEAD --staged -- $sub
git submodule update --init --recursive -- $sub
./eng/check-diagramforge.ps1 -Strict
```

If already committed, make a reviewed parent revert or explicit rollback to a prior reachable revision, reverting dependent parent compatibility changes as appropriate. Revalidate the restored pin. Do not roll back the fork's published history; its newer commits can remain available. No update occurs at runtime. Offline builds require the exact submodule tree and ordinary SDK restore cache ahead of time.

## Planner pickup

For a new update, start with this runbook, the [active specification](../specs/DIAGRAMFORGE.md), [engineering authority](../ENGINEERING.md), the actual pin and [research rationale](../research/diagramforge-integration.md). Check current fork/upstream commit history and the native README at the candidate revision. Scope only the necessary update, compatibility changes and changed-contract checks. M0021 is completed historical evidence, not an instruction to repeat its former validation matrix.
