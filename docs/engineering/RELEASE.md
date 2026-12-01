# Release and Packaging Engineering

## Status

Authoritative for YADG 1.2 release engineering. M0015 was replanned after M0021 on 2026-11-30.

Historical release milestones remain historical evidence; this document describes the current release target and reusable packaging contract.

## Current release target

```text
YADG 1.2.0
```

[M0015](../milestones/M0015-v1.2-release-readiness.md) governs qualification of the merged 1.2 product. Its pre-M0021 contract is historical. Qualification and owner approval precede separately authorized publication; no validated release candidate or publication is claimed by this plan.

## Distribution

```text
Package ID:        Yadg
Package type:      .NET tool
Command:           yadg
Target framework:  net10.0
Platform target:   x64
Version:           1.2.0
```

The package is framework-dependent.

Only the CLI project is packable.

## Platform policy

The package intentionally uses:

```text
net10.0
```

rather than `net10.0-windows`.

The authoritative supported/validated full-product locus remains Windows x64.

The portable TFM does not imply that every renderer is supported on every .NET 10 platform.

Office-independent CLI/authoring code must not become compile-time Windows-only solely because the product includes a Microsoft Word renderer.

### Microsoft Word runtime boundary

Word finalization is Windows-only.

A Word render request on a non-Windows runtime must fail through a normal actionable YADG diagnostic before calling Windows-only APIs such as:

- `Thread.SetApartmentState`;
- COM activation;
- Word object-model automation.

Do not rely on an uncaught `PlatformNotSupportedException` as the platform contract.

YOLO may attempt the alternate renderer after the normal Word platform failure according to the existing resilience specification.

M0015 does not certify full non-Windows product support.

## Central version authority

Use the central MSBuild product version:

```text
VersionPrefix = 1.2.0
VersionSuffix = empty
```

The following must agree:

- package version;
- packed nuspec;
- installed `yadg --version`;
- README release version;
- Tier-4 evidence;
- release review evidence.

Release scripts should derive the current version from central authority instead of duplicating literal version strings where practical.

## Microsoft Word binding

YADG uses built-in .NET/Windows late-bound COM:

```text
Type.GetTypeFromProgID("Word.Application")
-> Activator.CreateInstance
-> late-bound Word object model
```

Do not use:

- Office `COMReference`;
- `ResolveComReference`;
- `tlbimp`;
- `Microsoft.Office.Interop.Word` / `Microsoft.Office.Core` NuGet packages;
- generated Office interop wrappers;
- handwritten/source-generated Office COM interfaces.

The package contains no Microsoft Office binary or generated wrapper.

Microsoft Word is a separately licensed external runtime prerequisite.

## Word runtime behavior

Preserve:

- interactive logged-on Windows user session;
- installed/activated/COM-registered desktop Word;
- STA execution on Windows;
- YADG-owned Word instance;
- non-visible automation/alert suppression;
- macro suppression where practical;
- bounded timeout behavior;
- field/index/pagination finalization;
- finalized DOCX output;
- clean close/quit best effort;
- actionable diagnostics;
- no unattended service/server automation claim.

## SDK selection

The owner-approved repository root `global.json` selects a stable .NET 10 SDK (`10.0.400` as the minimum feature band, `latestFeature` roll-forward, prereleases disallowed). This applies to SDK commands resolved under the root configuration, including repository-root release commands and child SDK commands whose working directories inherit it. Verify with `dotnet --version` from the repository root and from `eng/`. SDK resolution depends on the working directory and nearest applicable `global.json`; the DiagramForge submodule at the M0015 A1 pin has its own policy (`10.0.100`, `latestFeature`, `allowPrerelease: true`), not the same stable-band policy. When running native fork tests directly, confirm the selected SDK separately and record any difference. Release evidence records the actual SDK version and selected runtime from an apphost trace of the installed shim (`COREHOST_TRACE`). A1 used SDK 10.0.403 and runtime 10.0.14. This is a developer SDK requirement, not an additional SDK requirement for running the installed framework-dependent tool.

## Build and pack

Canonical release construction:

```powershell
./eng/pack.ps1
```

Equivalent underlying shape:

```powershell
dotnet restore Yadg.slnx
dotnet build Yadg.slnx --configuration Release
dotnet pack src/Yadg.Cli/Yadg.Cli.csproj --configuration Release --no-build --output <path>
```

Default package output:

```text
artifacts/package/Yadg.1.2.0.nupkg
```

`eng/pack.ps1` must:

1. read/validate the central product version;
2. remove stale package outputs that would make selection ambiguous;
3. restore/build through ordinary .NET SDK tooling;
4. pack only the CLI project;
5. produce exactly one current `Yadg.<version>.nupkg`.

Do not reintroduce custom package rewriting or Office type-library generation.

## Required package metadata

```text
PackageId                Yadg
PackAsTool               true
ToolCommandName          yadg
Authors                  carlrabbit
RepositoryType           git
RepositoryUrl            https://github.com/carlrabbit/yadg
PackageProjectUrl        https://github.com/carlrabbit/yadg
PackageReadmeFile        README.md
PackageLicenseExpression MIT
```

README/license wording must not imply Microsoft Word, LibreOffice, or other third-party components are relicensed under MIT. Packaged DiagramForge (MIT) is bundled with its notice under THIRD-PARTY-NOTICES/DiagramForge/.

## Package-content validation

Inspect the `.nupkg`.

Require:

- DotnetTool package type;
- current ID/version;
- packaged `README.md`;
- packaged `LICENSE`;
- expected YADG assemblies/runtime content.

Reject:

- Office interop/generated wrappers;
- tests/fixtures;
- `.review`/`.execution`;
- release/test evidence;
- `.git`;
- repository `bin`/`obj`;
- obvious secrets/credentials;
- unrelated build output.

## NuGet push tooling

Retain:

```powershell
./eng/publish-nuget.ps1 -Source <source>
./eng/publish-nuget.ps1 -Source <source> -PackagePath <path>
```

`-Source` is mandatory.

There is no implicit NuGet.org source.

No credential is committed.

`NUGET_API_KEY` may be supplied from the environment when the selected source requires it.

Before push, inspect the nuspec and require the expected package ID/current central version.

M0015 validates this script only against a local/non-external NuGet destination.

## Tier 2

Canonical repository validation:

```powershell
./eng/validate.ps1
```

This remains the ordinary source-tree validation layer.

## Tier 3

Use M0015's representative actual installed-candidate Word/Writer and PowerPoint/Impress consumer scenarios, with relevant prior feature-origin evidence reused. The historical M0014-only Tier 3 check is not a standalone fresh release gate.

Required locus:

```text
Windows x64
interactive user session
Microsoft Word installed/activated/COM-registered
LibreOffice Writer and Impress installed
Microsoft PowerPoint installed/activated
```

Record current candidate native consumption observations and runtime versions. Reuse earlier origin-specific evidence only when materially applicable, with its actual revision and scope. No exhaustive repeated feature matrix.

## Tier 4 — packaged consumer validation

M0015 implements the reusable consumer smoke command `eng/test-m0015-tier4.ps1`. It accepts the already packed exact candidate, installs that package into an isolated tool directory with a disposable NuGet config whose only source is the candidate directory, and drives the installed shim. It never builds or repacks.

Run it after `./eng/pack.ps1` on Windows x64 in an interactive session with activated desktop Word and PowerPoint, and LibreOffice Writer and Impress:

```powershell
./eng/test-m0015-tier4.ps1 -PackagePath artifacts/package/Yadg.1.2.0.nupkg
```

Optional `-EvidenceRoot` (default `artifacts/release/evidence/M0015`) and `-LibreOfficePath` (default `C:\Program Files\LibreOffice\program\soffice.com`; use the console launcher, not `soffice.exe`) select locations. Each run writes `run-<timestamp>/` with sanitized command `logs/`, `outputs/` (finalized and authored artifacts), `observations/` (PowerPoint/Impress slide images) and `release-evidence.json`. The sample inputs are `tests/release/m0015-consumer/workspace/`; the script copies the committed template fixtures `tests/fixtures/m0021/word-origin-captioned.docx` and `tests/fixtures/m0018/powerpoint-origin.pptx` into a disposable workspace. `eng/export-pdf-page.ps1` rasterizes one Impress PDF page with Windows PowerShell 5.1 for inspection. The earlier M0014–M0021 origin-specific Tier 3 scripts are historical evidence; this smoke does not re-run their matrices.

The active M0015 acceptance contract defines the representative startup, init, mixed DOCX/PPTX and direct/selected authoring, both built-in diagram engines, real supported Office consumption, renderer/publish lifecycle, CLI success/failure and local-only push checks. Run ordinary regressions once; do not requalify each historical feature through every consumer. M0021 A4's accepted actual-signal-delivery uncertainty remains recorded; no signal harness is required. After implementation document the actual runnable command here.

## Help release surface

Validate actual installed help:

```text
yadg --help
yadg init --help
yadg check --help
yadg inspect --help
yadg inspect styles --help
yadg inspect template --help
yadg build --help
yadg render --help
yadg publish --help
yadg document --help
yadg presentation --help
yadg debug cancellation --help
```

Help must accurately communicate:

- workspace defaults;
- `check --list`;
- `--yolo` scope;
- renderer IDs/default;
- LibreOffice `--renderer-path`;
- publication destination option;
- inspection commands.

README/examples must agree with actual help.

## Documentation release surface

Current user guides and active specs supply the intended documentation content; M0015 consolidates [Unreleased] release notes and verifies the relevant guidance against the exact release candidate.

Release implementation verifies rather than rewrites it.

Verify:

- command examples execute/parse;
- YAML examples match schema;
- Markdown examples match grammar;
- template examples match tag/front-matter/prototype contracts;
- version/platform/runtime statements are accurate;
- YOLO behavior/examples match implementation.

Only narrow factual corrections discovered by validation are allowed without returning to planning.

## Changelog

Before external publication, keep the prepared 1.2 content under:

```text
## [Unreleased]
```

Do not fabricate a release date.

An explicitly authorized publication operation later converts it to:

```text
## 1.2.0 — <actual release date>
```

## Release evidence

Write ignored evidence under:

```text
artifacts/release/evidence/M0015/
```

Record the full clean candidate revision, package ID/version/SHA256, DiagramForge pin, package inspection and isolated install, actual checks/results and host/runtime versions, representative native outputs and input identities, applicable reused evidence and remaining limitations, and external publication = none. One concise evidence summary is sufficient; do not require new receipt registries. Copy the exact package, representative native files, actual inputs and review instructions to the owner-designated Transfer directory as specified by M0015; verify copied bytes, keep local original, and record the folder and package hash. No Google conversion or public sharing.

## Human release review

M0015 owns HR-M0015-01, required owner acceptance of the exact package, review artifacts and release documentation. For the replanned M0015 use the owner's explicit PR decision (or provenance-recorded owner decision) referencing the candidate revision, package SHA256 and Transfer snapshot. This supersedes the obsolete M0015-only review-script path that requires a fresh M0014 receipt. Do not fabricate a receipt or change other milestone review tooling. No waiver. Stop at AWAITING HUMAN REVIEW if only approval remains. Record the actual decision in the completion note; no approval of a different package is implied. Preserve approved package bytes; a closeout-only commit does not require repacking if release inputs are unchanged.

## External publication

Excluded from M0015:

- NuGet.org push;
- GitHub Release;
- Git tag;
- publication workflow changes.

A later explicitly authorized release operation consumes the validated candidate.
