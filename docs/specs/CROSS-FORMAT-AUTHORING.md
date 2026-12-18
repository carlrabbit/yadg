# Cross-format authoring consistency (M0019)

> **M0021 supersession:** the external content-producer boundary, `producers` configuration, Mermaid fences and producer-process wording in this specification are retired. Diagram production is governed by [DIAGRAMFORGE.md](DIAGRAMFORGE.md); the remaining cross-format policies here still apply.

## Authority and ownership

This specification specializes existing YADG authoring policies for Word/DOCX and PowerPoint/PPTX. It is authoritative for the new M0019 behavior, and supersedes older format-specific statements only where explicitly identified. Existing `AUTHORING-RESILIENCE.md`, `CONTENT-PRODUCERS.md` (retired in M0021), `WORKSPACE-VALUES.md`, `AUTHORING-EXPERIENCE.md`, `DOCUMENT-COMPOSITION.md`, `PRESENTATION-AUTHORING.md`, `TEMPLATE-PRESENTATION.md`, and `WORD-REFERENCES.md` remain authoritative for unaffected semantics.

Shared services own interpretation of common authoring policies, in-process native DiagramForge rendering of identified diagram fences, derived image asset lifecycle, value resolution, and degradation reporting. DOCX and PPTX retain separate Markdown structural models, semantic-ID scopes, Office-independent authoring backends and template-owned presentation. Do not replace the existing Word parser with the presentation parser, create a universal Office AST, or bring Office COM/UNO into generation.

This is a constrained, in-process authoring extension (built-in text diagrams and embedded DiagramForge), not a generic plugin framework. No external producer boundary exists after M0021.

## Shared Markdown policies

The existing schema-v1 `markdown.thematicBreak: error|ignore` and `markdown.codeInline: error|ignore|style` apply equally to configured DOCX and PPTX sources, including PPTX slide titles, text regions and table cells where the syntax can occur.

- `thematicBreak: error` rejects a thematic-break block; `ignore` omits the block without dropping adjacent content. Under `--yolo` an `error` thematic break may be omitted with one recorded degradation, as it is in DOCX.
- `codeInline: error` rejects code spans. `ignore` retains code characters as plain text; `style` retains them with a document/presentation template-owned code role, not a hardcoded generic monospace font.
- For PPTX `codeInline: style`, the selected text-region prototype containing the code requires an explicitly styled run whose *sole literal text* is `{{codeInline}}`, embedded in a formatting-example paragraph of that same region. That run is a role sample removed from generated slides, not a region marker or output text. The marker must be unique within that region. The run's actual character properties are the required exemplar; a missing/ambiguous sample fails strict validation only when that region's source contains styled code. The code-role sample can coexist with paragraph, heading and list samples. For title/table cells containing code, use their own native authored run exemplar in the corresponding title/cell prototype (same marker and uniqueness scope). Existing PowerPoint templates without code content need no change; templates with code content previously displayed plain code and require a code sample for true styled semantics. Document this deliberate compatibility tightening.
- Under explicit `--yolo`, `codeInline: error` recovers by preserving plain code text; a missing required style exemplar with `style` likewise recovers as plain text, each with one logical degradation per source occurrence. In strict mode no silent style fallback.
- Nested strong/italic/code and line breaks must preserve their intended combination and authored words. PPTX text regions support strikethrough using run properties supplied by the supported Office drawing model; semantics may compose with other inline emphasis. Failing to represent required formatting in strict mode is diagnostic, not silent content loss.
- External `http`, `https` and `mailto` links in PPTX text are native clickable hyperlinks retaining authored label text. Unsupported target kinds, including local Markdown fragments with no defined slide anchor, retain the authored label *unlinked* with an explicit non-degradation warning; no guessed navigation target. Existing Word link and generated-reference semantics remain unchanged.
- Blockquotes, literal fenced/indented code and grid tables remain DOCX-only in this milestone. PPTX typed regions still reject unsupported blocks in both strict and YOLO modes: do not turn arbitrary blocks into text or invent slide/table geometry.
- Preserve existing DOCX representation for pipe/grid tables, blockquotes, fenced code, text diagrams, references and headings. A common diagnostic classification does not imply all renderable blocks are format-neutral.

## Values across source and template boundaries

`values` remain case-sensitive single-line string scalars, literal/nonrecursive, with unchanged ID and malformed/missing-token diagnostic rules. Add **source-authored** `{{value:<id>}}` substitution for ordinary textual content in both formats. For DOCX, this is additive: existing template-visible story substitution, including Word headers/footers/notes/shapes, remains unchanged and uses the same values. In PPTX, substitution applies to slide titles, content headings, paragraphs, lists, table header/body cells, and ordinary visible static text on *selected* prototypes, including static titles/text-box content, but never to structural YADG control markers, relationship targets, drawing metadata, shape names, hyperlink URLs or the unselected prototype slides.

Resolution is performed before authoring output but after identifying which scope is an authored value and which is a structural marker. An exact `{{value:id}}` token may be split across consecutive runs within one text paragraph/cell; it must not span unrelated scopes. Replacement inherits the run/style properties of its first logical tag character and retains surrounding formatting. There is no recursive expansion of nested value-looking strings. Missing IDs fail strict mode; under YOLO preserve the visible token and emit one explicit degradation per unresolved occurrence. Malformed value-token syntax is fatal in both modes.

No new numeric/reference/caption semantics for PPTX. `[@id]` remains a DOCX semantic reference, not a PPTX slide jump. All configured/shared values work in direct mode only when explicitly supplied via `--config`.

## Diagram image pipeline (superseded for diagrams by M0021)

Diagram production is governed by [DIAGRAMFORGE.md](DIAGRAMFORGE.md). The external producer boundary, `producers.mermaid` schema, external process invocation, PNG producer output and Mermaid fences from M0019 are retired in M0021 and are no longer supported.

A PPTX `image` region accepts exactly **one** local Markdown PNG/JPEG/SVG image OR **one** identified `diagramforge` or passive `svg` fence (or one built-in diagram fence, see `PRESENTATION-TEXT-DIAGRAMS.md`). The DiagramForge and SVG-fence IDs must be unique within their **presentation deck** across ordered source files. They create no Word global figure/section ID, slide selector, PPTX caption number or cross-slide reference. A caption/alt string is accessibility metadata only; no visible slide caption is generated. SVG is embedded as a native vector picture in the region, with contained geometry and accessible text. User-authored SVG uses the same existing passive validator as generated SVG; graphic correctness and rendering compatibility remain author-owned.

`check` and `build` render native source in process, validate the generated SVG and never reuse a persistent diagram cache. A failed native body, unsafe or unsupported generated output, or invalid theme configuration is a fatal diagnostic in both strict and YOLO mode. No placeholder substitutes for a failed DiagramForge diagram. Missing PNG/JPEG assets keep their existing YOLO placeholder behavior. Missing or unsafe SVG files and invalid SVG fences are fatal in both modes. DOCX keeps its existing figure placement and reference semantics.

## Strict/YOLO coverage

`--yolo` remains invocation-local and explicit. Enable it for configured presentation `check`/`build` and direct `document`/`presentation` `check`/`build`; it does not change `YADG.md`, change the set of source files, or cause automatic fallback to another presentation template.

Permitted PPTX recoveries are limited to: a prohibited thematic break omitted while retaining adjacent blocks; code-span text preserved plain under `error` or missing code example; unresolved valid value token retained visibly; missing in-bound local image replaced by visible placeholder; a failing native DiagramForge render is not a recovery and is fatal in strict and YOLO modes with no placeholder; a `mermaid` fence is a migration error. Log a single degradation per logical recovery with code, original problem, fallback, and source/slide/region when known; success summaries show consistent counts.

Remain fatal in YOLO: malformed root/direct config, duplicate IDs, invalid selectors/regions/layouts, missing/ambiguous/invalid selected PPTX prototypes or text/table structures, unsupported blocks in typed regions, table shape/column/structural-fit incompatibility, invalid/corrupt Office packages, unsafe/escaping paths, and no useful requested output. A deck is not silently skipped on failure. In mixed workspaces, retain the existing independence of DOCX and PPTX result-set commits; a previous DOCX set may have committed before a failing PPTX stage. Do not claim cross-format transactionality.

A configured presentation-only workspace with at least one valid selected deck is a useful `check --yolo`/`build --yolo` target without a DOCX template. Direct mode has one requested document/deck: failure to produce it is nonzero even in YOLO. A successful build commits only fully generated outputs, never partially-authored files.

## Direct authoring contract

Add `yadg document check` and `yadg document build`. Keep `yadg presentation check/build` and extend both command families with optional `--config <file.yaml>` and `--yolo`. Direct commands require exactly one explicit template, one or more repeatable ordered `--source` arguments, and on build exactly one `--output`. A check rejects `--output`. For example:

    yadg document build --template template.docx --source a.md --source b.md --output out/report.docx --config authoring.yaml --yolo
    yadg presentation build --template template.pptx --source slides.md --output out/slides.pptx --config authoring.yaml --yolo

A direct DOCX build produces **one authored, unfinalized DOCX** from the existing Word authoring pipeline; it does NOT invoke Word/LibreOffice finalization, write `YadgPreWords/`, produce PDF, render or publish. If a template contains placements, the ordered explicit sources are merged using the current Word global semantic identity/reference rules. Existing DOCX template validation, value substitutions, asset checks, native DiagramForge figure semantics and YOLO recovery apply. Direct PPTX remains the existing one-deck path.

Without `--config`, standalone commands use default authoring policies, empty values and no native theme; no file is inferred or read. Explicit `--config` is a local UTF-8 JSON object with required integer `version: 2` and the shared settings described by the [M0029 domain and CLI contract](M0029-DOMAIN-CLI-V2.md). Workspace and direct config use the same JSON schema; there is no YAML parsing or v1 migration. The file path is resolved against caller working directory. No ambient `YADG.md` is read, even if malformed, and no other workspace source or template is discovered. Relative image assets follow the existing direct PPTX effective-root and source-file constraints; direct DOCX follows the same lexical-root rule. No implicit asset-root widening for source paths outside cwd.

Direct authoring executes no external process: DiagramForge renders in process, and an explicit `--config` cannot authorize one. No configured publication or arbitrary tool hooks are permitted. Direct output is one explicit file, written through a temporary sibling and atomically replaced only on success; prior output is unchanged on failure, inputs cannot be overwritten, and temp resources are cleaned. Direct `document` and `presentation` commands do not mutate other generated result sets.

## Selected configured presentation

Support a second invocation of `yadg presentation check/build` with `--id <declared-id>` and optional `--workspace <dir>` (default current directory). This is **configured selected-deck mode**: it reads `YADG.md`, validates global declaration schema/identity/output collisions, then validates/generates only the named deck. It does not parse DOCX source content, render diagrams of unrelated decks, author DOCX, or validate unrelated deck sources/templates. Missing ID and malformed global configuration are fatal. `--id` must be combined with neither `--template`, `--source`, `--output` nor `--config`; these belong to direct mode. `--yolo` is allowed in either mode.

Selected build transactionally replaces only `YadgPresentations/<selected-output>`; all other deck outputs remain byte-for-byte unchanged, including stale decks. Selected check does not mutate any output. Unselected declaration source/template failures are not blockers when the declaration table itself is valid. Existing unselected decks remain covered by ordinary workspace-wide `yadg check/build`, which continue to validate/build the full configured set and replace the entire PPTX result set on success.

Extend `yadg check --list` with deterministic workspace-relative presentation declarations: IDs, template, ordered source paths and output. The list is human-readable, non-machine-stable, and still displays successfully discovered entries on an otherwise invalid workspace. Do not conflate presentation-only sources with DOCX source inventory.

## Native-origin PowerPoint and Impress evidence (M0019 review correction)

Generation is template-first and remains Office-independent. For M0019 validation and review, test a **PowerPoint-origin** application-produced PPTX template by generating a deck with YADG and opening/rendering that output in **real desktop Microsoft PowerPoint**. Separately test an **Impress-origin** application-produced PPTX template by generating a different deck with YADG and opening/rendering that output in **real LibreOffice Impress**. The originating application must create/update its own fixture through its native object model, with application/version/fixture hashes recorded. Cross-application opening is supplemental portability evidence, not a substitute for either same-origin/same-application path.

For each native path, verify more than the existence of masters or custom layouts: identify the actual native slide-layout and master relationships of the used prototype and generated slides, placeholder/title/body/list roles, formatting exemplars and properties, editability, and preservation of static objects. A logical YADG layout ID maps to a tagged prototype slide; YADG does not promise a particular vendor-defined layout name. Evidence must show the selected prototype actually uses an appropriate **native** layout/placeholder structure rather than merely finding some unused layout in the package. A template with incorrect default font sizes, dimensions, styles or placement is not an acceptable canonical evidence fixture even if output matches it exactly.

Provide real native-application slide renderings or screenshots for **each** generated candidate and its template exemplars. Inspect all relevant slides for readable, proportionate typography; body/list/heading text not clipped or overflowing text boxes; tables and pictures within intended bounds; and visible design/layout fidelity. A shape-formatting equality test, no-repair open test, or positive slide count is insufficient for artifact-quality acceptance. If a native template is defective, revise it with its origin application and update provenance; if generation drops layout/placeholder semantics or introduces overflow, fix the generator. Do not mask defects with global font shrinkage, rasterization, unowned formatting defaults, or ad hoc clipping.

This is a **finite human artifact-quality acceptance requirement** for M0019, not a new production guarantee or generic PowerPoint/Impress post-flight overflow checker. Exactly three blocking-review artifacts are designated under `artifacts/review/evidence/M0019/`: `finalized-word.docx`, `deck-powerpoint.pptx`, and `deck-impress.pptx`. Their individual hashes, native runtime/origin identities and slide-render evidence must be bound in the manifest; review cannot be approved while either PPTX is visually defective. Existing Word acceptance may be reused when unchanged and valid.

## Scope exclusions and compatibility

- No broad architecture rewrite, generic plugin API, extra producer kinds, SVG/PDF external producer product, global producer cache, remote producers, or runtime Office dependencies in authoring.
- No new PPTX layout families, arbitrary mixed-region content, custom shapes, SmartArt, slide reference/numbering semantics, or post-flight overflow measurement.
- Do not change `yadg render`, `publish` or DOCX renderer fallback/publication contracts.
- Do not change existing global workspace result-set semantics or make the multiple output types globally atomic.
- Existing schema-v1 `YADG.md` files remain valid. Optional direct config is a separate explicitly selected input and is never a workspace marker. Additional value/source-code and code-sample capabilities require only the explicitly documented source/template updates.
- End-to-end user docs must distinguish strict vs YOLO, direct vs workspace, selected vs whole-set builds, configured path trust, and the one-file direct DOCX output being unfinalized.

## YADG 2.0 domain migration

M0029 introduces the breaking independent-domain, explicit-artifact and schema-v2 JSON contract. This contract supersedes earlier version-1 YAML, implicit source-discovery, root inspection, and downstream DOCX-only statements in this document. See [M0029 domain and CLI contract](M0029-DOMAIN-CLI-V2.md) and [the manual migration guide](../user/MIGRATING-TO-2.0.md).
