# Troubleshooting

## Start with `check`

Run the domain check relevant to your artifact:

```powershell
yadg document check --workspace . --list
yadg presentation check --workspace . --all
```

These commands validate only the explicitly declared artifacts in the selected domain. Unassigned Markdown is ignored.

Strict errors fail the command. Warnings do not.

Use YOLO only when you deliberately want a best-effort authoring artifact while fixing the strict problem.

## Repair a supported missing template resource

Repair is an explicit, non-destructive operation that adds selected missing native template resources. It writes a new file, never overwrites the input or an existing destination, and does not repair arbitrary corrupt Office packages or redesign existing formatting. Inspect a dry run first, then use the repaired copy as the template after reviewing it. DOCX repairs cover supported style roles and independent native ordered/unordered numbering. PPTX repairs cover selected supported layouts, regions and formatting samples; existing valid resources are preserved. A missing layout can be constructed with `--layout` alone or with `--component prototype`. `--columns` (1–8) is for construction of a table-bearing layout. Strict authoring still checks the resources actually needed by the content.

```powershell
yadg template repair report.docx --component unordered --dry-run
yadg template repair report.docx --component unordered --output report.repaired.docx
yadg template repair overview.pptx --layout image-text --dry-run
yadg template repair overview.pptx --layout image-text --output overview.repaired.pptx
```

Do not combine `--output` and `--dry-run`. An existing valid no-op copy remains unchanged. Repair can fail on ambiguity or insufficient geometry rather than overwrite existing material.

## Find a Markdown/JSON error

Source diagnostics use workspace-relative paths and one-based line/column when a concrete location is available.

Example shape:

```text
content.md:18:7
```

## Find a Word-side error

DOCX does not have useful source line numbers.

YADG reports human-oriented context where available:

```text
YadgTemplates/report.docx
body > "Risk Model" > paragraph 16
near: "Missing values are treated as..."
```

Use the `near:` text in Word Find.

For deeper inspection:

```powershell
yadg document inspect
```

## Diagnose a render stall

Run render with invocation-local phase timing:

```powershell
yadg render --verbose
```

Verbose diagnostics go to stderr and report renderer phases and elapsed time. LibreOffice also reports UNO connection, document load, field/index updates, saves, export, and cleanup. If the existing 30-second LibreOffice operation bound expires, the diagnostic includes the input document, elapsed time, timeout, and current/last observed phase. Use that phase to locate where the operation stopped progressing before investigating the relevant runtime or document operation.

The trace is only printed for that invocation; YADG does not create a persistent log or increase the timeout automatically. Without `--verbose`, render output is unchanged.

## A style name does not resolve

Run:

```powershell
yadg document inspect
```

Word distinguishes:

- internal style ID;
- primary display name;
- aliases;
- style type;
- visibility;
- numbering relationships.

A style shown in the Word gallery may not exist as a concrete serialized style until it has actually been used/materialized.

YADG strict selector matching is exact:

1. internal ID;
2. primary name;
3. alias.

It is not fuzzy.

## `List style '...' does not resolve to a valid numbering definition`

A paragraph style name does not necessarily imply real list numbering.

Use:

```powershell
yadg document inspect
yadg document inspect
```

Then either:

- choose a concrete bullet/ordered style whose effective numbering is valid; or
- use a real list-item prototype in the template.

Ordered numbering is not restricted to decimal; valid Roman/alphabetic numbering is allowed.

## Use a list prototype instead

Create a real Word bulleted/numbered paragraph containing:

```text
{{item}}
```

inside:

```text
{{yadg:prototype:<id>}}
...
{{/yadg:prototype:<id>}}
```

and bind it as `unorderedListItem` or `orderedListItem`.

This is normally the most reliable way to preserve template-specific list presentation.

## Unsupported thematic break

Strict default:

```text
error
```

To ignore it:

```yaml
markdown:
  thematicBreak: ignore
```

YOLO may also omit the thematic break for that invocation.

## Inline code is unsupported

Choose one policy:

```yaml
markdown:
  codeInline: error
```

```yaml
markdown:
  codeInline: ignore
```

or:

```yaml
markdown:
  codeInline: style
```

`style` requires a configured template character style:

```yaml
styles:
  codeInline: "Code"
```

YOLO can degrade missing inline-code presentation to a related compatible character style or ordinary text.

## Missing value

Strict mode reports an error for an unresolved:

```text
{{value:id}}
```

Check `YADG.md` spelling/value configuration.

YOLO preserves the unresolved token visibly; it does not invent an empty or guessed value.

## Missing semantic reference

For:

```text
[@id]
```

check:

- ID spelling;
- duplicate IDs;
- whether the target is rendered in this template;
- whether required numbering/caption semantics actually exist.

YOLO may preserve an unresolved reference visibly, but duplicate/ambiguous semantic identity remains fatal.

## Missing figure

Check:

- path is relative to the Markdown source;
- file exists/readable;
- PNG/JPEG/SVG format;
- path remains lexically inside the workspace.

Remote/data URI assets are unsupported. For SVG files, also verify UTF-8, passive XML, intrinsic dimensions and workspace-contained source-relative paths; missing or unsafe SVG fails in strict and YOLO.

YOLO can insert an obvious placeholder for a missing/unreadable in-workspace figure; it does not silently remove the semantic object.

## DiagramForge diagnostics

DiagramForge is embedded, so there is no external command to configure. Check:

- the fence is exactly `diagramforge {#id caption="..."}` with a stable ID and no other attributes (`YADG-DIAGRAMFORGE-001`);
- the body is not empty (`YADG-DIAGRAMFORGE-002`);
- the body is native DiagramForge syntax (`YADG-DIAGRAMFORGE-003`), and not unsupported Mermaid syntax. A chained flowchart line such as `A --> B --> C` produces this diagnostic: write one edge per line (`A --> B` and `B --> C`);
- the configured `diagrams.diagramforgeTheme` path is relative, inside the configuration directory, present, and a valid DiagramForge theme (`YADG-DIAGRAMFORGE-THEME-001` and `-THEME-002`);
- the generated SVG was accepted as passive vector output (`YADG-DIAGRAMFORGE-004`). Unsafe or unsupported generated output is never stripped or replaced.

A warning such as `YADG-DIAGRAMFORGE-WARN-001` (for example, an icon pack that is not registered) does not stop the build; the diagram is still produced. Failures are fatal in strict and YOLO mode. The affected uncommitted output set (or single direct/selected output) is preserved; an earlier independent DOCX set may already have committed before a failing PPTX stage.

If a wireframe label is invisible or clipped, check native theme text/background contrast and simplify long labels. See the [native syntax and limitations](MARKDOWN-AUTHORING.md#diagramforge-diagrams).

## Native graphics diagnostics

Preview the selected source figure independently:

```powershell
yadg graphics preview --source content.md --id capacity --output capacity.svg
```

Use the same explicit workspace or direct config as the intended build when comparing the output. Check the exact `graphic` fence metadata, version, matching directive indentation and supported attribute/Markdown vocabulary (YADG-GRAPHIC-001/002). Resolve ambiguous or missing IDs, table keys and endpoints (-003) rather than changing them to unrelated targets. Unsafe or unproducible SVG (-004/005) is fatal. Preview selection/output failures use YADG-GRAPHIC-CLI-001.

Presentation recovery warnings do not require YOLO: insufficient space or missing cells (-WARN-001), theme/role fallback (-WARN-002), unknown icon or unsupported text metric (-WARN-003), routing/marker/label/bounds recovery (-WARN-004), invalid finite bar ratios (-WARN-005), and an exact-value waterfall level tick below SVG serialization precision (-WARN-010). The tick keeps its exact label and the interval is not visually inflated. Adjust the authored content or layout and inspect the actual SVG; do not hide warnings by changing the intended relationship or data. Check full-size and fitted Office output for readability and font substitution. The [native graphics reference](NATIVE-GRAPHICS.md#8-troubleshooting-and-practical-limits) explains the recovery boundary and available syntax.

## Retired Mermaid configuration

`YADG-MIGRATE-MERMAID-001` means a `mermaid` fence is present. `YADG-MIGRATE-PRODUCERS-001` means the `producers` root is present, even if empty. Both are errors in strict and YOLO mode. Replace the fence label with `diagramforge` keeping its ID and caption, remove the `producers` root, run `yadg check`, and adapt unsupported native Mermaid syntax manually. See [Markdown authoring](MARKDOWN-AUTHORING.md#migrating-from-mermaid).

## Word render failure

Requirements:

- Windows;
- installed/activated desktop Word;
- interactive logged-on user session;
- `Word.Application` registered;
- no blocking modal prompt.

YADG uses late-bound COM and does not require Office interop DLLs.

On a non-Windows runtime, a Word-render request should fail with a normal actionable YADG platform diagnostic rather than an uncaught platform exception.

## LibreOffice render failure

Install Writer and, when needed, provide:

```powershell
yadg render --renderer libreoffice --renderer-path "C:\Program Files\LibreOffice\program\soffice.com"
```

Passing `soffice.com` on Windows, the console launcher, is always supported. An explicit `soffice.exe` now selects the sibling `soffice.com` in the same installation (see [RENDERING.md](../specs/RENDERING.md)); `render --verbose` names the executable actually used. On the tested host (LibreOffice 26.8.3.1; no LibreOffice version is pinned), `soffice.exe --version` did not return while `soffice.com --version` answered immediately; this is tracked in [issue #33](https://github.com/carlrabbit/yadg/issues/33). If version discovery still times out (`YADG-RENDER-017`), confirm the `--renderer-path` target and the installation, then rerun with `--verbose`. A timeout returns within about 11 seconds and writes no output. YADG terminates only its own probe process tree and never attaches to other Office instances.

LibreOffice uses an isolated profile under the system temporary directory. On the tested host, LibreOffice's first-run profile creation aborted when the profile path was about 150 characters or longer. This is an observation on that host, not a universal maximum, and YADG has not been shown to fail at a particular length. If an invocation fails with an abort (exit code `-1073740791`) and the temporary path is unusually long, run the command from a new PowerShell session whose `TEMP` and `TMP` point to a short writable folder, for example `C:\t`. Do not change the system or user environment. Timeouts and isolation are unchanged.

If the requested renderer fails under YOLO, YADG may try the other supported renderer.

A successful fallback reports requested and actual renderer.

## Renderer YOLO example

```powershell
yadg render --renderer word --yolo
```

Conceptually:

```text
requested renderer: word
Word unavailable

degradation: renderer fallback
actual renderer: libreoffice
```

The exact diagnostic wording is human-readable rather than a machine-stable API.

If both renderers fail, rendering fails. YADG never treats `YadgPreWords` as finalized.

## `check --yolo` still fails

That is expected when no truthful useful recovery exists.

Examples that remain fatal include:

- malformed required configuration;
- duplicate/ambiguous semantic IDs;
- lexically escaping figure paths;
- corrupt DOCX state that prevents safe handling;
- no usable template/output.

YOLO means best useful artifact, not unconditional success.

## File links / symlinks

YADG treats the explicitly selected local workspace as trusted.

An ordinary file is not rejected just because it is a symlink/reparse point.

Configured templates and Markdown source paths are resolved explicitly and must remain inside the workspace. YADG does not recursively discover files or follow unassigned directories.

A Windows account not permitted to create symlinks is not missing a YADG runtime prerequisite.

## Generated output looks stale

Successful `build` replaces the complete current:

```text
YadgPreWords/*.docx
```

Successful `render` replaces current finalized generated outputs:

```text
YadgWords/*.docx
YadgPdfs/*.pdf
```

Word success clears stale PDFs from earlier LibreOffice output.

If a command fails before committing its new result set, YADG should not present partial new generated output as successful.

Keep unrelated persistent files outside these generated directories.

## Publish fails despite an already-finalized document

With an explicit destination:

```powershell
yadg publish --publish-path ./Published
```

publication is downstream-only. It should not parse current Markdown/templates or render diagrams.

Check:

- `YadgWords/` exists;
- at least one top-level finalized `.docx` exists;
- destination is writable;
- destination is not a reserved YADG input/generated directory.

Without `--publish-path`, verify:

```json
{"version":2,"document":{"publish":{"path":"./Published/Documents"}},"presentation":{"publish":{"path":"./Published/Presentations"}}}
```

in `YADG.md`.

## When to use strict vs YOLO

Use strict mode to decide whether the document is production-correct:

```powershell
yadg check
yadg build
yadg render --renderer word
```

Use YOLO during exploration when a visible degraded artifact is more useful than being blocked:

```powershell
yadg check --yolo
yadg build --yolo
yadg render --renderer word --yolo
```

Fix the reported degradations before treating the workspace as strict-production-ready.
