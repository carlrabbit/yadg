# Rendering Specification

> **Current YADG 2.0 contract:** Rendering is a document-domain downstream operation over declared DOCX artifacts. Selection and output ownership follow the [M0029 domain and CLI contract](M0029-DOMAIN-CLI-V2.md).

## Status

Authoritative for the common renderer/finalizer boundary after the M0012 correction.

Renderer-specific authority:

- Microsoft Word: `docs/specs/WORD-RENDERER.md`
- LibreOffice: retained renderer behavior below.

## Boundary

```text
YadgTemplates + Markdown
        |
        | yadg build
        v
YadgPreWords/*.docx
        |
        | yadg render
        v
renderer-specific finalized artifacts
```

`render` never parses Markdown, resolves authoring tags, or implicitly invokes `build`.

## CLI

```text
yadg render [--workspace <path>] [--renderer <id>] [--renderer-path <path>] [--yolo] [--verbose]
```

Supported IDs:

```text
libreoffice
word
```

Default remains `libreoffice`.

`--renderer-path` applies only to LibreOffice and is invalid for Word.

`--verbose` is invocation-local renderer diagnostics written to stderr. With LibreOffice it reports phase progress and elapsed timings, including current/last phase and input identity when the bounded UNO operation times out. It does not create persistent logs or change the timeout policy. Without `--verbose`, successful render output remains unchanged.

## Common input

Renderers process top-level:

```text
YadgPreWords/*.docx
```

only and do not recurse.

At least one authored DOCX is required.

Renderers never modify PreWords.

## Generated output ownership

The finalized workspace directories are YADG-owned generated artifact sets.

### Actual LibreOffice renderer

A successful invocation produces the complete current set:

```text
YadgWords/<current-preword-name>.docx
YadgPdfs/<current-preword-name>.pdf
```

for every current top-level PreWord.

No stale finalized DOCX/PDF from an earlier render remains after successful completion.

#### LibreOffice executable selection and version probe

On Windows, an explicit `--renderer-path` naming `soffice.exe` resolves to the `soffice.com` console launcher in the same installation directory when that sibling exists. The same preference applies to a `soffice.exe` discovered on `PATH`. The sibling is used for the version probe and the isolated Office start, and the bundled Python is resolved relative to it. The requested path must exist (`YADG-RENDER-004` otherwise); no other installation is searched to replace it. Direct `soffice.com`, custom launcher names, a `soffice.exe` without a sibling, and non-Windows hosts keep the requested path. `--verbose` names the executable actually selected, and the render result reports it.

The version probe is bounded. Process exit and both redirected output streams together have a 10-second deadline, followed by at most about one second of cleanup. On deadline YADG reports `YADG-RENDER-017` and produces no output. It terminates only the probe's own process tree, never attaches to or terminates other Office instances, and cannot guarantee cleanup of a descendant it cannot safely identify. Other probe failures report `YADG-RENDER-018`. Documented invocations should prefer `soffice.com` on Windows.

### Actual Microsoft Word renderer

A successful invocation produces the complete current set:

```text
YadgWords/<current-preword-name>.docx
```

for every current top-level PreWord.

Because Word does not produce PDF, a successful Word render leaves no stale YADG-generated PDF from a previous LibreOffice render in `YadgPdfs`.

### Renderer fallback

When YOLO falls back to the alternate renderer, output ownership follows the **actual** renderer, not the requested renderer.

## Result-set commit

The renderer may stage individual document processing however it chooses, but successful workspace commit is a complete result-set replacement.

The required invariant is:

```text
success
=> generated finalized directories reflect this invocation only
```

Do not preserve unrelated/stale files inside YADG-generated artifact directories.

Do not delete the prior committed result set merely because a new renderer attempt has begun.

A failed renderer attempt does not claim a new finalized set.

Preserving the previous committed result set after failure is preferred and is required for the staged YOLO fallback path.

## Common finalization goal

A successful renderer establishes current observable values for supported Word-native structures:

- sequence fields;
- semantic references;
- section-number references;
- template-owned indexes where supported;
- pagination-dependent state required for displayed results.

Exact APIs differ by renderer.

## LibreOffice retained behavior

LibreOffice retains:

- isolated temporary user profile;
- local UNO/API connection;
- no attachment to unrelated running instance;
- field/index refresh;
- finalized DOCX save;
- PDF export;
- bounded startup/operation;
- concrete runtime/OS provenance;
- real-runtime validation.

Lifecycle of one isolated LibreOffice invocation (M0022 correction): after the last document, and on failure or cancellation, YADG asks that invocation's own isolated UNO Desktop to terminate through a bounded sidecar request. It then waits for the owned launcher up to a bounded interval, and kills the launcher tree if it is still alive. It next sweeps for processes whose command line carries this session's unique identity (the per-render session id in the isolated profile path). A process is owned only when its executable lives in the known LibreOffice program directory that started the invocation and its command line carries this invocation's profile argument and unique session folder. The sweep never terminates processes by executable name, never terminates a process whose start time differs from the one observed by the query (a reused process id), and never touches other Office instances or user sessions. The owned-process query must exit with code 0 and complete its output contract; a failed, timed-out or malformed query is reported as `YADG-RENDER-019` at each pass and is never read as an empty set. Both redirected output streams are drained within a bounded interval and closed if a surviving holder keeps them open. The output commit happens only after this stop is verified. If owned cleanup cannot be verified, the render reports `YADG-RENDER-019`, commits no outputs, and does not claim success. The orphan sweep is Windows-only and is not run on other hosts. There the launcher is still asked to terminate, and its exit and the redirected pipes are still verified, but descendants that outlive the launcher are not detected, and the render does not claim they are gone. Profile and staging cleanup is attempted after the stop, even on failure.

## Microsoft Word specialization

Governed by `docs/specs/WORD-RENDERER.md`.

The authoritative Word locus is an interactive Windows user session with desktop Word installed.

## Failure semantics

Each renderer preflights its required runtime before committing a new finalized result set.

Runtime/open/refresh/save/export failures produce actionable diagnostics and non-zero status.

Temporary/incomplete outputs are not successful outputs.

## Explicit renderer fallback under YOLO

Strict `render` uses only the requested renderer.

`render --yolo` may try the other supported renderer after the requested renderer fails.

Each attempt operates on staged copies of the authored input; failed attempt outputs are discarded before fallback.

If both fail, render fails and authored intermediates remain intermediates.

Successful fallback reports explicitly:

```text
requested renderer
actual renderer
actual runtime version
YOLO fallback = yes
```

The actual renderer identity is carried explicitly in renderer/result state and is not inferred from nullable executable/path fields.

One renderer substitution is one logical degradation event; primary diagnostics may be attached as details.

## Publication boundary

Rendering creates finalized workspace artifacts.

Publishing is separate and governed by `PUBLISHING.md`.

No renderer implicitly publishes.

## Validation additions

Prove at minimum:

1. render A+B, reduce PreWords to A, render again -> Words contains only A;
2. LibreOffice A+B then A -> both Words and PDFs contain only A;
3. LibreOffice success followed by Word success -> stale PDFs are absent;
4. YOLO fallback commits exactly the actual renderer's result set;
5. failed primary+fallback does not delete the previously committed finalized result set merely because a new attempt started.

## Human-visible correctness

Automated integration validates structural/observable behavior.

Milestone-scoped human artifact review applies only when explicitly required by the owning milestone.

## Deferred behavior

The common contract does not define renderer equivalence, generic PDF requirements, remote renderers, publication packages, or automatic renderer installation.

## YADG 2.0 domain migration

M0029 introduces the breaking independent-domain, explicit-artifact and schema-v2 JSON contract. This contract supersedes earlier version-1 YAML, implicit source-discovery, root inspection, and downstream DOCX-only statements in this document. See [M0029 domain and CLI contract](M0029-DOMAIN-CLI-V2.md) and [the manual migration guide](../user/MIGRATING-TO-2.0.md).
