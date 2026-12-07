# M0022 — Showcase design preparation

Status: planning draft. Owner accepted the v01 visual direction on 2026-12-05; v02 layout/structure and content planning remain proposals, not an accepted implementation contract. M0022 remains draft until the planner resolves the open design and verification questions and promotes binding decisions/seeds into the milestone or explicitly referenced planning artifacts. This file is a working surface for owner/planner iteration, not an instruction to the Implementer to fill gaps.

## Design brief

Create a real technical publication and companion briefing about YADG, not a feature catalogue or synthetic compatibility fixture. Native application-authored finished documents precede their derived YADG templates. The generated artifacts should resemble the independent proofs while respecting the existing grammar and native structures.

Retain the established scope: A4 report, 16:9 presentation, English, approximately 12–16 pages and 16–22 slides as adjustable targets, a cohesive technical editorial identity, all sixteen slide layouts, both diagram paths and all supported DiagramForge families with coordinated themes. The navy/teal technical-editorial direction is approved; subsequent detailed artwork and layout choices remain subject to design iteration.

## Planner-owned design deliverables before readiness

| Deliverable | Required resolution | Status |
|---|---|---|
| Shared design system | Explicit colors, typography with locally available fallback fonts, spacing, hierarchy, contrast, diagram palette and page/slide grid | Visual direction accepted; executor fonts and native diagrams unverified |
| DOCX design | Cover, front matter, ordinary chapter, table/figure/caption, code/quote and header/footer examples with dimensions, styles, native numbering and fields; distinguish dynamic from static content | v02 reference and mapping drafted |
| PPTX design | Representative finished slides and precise reusable geometry/formatting for all sixteen layouts, including safe region sizes and content budgets, native editable table/text roles and image containment | v02 all sixteen layouts drafted |
| Content plan | Actual history and claims checked against repository; chapter and slide outline with planned placements, assets, figure/table references and mapping to supported capabilities; representative real text | Narrative outline and v02 samples drafted; full semantic source seed open |
| DiagramForge plan | Actual pin capability inventory, valid theme vocabulary and representative concrete source/visual references, including readable light/dark use | 22-type inventory and atlas mapping drafted; source/render verification open |
| Technical seeds | Review actual Office APIs, current scripts and template contracts for difficult native operations, supply narrowly scoped snippets or assets where prose is insufficient, distinguish tested and untested portions | Open |
| Visual evaluation | Establish actual image export and inspection route and who makes the visual judgment; use planner/owner review of representative renders if baseline executor cannot inspect or judge them | Open |

Design outputs can be visual references, exact layout specifications and technical seeds. They need not be entire prebuilt product artifacts. They must be specific enough for the latest Luna or Haiku baseline to reproduce without inventing aesthetic or quality-critical technical choices. Do not equate exact pixel match to correctness. The planner owns the quality decisions and may revise designs during iteration. Do not create a new runtime design/generation subsystem.

## Native authoring evidence and constraints

Observed repository source: `eng/create-m0010-word-fixture.ps1` demonstrates Word COM creation of native sections, styles, headers/footers, tables, page fields and shapes; `eng/create-m0018-powerpoint-fixture.ps1` demonstrates native PowerPoint master/layout use, 960 × 540 pt geometry, text role samples and tables; `eng/create-m0018-impress-fixture.py` demonstrates UNO native slide creation. `tests/fixtures/m0021/word-origin-captioned.provenance.json` documents a real Word COM SEQ caption. These are starting points, not proof of high-quality design or current executor visual capability. M0021's failed Writer-native caption attempt argues against requiring a second origin or choosing Writer for difficult Word-specific fields merely for symmetry. Prefer the already demonstrated Word and PowerPoint COM route, using reusable development-time creation/derivation scripts, not runtime Office automation. Verify exact current APIs against the existing scripts and template contract; preserve the real application origin rule. Seeds must be planning-only, with their verification limits stated.

## Readiness boundary

The configured baseline is the latest Luna model or Haiku. Access to Office, image export, reading images, UI control and aesthetic judgment are distinct capabilities. The planner has not probed the executor session or established an image-feedback route. Existing application-origin fixtures and M0015/M0021 completion records support the historical native automation capability, not current visual inspection. Establish a feasible real export path (PowerPoint slide export and Word PDF/page rendering through available tooling) and planner/owner review path via Transfer before marking ready; do not assume direct desktop vision. If needed, separately authorize a narrowly scoped disposable feasibility probe on the actual executor host, with no product changes. Prior evidence can settle already demonstrated operations; do not repeat broad qualification. If a necessary operation cannot be performed through the actual environment, resolve an authorized alternate locus or adjust the design with the owner before ready. Keep the milestone draft while material design or feasibility gaps remain.

Suggested iteration order: shared visual system and representative Word/PPTX layouts, then exact layout and content mapping, diagram design, technical seed and verification review. No implementation handoff yet.


## Design iteration 01 — proposed technical editorial identity (2026-12-01)

Status: first visual direction, not yet owner-approved. No change to acceptance or readiness. Planner produced editable three-page DOCX and six-slide PPTX concept drafts using programmatic Office-file authoring and rendered them through LibreOffice in the planning environment; these are **not** application-origin proof documents, not derived YADG templates, and not validation of the Implementer host or actual YADG output. Draft figure is a hand-composed architecture illustration, not native DiagramForge output. The draft artifacts were delivered in the planning conversation; this section preserves the reproducible design decisions.

| Role | Proposed value |
|---|---|
| Navy / heading, title background, table header | #142C46 |
| Teal / section accents, edges | #147D85 |
| Body text | #25374A |
| Secondary text | #526477 |
| Pale blue / table bands | #E7EEF4 |
| Pale teal / contrast panels | #EFF7F6 |
| Fine separator | #B8CAD5 |
| Limited third diagram accent | #B77A3B |
| Paper | #FFFFFF |

Calibri for Office text (Carlito metric-compatible fallback); Courier New for code (Cousine fallback on planning host). Confirm actual executor fonts before locking. No font files distributed. Architecture figure: restrained flat fills, thin orthogonal teal edges, white background, minimal decoration. No drop shadows or gradients by default.

Word: A4, 24 mm horizontal margins, 23 mm top and 22 mm bottom; header/footer at 10 mm. Cover 38 pt navy title, 17 pt slate subtitle, teal rule, diagram and short summary; blank first-page header/footer. Chapter heading 25 pt navy, subheading 15 pt teal, body 11 pt with 1.15 line spacing and 8 pt after, captions 9 pt slate, code 10 pt monospaced on pale blue. Navy table header with white bold text; light alternate rows, strong first column when semantically appropriate. Running header and restrained page-number footer. Use native styles/fields for final proof; draft captions are illustrative literal text, not native SEQ/REF qualification. Body pages should flow normally; the draft's manual page breaks are only for representative review.

PowerPoint: 960 × 540 pt widescreen; dark navy title slide with teal accent and white 56 pt title, white content slides with consistent left edge at 40 pt, title 35 pt navy, body ~22 pt, small 12 pt teal section kicker, footer divider at y=503 pt and small footer/slide number. Use flat pale blue/teal comparison panels with approximately 14–22 pt internal padding; no shadows. Tables use dark header and light alternate rows, 20 pt example text. Example content demonstrates design principles, architecture, command responsibilities, diagramming choices and honest capability boundaries. Six slides are examples, not proof of all sixteen layouts; exact region/role geometry still needs a layout pass. Custom draft content shapes are not automatically compatible with current YADG region contracts; resolve mapping before binding the final design.

DiagramForge: four proposed native JSON palette drafts (corporate, monochrome, dark, presentation). Theme property names were cross-checked against the pinned fork's Theme.cs (74b555cf60e1ea485e050a78f319ad225ea02d81); actual native deserialization, layout and contrast have not been tested. Candidate corporate palette uses Calibri/Carlito/Arial, 14 px nominal font size, 17 px title, radius 5, stroke 1.5, node padding 14, diagram padding 24, no gradients/shadows; presentation variant uses 18/22 px, stroke 2, padding 18/28. Dark candidate requires special attention to wireframe text on native light surfaces. Avoid promising all diagram families work under every theme until tested.

Next: owner feedback on this visual direction; then representative front matter/numbering/list and figure/table placement designs, exact sixteen-layout grid, content outline and diagram family mapping, native implementation seeds and feasible visual verification route. Keep M0022 draft.


## Design iteration 02 — expanded visual references (2026-12-05)

**Owner decision:** retain v01 technical-editorial visual identity (navy/teal palette, typography, clean Office layouts). This is approval of the direction, not milestone readiness or approval of all v02 details. The more concrete layout and content plan below is the planner's next iteration.

Review artifacts (editable planning references, NOT the native-origin proof or YADG-generated artifacts):
- `G:\My Drive\Transfer\YADG-M0022\design-v02\YADG-word-design-v02.docx` — five pages; SHA-256 `646ce513d73324dfa95d99a5202d03195da7485d9f04622d89d200fa3917a07b`.
- `G:\My Drive\Transfer\YADG-M0022\design-v02\YADG-powerpoint-design-v02.pptx` — sixteen slides; SHA-256 `0708229ec7fcdf3692ede69cad16c44524f7fa5f4cafd2b27bff5f37330aff22`.
- Drive folder: https://drive.google.com/drive/folders/1JA-MQfwAO3-kNZz8O7nkqF8s92DzFWAy

Both references were generated through programmatic Office-file authoring on the planner's host, rendered in LibreOffice and visually reviewed. The Word draft includes actual OOXML numbered heading definitions, TOC/figure/table index field instructions, SEQ captions and REF fields; its index caches are authored planning examples. It does not prove updating the indexes in Word or either YADG renderer, nor native application-origin creation. The PPTX uses ordinary editable shapes and tables but is not a native application-authored template. The picture illustrations are schematic previews, not native DiagramForge or YADG text-grid output. Do not copy these binaries as final templates or claim their structural/visual checks qualify the Implementer host. Reproduce the visual design with independent native Office proofs.

### Word: concrete design and placement map

Keep v01 A4 margins and typography, 162 mm text width, white paper, navy headings and teal subheadings, native decimal multilevel heading numbering. Headings use a single numbering definition linked to Heading 1..9, not manually typed chapter numbers; level 1 displays 1, level 2 displays 1.1, subordinate levels follow the same hierarchy. Heading 1 25 pt, Heading 2 15 pt, Heading 3 12 pt; body 11 pt, 1.15 lines, 8 pt after, keep headings with following paragraph. For deeper levels use existing native styles with progressively less visual emphasis while retaining numbering. Use Calibri/Courier New and the already specified fallbacks if necessary. Do not redistribute fonts. Page number is native PAGE field; cover suppresses header/footer, numbering counts cover and front matter. Running header generic YADG / ENGINEERING & AUTHORING, fine #B8CAD5 rule; footer 9 pt slate with PAGE number. No artificial running chapter text or hardcoded page numbers. Cover uses 38 pt title, 17 pt subtitle, teal rule, approximately full-width uncaptioned visual, 16 pt introductory strapline, 11 pt summary and restrained metadata. Contents page(s) use 25 pt navy title, 15 pt teal index headings, TOC 1 11 pt body, TOC 2 10 pt slate indent 6 mm, right-aligned page number with dot leader; indexes are not themselves numbered chapter headings.

Use native Word document-model fields and numbering in proof. For template derivation, retain the native styles, list resources, field structures and layout; keep the first non-empty main-body paragraphs as control front matter followed immediately by prototypes, before cover. These are removed in generated output. Use actual native TOC (levels 1–2), Figure index (TOC sequence Figure), Table index (TOC sequence Table), and PAGE fields. Style the indexes via their real native index styles; cached results never establish correctness. The proof should not contain template tags. In the template, replace dynamic content using the following placement map. Final cover text values chosen from the workspace include publication-title, publication-subtitle and edition (avoid claiming an unissued release). Keep the cover visual replaceable using a unique cover-visual figure with empty caption, not a second numbered copy of an interior figure. Reserve one content-only placement for cover-summary; do not make that suppressed heading a cross-reference target. Keep the summary formatting in its placement style. The main body uses unique section placements so numbered heading targets render exactly once. Use ordinary flowing body, not v02's manual sample page breaks for every chapter. The cover and index section breaks/page breaks are template-owned.

| Component | Source authority | Template mapping |
|---|---|---|
| Cover title, subtitle, edition | Workspace values | Visible value tags in appropriate cover text runs |
| Cover visual | Local PNG, ID cover-visual, empty alt/caption | Direct figure placement, once, no numbered reference |
| Cover summary | Stable section cover-summary | Content-only placement |
| Contents / figure index / table index | Real native fields | Retain and update via renderer; never substitute Markdown-generated static contents |
| Main chapter headings and text | One stable root per chapter | One section placement per root, no duplicate emission |
| Generated table | Input responsibility matrix, ID input-ownership | Natural anchor in design chapter; real native table style and caption prototype |
| Direct figure | Architecture overview, ID authoring-boundary | Place immediately after architecture chapter root's emitted body; natural emission suppressed. Proof places this figure in that position, not twice. |
| Prepared table | Native roles matrix, ID template-roles | At end of templates chapter, template-owned two-column header, marker-only row followed by one two-cell prototype row (each cell exactly one ordinary paragraph with cell tag). Keep same source/table column meaning. Remove proof caption from template at this position; YADG inserts one caption after table. |
| Caption and reference roles | Semantic caption text and stable IDs | Native Caption paragraph, exactly one SEQ Figure or SEQ Table field and one caption tag in each named prototype. Use label-number workspace config for figure/table; author Section before number-only heading refs. |
| Ordinary list and quote/code presentation | Source lists, blockquotes, code | Real unordered/ordered numbered paragraph prototypes, nested numbering levels; quote paragraph style with 5 mm indentation, teal left rule, italic 11 pt; code paragraph style Courier New 10 pt with pale-blue shading, left inset 4 mm; inline code uses separate character style. |

Tables: navy header with white bold 10.5–11 pt text, dark body 10.5–11 pt, pale blue banding where supported by actual native table style, restrained #B8CAD5 separators rather than heavy black grids; prepared table cloned-row properties must be valid without inventing alternating row mechanics. Use native table cell margins, no merges in prepared row. Generated grid-table examples with spans are separate natural tables and should remain readable. Preserve styles as real paragraph/character/table resources, not just direct formatting. Bind concrete selectors after inspecting actual created template. Caption style 9 pt slate, immediately after figure/table. Inline image aspect ratio preserved. Use only a few fully readable diagrams in body; appendix is the comprehensive atlas.

### PowerPoint: all sixteen layout geometries

The reference deck deliberately eliminates slide-specific static subtitles or footer numbers that would be repeated on cloning a prototype. Use generic static branding and divider, no hardcoded slide ordinal; if a native slide number is later demonstrated to update correctly, it is optional. Reuse 960 × 540 pt, x/y from top-left, all dimensions in points. On light slides: static teal accent at (40,30,9,20), brand at (56,30,800,24) 12 pt teal, title region (40,68,880,64) 35 pt bold navy, bottom rule (40,503,880,1), static footer (40,511,880,18) 10 pt slate. All standard content lies within (40,144,880,330). Dark title/section pages use #142C46 background, white bold title, teal rule and subdued light-teal generic branding; title layout (47,98,530,151) at 56 pt and content (50,274,850,100) at 30 pt, section layout title (47,185,860,144) at 48 pt, no content. Text boxes use Calibri, explicit paragraph spacing and no automatic shrinking; avoid long titles. Panel fill and thin top accent are separate static geometry; each dynamic text region is exactly one bounded editable text shape inset by the specified padding. Each role heading/body/list/inline-code sample must be supplied in that text shape using native application formatting, with the correct plain region marker. Region-level heading labels in Markdown do not render. Table shapes are editable tables, image regions are single bounded marker shapes; for image proof content contain aspect ratio in the same full region, derive marker bounds from this table (not the narrower picture's actual bounds). No extra dynamic shapes outside defined regions.

| Slide | Layout | Region bounds (x,y,w,h; outer panels) | Text/body sizing and budget |
|---|---|---|---|
| 1 From Markdown to publication | title | content (50,274,850,100) | 30 pt; two short lines |
| 2 Content is not layout | two-columns | left (40,144,432,330); right (488,144,432,330) | 22/26 pt body/role heading; pad 22; ~40 words/region |
| 3 Three cooperating inputs | three-columns | left/center/right at x=40/339/638, y=144,w=282,h=330 | 21/24; pad 18; ~30 words/region |
| 4 How YADG works | section | none | 48 pt title |
| 5 From inputs to native artifacts | image-above-text | image (40,144,880,226); text (40,386,880,88) | 22 pt; ~25 words; wide figure |
| 6 Two different responsibilities | two-rows | top (40,144,880,157); bottom (40,317,880,157) | 22/24; pad 16; ~35 words/region |
| 7 From a document tool to a mixed workspace | three-rows | top/middle/bottom at x=40,y=144/259/374,w=880,h=100 | 20/22; pad 12; one heading plus short line |
| 8 Four commands, distinct responsibilities | grid-2x2 | top-left (40,144,432,157), top-right (488,144,432,157), bottom-left (40,317,432,157), bottom-right (488,317,432,157) | 21/25; pad 18; heading and 1–2 lines |
| 9 The workspace is the source of truth | text-image | text (40,144,344,330); image (400,144,520,330) | 22/25; pad 18; ~40 words |
| 10 A wireframe is not an implemented interface | image-text | image (40,144,520,330); text (576,144,344,330) | 22/25; pad 18; ~40 words |
| 11 The authoring and delivery boundary | image | image (40,144,880,330) | one readable figure |
| 12 Development has expanded in stages | text-above-image | text (40,144,880,82); image (40,242,880,232) | 22 pt; ~25 words; wide timeline |
| 13 Which format owns which capability? | table | table (40,144,880,330) | 2 columns 38/62%; 20 pt; header + four short rows |
| 14 Choose the diagram path for the job | text-table | text (40,144,328,330); table (384,144,536,330) | 21/24 text pad 18; 2 columns 43/57%, 19 pt; header + three rows |
| 15 Keep generated results separate | table-text | table (40,144,536,330); text (592,144,328,330) | 21/24 text pad 18; 2 columns 56/44%, 17 pt; header + four rows |
| 16 Start with a prepared workspace | content | content (40,144,880,330) | 22/25; pad 22; ~60 words / short inline-code lines |

The budgets are authoring targets, not a new overflow check or a promise of fit. Table column counts are deliberately two for these prototypes, as current YADG requires matching the prototype count; do not advertise arbitrary column count. Select native table header/body examples with one representative body row, no merge. Use dark navy header, white bold text, light banding if actual table style supplies it, otherwise consistent light fill and subtle separators. For repeated layout use one canonical prototype per layout; preserve static artwork and native master relationships. For body regions add role examples in template copy, including actual nested bullet/ordered formatting and the inline-code sample required by styled inline-code policy. The illustrative content slide uses short monospace commands; the real PPTX Markdown must use **inline** code in text paragraphs, not fenced blocks. Slides may repeat image layouts to show actual raster and both diagram paths; v02 demonstrates visual arrangement, not native image embedding. Final deck 16–22 slides as a guide. Add a list slide or region with actual nested lists and a hyperlink; do not add layout-specific non-region content.

### Publication content and history

Target main narrative roughly 12–16 pages including cover/front matter; allow a separate flowing appendix for the diagram atlas, so total report may exceed the original size estimate (approximately 20–28 pages if diagrams remain compact, not a fixed limit). Do not shrink all diagrams to hit a page count. Use actual history from docs/MILESTONES.md and the current specs. M0001–4 established Office-independent DOCX, Markdown semantic objects and real Word-native references; M0005–10 established finalization, values, native table population, Word rendering/publishing and realistic composition. M0011/13 are release-readiness milestones (only assert released version when repository release evidence establishes it); M0014 text-grid diagrams, M0016/17 authoring improvements, M0018 editable PowerPoint, M0019 harmonized cross-format authoring, M0020 shared SVG embedding, M0021 in-process DiagramForge and retired external Mermaid. Do not present milestone IDs as version order or M0015 approval as publication. Do not invent dates, authorship, performance results, usage statistics or motivation attributed to a real person.

| Root stable ID | Chapter narrative | Coverage |
|---|---|---|
| motivation | Why separate semantics from presentation? Real-world technical documents need repeatable authoring and native editability. | Ordinary paragraphs, emphasis, quotation, link to architecture chapter |
| history | Evolution by completed capabilities, not fictional dates | Timeline, chronological narrative, real milestone references as external links |
| design | Markdown, config, native templates: ownership and trade-offs | Generated ownership table, ordered/unordered mixed nested lists, internal table/heading refs |
| architecture | Semantic model, authoring, SVG producer and downstream result boundaries | Direct architecture figure, text-grid diagram, class/sequence/flow topics |
| templates | How a finished native document becomes a template | Styles/prototypes, code inline/block, native numbered refs, prepared roles table, values |
| presentations | Named deck source and reusable layout contract | Two-column comparison, typed image/table regions, actual screenshot or illustrative local raster figure |
| diagrams | Choose text grid vs semantic diagrams and understand themes | Explicit and auto-detected text diagrams, DiagramForge source/theme precedence, compact representative diagrams |
| workflow | Initialize/check/build/render/publish and inspect, direct/selected mode, strict vs YOLO | Commands in literal fences, task markers, nested quote, link and reference examples, safe publication destination |
| limitations | Explicit limitations and compatible environments | Honest comparison and example diagnostics outside active sources, grid-table example |
| diagram-atlas | Compact illustrated reference of remaining diagram types | Each observed type once with distinct stable ID, explanatory caption and short source excerpt where useful |

Full Markdown source seed, actual imagery, exact native roles and diagram source still require planner preparation before ready. Use the representative text in v02 artifacts as content seeds, not a requirement to duplicate every line verbatim.

### DiagramForge: grounded inventory and atlas mapping

The pinned fork's DiagramRenderer constructor registers three parsers. `MermaidDiagramKind.cs` enumerates ten non-Unknown types; `ConceptualDslParser.Dispatch.cs` registers eleven handlers; `WireframeDslParser.cs` handles wireframe. Total: 22 distinct native kinds at revision `74b555cf60e1ea485e050a78f319ad225ea02d81`. These are source-observed capabilities, not a claim that arbitrary inputs or all themes have been proven through YADG. All source uses YADG's **diagramforge** fence; Mermaid-compatible syntax within that fence is one native parser, not revival of the retired mermaid fence. Use meaningful small examples, main body for the most explanatory diagrams and an atlas for remaining types; avoid a requirement to repeat every kind in both formats.

| Parser | Kind / handler | Proposed example / teaching point |
|---|---|---|
| Mermaid-compatible | Flowchart | Workspace check/build; DOCX-only render/publish branch |
| Mermaid-compatible | Mindmap | Authoring concepts: content, templates, configuration, outputs |
| Mermaid-compatible | Venn | Overlap of DOCX/PPTX support, with format-specific features |
| Mermaid-compatible | State | Illustrative source-to-authored-to-finalized document state, not runtime enum |
| Mermaid-compatible | Block | Workspace folders and boundaries |
| Mermaid-compatible | Sequence | User invokes CLI, core checks inputs, authoring writes outputs, renderer finalizes DOCX |
| Mermaid-compatible | Timeline | Milestone phases (actual repository milestones, no invented dates) |
| Mermaid-compatible | Architecture | CLI/core/Word/presentation/renderers and embedded DiagramForge |
| Mermaid-compatible | XY chart | Illustrative numeric data: counts of standard text/image/table layout kinds derived from actual catalog; not a benchmark |
| Mermaid-compatible | Class | Actual simplified model types checked against source; no invented class names or members |
| Conceptual | chevrons | Check → build → finalize → deliver (DOCX path) |
| Conceptual | cycle | Edit → check → build → inspect → edit |
| Conceptual | funnel | Inputs → checked semantics → generated result sets, conceptual not quantitative |
| Conceptual | matrix | Authoring responsibility across formats; semantic versus presentation |
| Conceptual | pillars | Maintainability, native presentation, reproducible authoring |
| Conceptual | pyramid | Foundation (source/config), authoring, optional finalization/delivery |
| Conceptual | radial | YADG workspace around source, templates, values, diagrams |
| Conceptual | snake | First-run onboarding steps |
| Conceptual | tablist | The named workspace commands and boundaries |
| Conceptual | target | Primary focus semantic content; outward layers formatting and delivery |
| Conceptual | tree | Source/asset/template directory organization |
| Wireframe | wireframe | Hypothetical workspace preview UI, explicitly not an existing YADG UI |

Keep the default theme visually consistent with Word/PPTX. Test representative theme overrides, monochrome and presentation variants, and dark contrast separately; use a verified light native override for wireframes if their native white surfaces make dark text settings illegible. Supply actual native source and rendered diagrams in the next planning iteration; no hand-drawn illustrations are evidence for DiagramForge.

### Still open before ready

- Actual native diagram syntax/theme rendering and final content seeds; no executor invention of the semantic or aesthetic design.
- Review exact native Word COM field/index/numbering/list/prototype and PowerPoint COM region/role operations; seed difficult parts from working native examples, not direct OOXML as claimed native proof.
- Establish actual executor image export and Transfer review route (the Drive uploads in this planning session are checked, not evidence that the executor's host mount and render tooling work). Decide who performs final visual review, with planner/owner review rather than assumed model visual judgment if necessary.
- Reconcile final approved design with milestone and ledger before changing the readiness state. All eight obligations stay pending.


## Design iteration 03 — native diagram source preparation (2026-12-05)

See [diagram atlas planning seed](M0022-diagram-atlas/README.md), containing complete 22-kind native Markdown source, four candidate themes and a bounded adapter probe for the actual Windows executor. The actual gitlink is `cbb84ee62df8c9680a6d1b597d388b18c7b6e862`, not the upstream ancestor quoted in v01/v02. The inventory, native syntax forms and camelCase theme vocabulary were checked against that exact fork. The planner environment lacks .NET and direct GitHub filesystem access, so native rendering remains unverified. Run only the independent planning diagnostic after authorization, review the actual SVGs through Transfer, and resolve failures before readiness. No product changes or new implementation obligations. All eight ledger IDs remain pending; milestone stays draft.


## Planning baseline reconciliation A2 (2026-12-05)

Main's guide v1.2.0 and registered Workbench extension 0.1.0 are incorporated. The milestone A2 section now owns concrete preflight, central tracing (YADG-M0022), scoped Autoformat and report transfer instructions for future execution/correction sessions. The atlas diagnostic, if run after this reconciliation, uses the diagnostic actor and current instructions; no replay or rerun solely for tracing. No design, content, asset or diagram-pin changes. No product implementation or readiness approval.


## A3 — Workbench scope clarification (2026-12-05)

Main `6cf0c0b3fae0233bfed7a0493d964010ba5546b9` registers Workbench extension 0.1.1 and permits repository-wide mechanical normalization, independent of changed functional files. M0022 A2's restrictive changed-file rule is replaced in the milestone by A3; no mandatory file list, repeat formatting, or special submodule exclusion check. Existing strict packaging dependency boundary remains, no submodule commits/pin changes. AgentTrace requirements and all design decisions unchanged. Still draft.


## Design iteration 04 — native atlas diagnostic reviewed (2026-12-05)

[Independent review and concrete source revisions](M0022-diagram-atlas/review-v01.md). The exact v01 planning baseline `dd5f7b07b648c0a3cfcaf7510d2eee74a5a618e7` rendered all 22 atlas examples plus five representative theme/override cases, no diagnostics, no probe corrections. Actual SVGs and theme precedence inspected by planner; the approved host and Transfer path are demonstrated for native SVG rendering/transfer. Four theme JSON files retained. Eleven example bodies simplified in atlas.md because of observed label overlaps, overwide layouts and readability risks. These source-level corrections are not yet natively rendered; confirm the changed figures during the next preparation/proof pass rather than rerunning the whole diagnostic. AgentTrace report/export reviewed; no corrective executor session required. Office creation/export and actual native output verification remain distinct open prerequisites. Milestone remains draft, eight IDs unchanged.


## Design iteration 05 — publication source and native proof seeds (2026-12-05)

[Publication preparation](M0022-publication/README.md) contains real workspace Markdown, schema-v1 marker, nine technical chapters plus cover/atlas, all sixteen layout source slides, fixed typed word-plan/powerpoint-plan data and native Office technical seeds. Native proof construction no longer requires the baseline executor to invent narrative, layouts, region budgets, chapter order, or figure subjects. The fixed data is derived by the planner from the specific source, not a new product schema. Exact content checks: DOCX IDs/reference targets and all deck selectors checked statically; real strict YADG build not run. The two overlong titles shortened, PPTX nested list is deliberately unordered, multiline grid source spacing aligned. Technical seeds cover actual native numbering, field/caption/index/REF, native list and caption copies, prepared rows, PowerPoint text role/code samples, native table fixed frame check, PNG/SVG containment and export. Existing M0010/M0018/M0021 native application patterns and PDF/PNG export evidence documented, new COM helpers unexecuted. One focused preparation pass using current executor and Transfer will obtain revised SVGs and representative proof-to-template native results. No general template generator, duplicate theme diagnostic, additional product tests or new infrastructure. Still draft, all eight ledger IDs pending.


## Design iteration 06 / A4 — native preparation reviewed, C# generator selected (2026-12-05)

See `M0022-publication/native/review-native-v01.md` for actual diagnostic-02 disposition and `../milestones/M0022-generator-design.md` for adopted binding architecture. Owner selected a development-only C# console generator, no desktop Office on ordinary build/pack/init. Proof content/geometry and visual identity retained; exact failing text-grid pair corrected to the known successful containment geometry. Word independent proof/page-break/light-header/caption adjustments and native PPTX per-level exemplar/typed bullet decisions resolve findings. Actual REF switch bug and native list-sample selection are the two scoped product repairs; no PPTX table fit or Word pagination feature. Native COM C1–C8 findings and serialized table extent retained as technical evidence. Source-reviewed C# seed is uncompiled. Current host/native exports/Transfer visual route verified, new generator implementation and full product checks pending. A4 ready contract supersedes planning-only PowerShell diagnostic; no further separate feasibility session.
