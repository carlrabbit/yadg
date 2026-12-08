# Release and Packaging Engineering

## Status

Authoritative for YADG 1.3 release engineering. M0025 supersedes M0015 for the integrated candidate after M0022/M0024; the earlier exact-package approval remains historical.

Historical release milestones remain historical evidence; this document describes the current release target and reusable packaging contract.

## Current release target

```text
YADG 1.3.0
```

[M0025](../milestones/M0025-v1.3-integrated-release-readiness.md) governs the new integrated candidate. [M0015](../milestones/M0015-v1.2-release-readiness.md) approved an earlier 1.2.0 candidate. The owner and A1 feed query confirm 1.2.0 is released; its published package identity/date are not established by that query. Do not publish it as the current candidate. Qualification and exact-package owner approval precede separately authorized publication.

## Distribution

```text
Package ID:        Yadg
Package type:      .NET tool
Command:           yadg
Target framework:  net10.0
Platform target:   x64
Version:           1.3.0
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
VersionPrefix = 1.3.0
VersionSuffix = empty
```

M0025 A2 selects 1.3.0 after the workstation confirmed the published 1.2.0 version. Confirm the new target is absent in the authoritative feed before qualification; do not overwrite or independently choose another version.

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
artifacts/package/Yadg.1.3.0.nupkg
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

README/license wording must not imply Microsoft Word, LibreOffice, or other third-party components are relicensed under MIT. Packaged DiagramForge (MIT), Heroicons (MIT) and Liberation Fonts derived metrics (OFL-1.1) retain their original notices under THIRD-PARTY-NOTICES/DiagramForge/, THIRD-PARTY-NOTICES/Heroicons/ and THIRD-PARTY-NOTICES/LiberationFonts/. No font binaries are distributed.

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

Use M0025's actual installed-candidate example workspace for one representative Word/Writer and PowerPoint/Impress consumer pass, with relevant prior feature-origin evidence reused. The historical M0014-only Tier 3 check is not a standalone fresh release gate.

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

M0025 adapts the existing M0015 exact-package consumer smoke, using the current installed example as real Office target and retaining representative CLI/direct/selected, lifecycle and failure checks from the compact fixture. The ready M0025 milestone defines the binding scope and target loci; the former M0015 matrix is historical. Run canonical validation once and pack once from the clean final candidate. The smoke installs the exact package from a disposable local-only feed into an isolated tool path, verifies runtime bytes and uses the absolute installed shim, never builds/repacks. The planned canonical consumer command after M0025 adaptation:

```powershell
./eng/test-release-tier4.ps1 -PackagePath artifacts/package/Yadg.1.3.0.nupkg
```

Optional -EvidenceRoot (default artifacts/release/evidence/M0025) and -LibreOfficePath (default C:\Program Files\LibreOffice\program\soffice.com) remain. M0025 renames/adapts the historical eng/test-m0015-tier4.ps1 implementation as eng/test-release-tier4.ps1. Current exact-candidate checks include all three SVG producers, graphics preview, both init forms, actual embedded showcase DOCX/PPTX, real Word/Writer/PowerPoint/Impress, package resources/notices and local-only push. No repeat historical matrices. Record actual SDK/runtime and consumer versions.

## Help and documentation release surface

Installed help and version must agree with the maintained user guides, including graphics preview options, init --example, workspace/direct configuration, renderer defaults and explicit publish options. M0025 A1 supplies the planner-authored documentation synchronization before packaging; verify the supplied complete graphics examples, links and actual extracted example against the exact installed candidate. The implementer may correct narrowly established factual errors but does not compose or redesign public prose. Respect strict/YOLO and warning/failure semantics. If material product behavior contradicts the contract, return a focused correction decision to planning. No unrelated documentation cleanup.

## Changelog

The M0025 candidate was kept under the prepared heading until its separately authorized publication:

```text
## [Unreleased]
```

The published changelog entry uses the actual date:

```text
## 1.3.0 — 2026-12-08
```

## 1.3.0 NuGet.org publication record

NuGet.org accepted the owner-approved Yadg 1.3.0 package on 2026-12-08 at 08:15:23 UTC. The public package page is [Yadg 1.3.0](https://www.nuget.org/packages/Yadg/1.3.0); the v3 flat-container package is `https://api.nuget.org/v3-flatcontainer/yadg/1.3.0/yadg.1.3.0.nupkg`.

The submitted package was 3,160,084 bytes with SHA-256 `0F0258442C6D4780BB29E634204F712D0624AFF92D2F6BD2DBBDC0392EF570CC`, built from source revision `28849a25ee80a70deb3d8ab40cf1c1ccdc07ba25`. NuGet.org serves a repository-signed archive (3,173,173 bytes; SHA-256 `48E1B72DC03488C919CC1E85648A1881E6F62D859E46B933A33A623E0505C93E`); its 12,985-byte `.signature.p7s` is additional, and all other 45 archive entries match the approved package byte-for-byte. The feed index and package page were verified, and a fresh isolated tool installation using a NuGet.org-only source succeeded with `yadg --version` reporting `1.3.0`. No package was rebuilt or repacked for publication.

## Release evidence

Write ignored evidence under:

```text
artifacts/release/evidence/M0025/
```

Record the full clean candidate revision, package ID/version/SHA256, DiagramForge pin, package inspection and isolated install, actual checks/results and host/runtime versions, representative native outputs and input identities, applicable reused evidence and remaining limitations, and publication status at the time of qualification. The separately authorized publication event is recorded below. One concise evidence summary is sufficient; do not require new receipt registries. Copy the exact package, representative native files, actual inputs and review instructions to the owner-designated Transfer directory as specified by M0025; verify copied bytes, keep local original, and record the folder and package hash. No Google conversion or public sharing.

## Human release review

M0025 owns HR-M0025-01: explicit owner acceptance of the exact package SHA256, candidate revision, review snapshot and release documentation. Earlier M0015 approval does not qualify the integrated candidate. Record the actual owner decision in the milestone completion note; no waiver, fabricated receipt or approval of different bytes. Stop at AWAITING HUMAN REVIEW if only approval remains. Preserve approved package bytes; closeout-only commits do not require repacking if release inputs are unchanged.

## External publication

Excluded from M0025:

- NuGet.org push;
- GitHub Release;
- Git tag;
- publication workflow changes.

M0025 qualification did not authorize external publication. A separate owner authorization later consumed the validated candidate on 2026-12-08; see the publication record above. No GitHub Release or Git tag was created.
