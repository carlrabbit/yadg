# YADG example assets

This directory holds the source assets for `yadg init --example`, introduced by M0022 and extended with authored native-graphics examples in M0024 A3. The current example sources demonstrate the added graphics; the M0022 proofs and derived templates remain the unchanged template-design baseline.

| Path | Role | Packaged |
|---|---|---|
| `workspace/` | Complete example workspace: `YADG.md`, chapters, slides, images, themes and the derived `YadgTemplates/` (DOCX and PPTX). Its exact bytes are embedded in the CLI package through `src/Yadg.Cli/Yadg.Cli.csproj`. | Yes, embedded |
| `proofs/` | Finished, independently created Word and PowerPoint proofs (`report.docx`, `overview.pptx`), with `proofs/provenance/provenance.json`. Source of visual and semantic truth for the templates. | No |
| `INVENTORY.md` | Capability and diagram-family inventory with the location where each capability is demonstrated, or the reason it is excluded (AC-04 and AC-05). | No |

Development-time generator: `tools/Yadg.ExampleGenerator/` (AC-08). It is not referenced by the product build, by `eng/pack.ps1` or by `yadg init`. Normal build, pack and init need neither Word nor PowerPoint.

The generator's fixed recipes enumerate only the figures requested for the independent M0022 proofs. They are not a recipe for all current example sources. The M0024 atlas graphic is authored in the workspace source and does not require regenerating a proof, rederiving a template or extending the generator.

## Provenance

`proofs/provenance/provenance.json` records the following for the committed proofs and derived templates:

- origin applications: Microsoft Word 16.0 and PowerPoint 16.0 (desktop, COM), created by the generator;
- `templateRederivation`: the M0022 correction that re-derived `overview.pptx` from the unchanged proof, with the previous and new template hashes and the reason (image region autosize);
- repository revision used for proof creation: `477739bda5f8375d94bad4a07dbca4ece713380a`;
- DiagramForge pin: `cbb84ee62df8c9680a6d1b597d388b18c7b6e862`;
- .NET SDK: 10.0.403;
- SHA-256 of each proof and of each derived template;
- the derivation method, and the statement that the proofs are not modified after derivation.

The proofs and templates are synthetic and redistribution-safe. They contain no confidential or corporate material.

To check integrity, compare the SHA-256 of each file with the provenance entry:

```powershell
Get-FileHash -Algorithm SHA256 examples/showcase/proofs/report.docx, examples/showcase/proofs/overview.pptx, examples/showcase/workspace/YadgTemplates/report.docx, examples/showcase/workspace/YadgTemplates/overview.pptx
```

## Regenerate in staging

The generator runs only on an interactive Windows user session with desktop Microsoft Word and PowerPoint installed and activated, and with the DiagramForge submodule initialized at the pin (`git submodule update --init --recursive`). It writes only to a fresh output directory that does not exist yet.

Build the generator first:

```powershell
dotnet build tools/Yadg.ExampleGenerator/Yadg.ExampleGenerator.csproj --configuration Release
```

Then run it with absolute paths. The staging directory must not exist:

```powershell
dotnet tools/Yadg.ExampleGenerator/bin/Release/net10.0-windows/Yadg.ExampleGenerator.dll --repository-root C:\path\to\checkout --output C:\path\to\fresh-staging
```

The staging directory contains:

- `proofs/` and `provenance/`: the new proofs and their hashes;
- `workspace/`: the staged example sources and derived templates;
- `review/figures/`: every DiagramForge and text-grid figure as SVG, with `manifest.tsv` recording the status of each;
- `review/powerpoint/`: slide PNG previews, and `review/word-proof.pdf`.

The generator stops with a diagnostic when a figure or an Office step fails. The staging directory is then evidence and should be kept, not reused.

Office ownership: the generator refuses to start an automation step while a PowerPoint or Word process is already running, so it never reuses or closes a session you have open. It closes only the documents it opened or created, and quits only the application instance it started, and only when no other document is open in that instance. Close Word and PowerPoint before you run it.

To re-derive only the PowerPoint template from the committed proof, without regenerating any proof, pass the committed proof path. The proof's SHA-256 must match `proofs/provenance/provenance.json`, and the derivation writes `provenance/powerpoint-rederivation.json` into the fresh staging directory:

```powershell
dotnet tools/Yadg.ExampleGenerator/bin/Release/net10.0-windows/Yadg.ExampleGenerator.dll --repository-root C:\path\to\checkout --output C:\path\to\fresh-staging --rederive-powerpoint-template C:\path\to\checkout\examples\showcase\proofs\overview.pptx
```

Every image region of the derived template is verified at its recipe rectangle, with autosize disabled, before the file is saved.

## Promote assets deliberately

Promotion is a manual, reviewed step. The generator never writes into this repository.

1. Review the staging output against the committed proofs. Compare the rendered previews, the figure manifest and the staged `workspace/` with `workspace/`. Text content of the derived templates should match; bytes can differ because Office stores metadata on each save.
2. Keep the committed proofs unless the proof itself is intentionally replaced. A replaced proof needs a new provenance entry, new hashes and a reviewed visual comparison.
3. Copy the reviewed files into `proofs/` and `workspace/` together, so that the proof, the derived template and the source stay consistent.
4. Update `proofs/provenance/provenance.json` with the revision, the Office versions, the SHA-256 values and the derivation method.
5. Rebuild the CLI so the embedded bytes are refreshed, then run the canonical validation and the package check described in `docs/ENGINEERING.md`.

## Recreate the example from the package

The package carries the reviewed example, so a user does not need this repository:

```powershell
yadg init --example --workspace C:\work\my-example
yadg check --list --workspace C:\work\my-example
yadg check --workspace C:\work\my-example
yadg build --workspace C:\work\my-example
```

Finalizing with `yadg render --renderer word` or `yadg render --renderer libreoffice` still requires Word or LibreOffice respectively.

## Known limitations

- LibreOffice rewrites the REF instruction `\w \h` as `\w \w \h` in the finalized DOCX. The cached values agree with Word, so the cross-reference numbers are correct.
- `yadg render --renderer word` writes no PDF. The Word PDF in review evidence is exported separately through Word.
- An explicit Windows `soffice.exe` is resolved to its sibling `soffice.com` (issue 33), which is used for the version probe and the render. The probe is bounded and reports `YADG-RENDER-017` instead of waiting indefinitely.
- Dark-theme diagrams are intended for suitable diagrams on a dark canvas. Not every family was checked on a dark background (see `INVENTORY.md`).
- The example is not a visual approval. Rendered output needs planner review before it is accepted.
