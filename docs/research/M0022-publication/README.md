# M0022 publication source seed — iteration 05

Planning-only, not an initialized runnable workspace yet. Actual source drafted against the pinned repository authority, approved design v01/v02 and reviewed atlas v02. The source files are concrete content, not directions for the Implementer to write a publication. Native proof assets, image, derived templates and runtime strict validation remain outstanding.

## Assembly

Copy the contents of workspace/ into an isolated example root. Copy ../M0022-diagram-atlas/atlas.md as chapters/10-diagram-atlas.md, and its four unchanged theme JSON files into themes/. Do not include planning README files, review notes, scripts, proofs, or a duplicate atlas in the active workspace. Use these exact paths:

- YADG.md
- chapters/00-cover.md through 09-limitations.md (ten files in this seed)
- chapters/10-diagram-atlas.md
- slides/overview.md
- images/workspace-anatomy.png (fixed native raster illustration; see native-office-seed.md)
- themes/corporate.json, monochrome.json, dark.json, presentation.json
- YadgTemplates/report.docx and YadgTemplates/overview.pptx (native proof-derived assets, not supplied yet)

Reserve content.md but do not emit it. Do not add a README or direct config YAML unless separately specified; notes in YADG.md explain commands, policy and theme choices. Keep proof artifacts outside this root. Native document references/fields require the derived template's resource bindings. The uncaptioned cover PNG is used both in the cover-summary source and by direct figure placement; natural emission is suppressed by the template override. The same local PNG is deliberately used as a separately identified interior figure and in the deck, not as the same figure ID.

DOCX placement order: cover title/subtitle/edition values; direct uncaptioned cover-visual; content:cover-summary; native TOC/LOF/LOT; section:motivation; history; design; architecture; direct figure:authoring-boundary; templates; prepared table template-roles immediately after that section; presentations; diagrams; workflow; limitations; diagram-atlas. Use normal contextual body style at each section placement, not a heading paragraph that rebases source roots. The proof must contain the same actual body and figure/table placement. Do not emit a second copy of directly placed figures/tables. All source heading roots begin at level 1; order is established by placements, not filename sorting. Atlas headings level 2 within its root.

PPTX: sixteen slides with each documented layout selected once, following v02 exact geometry and region budgets. Section slide no body. Source includes local PNG, text-grid image, three DiagramForge image regions (chevrons, wireframe, timeline), real tables (all two columns), paragraphs, headings, nested unordered lists, inline code, emphasis and external link. Slide figure IDs have slide- prefix; presentation source excluded from DOCX discovery. The v02 long titles on slides 7 and 10 were shortened before native preparation; do not silently shrink font. For slides 5/12 use actual native figures, not a redrawn mock. Deck contains no literal fenced code or Word numeric references.

## Capability mapping

| Capability | Seed location |
|---|---|
| Workspace schema, values, policies, theme and deck | YADG.md |
| Ordinary paragraphs, bold/italic-compatible wording, links, quote | motivation, design, workflow |
| Stable headings, numeric heading/figure/table refs and internal fragment links | motivation, design, architecture, templates |
| Source and template visible values | design, deck title/final slide, cover and edition |
| Nested mixed lists, task markers and nested quote | design, workflow |
| Strikethrough, literal code, inline code | limitations, templates, workflow |
| Generated pipe table and prepared table | input-ownership, template-roles |
| Generated multiline grid table | boundary-grid |
| Local PNG, direct uncaptioned image, direct captioned figure, explicit text-grid, auto-detected identified grid | cover-visual, workspace-illustration, authoring-boundary, text-authoring, detected-workspace |
| Native DiagramForge kinds and source theme override | atlas all 22, theme-override |
| Full sixteen PPTX layouts, typed regions, code exemplar, native lists and link | slides/overview.md |
| Check/list/inspect, named deck, direct-mode command forms, render/publish, safe destinations and YOLO | workflow, limitations, marker notes |
| Native fields, numbering, actual proof-to-template derivation | native-office-seed.md (not yet executed) |

Not forced into active source: malformed tags, duplicate IDs, unsafe inputs, YOLO degradations, retired Mermaid fence, invalid diagram bodies, every Office-origin permutation, every theme/kind pair, deep nine-level nested lists, unsupported PPTX local fragment navigation, source SVG, arbitrary template stories. These are not needed to demonstrate a realistic publication; existing focused tests/authority cover edge conditions. Grid spans may be added only if needed to demonstrate a readable realistic table; the multiline grid example is intentional. The separate atlas covers all pinned kinds without forcing each into PPTX.

Static checks performed by planner: unique DOCX explicit IDs across main source and atlas; all textual heading/figure/table reference targets present; sixteen distinct slide selectors; source forms checked against Markdown-authoring, Word-references, prepared-tables, presentation and cross-format contracts. These are not the YADG parser/strict check. Actual native rendering of revised atlas and proof/derived-template conformance remain to be established. No product changes or readiness change.

## Fixed native construction data and seeds

See [native-office-seed.md](native-office-seed.md) and native/word-plan.json, native/powerpoint-plan.json. Both are fixed, planner-authored content and geometry recipes for independent native Office proof creation, not runtime schemas. The helper code is source-reviewed and not executed on the planner host. It addresses linked native Word heading/list numbering, SEQ/REF/index mechanics, real conditional table styles, copied paragraph prototypes, prepared row, PowerPoint native paragraph/marker/code roles, picture containment, table extent and actual native exports. Native proof illustration preparation uses real YADG Core producers solely for SVG assets. The next bounded preparation pass verifies the difficult native mechanics and revised examples without starting implementation.


## A4 adoption (2026-12-05)

The binding [generator design](../../milestones/M0022-generator-design.md) supersedes the prior PowerShell construction proposal. This source/recipe pair is adopted with A4 corrections; the known successful text-grid containment replaces both failed explicit figure bodies, no renderer patch. The previous native diagnostic slice is historical. Implementation uses the fixed data, native Office operation evidence and C# seed; no separate diagnostic or PowerShell construction tool required.
