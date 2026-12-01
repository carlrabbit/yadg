# M0022 — Showcase design preparation

Status: planning draft, not an accepted visual design or an implementation contract. M0022 remains draft until the planner resolves the open design and verification questions and promotes binding decisions/seeds into the milestone or explicitly referenced planning artifacts. This file is a working surface for owner/planner iteration, not an instruction to the Implementer to fill gaps.

## Design brief

Create a real technical publication and companion briefing about YADG, not a feature catalogue or synthetic compatibility fixture. Native application-authored finished documents precede their derived YADG templates. The generated artifacts should resemble the independent proofs while respecting the existing grammar and native structures.

Retain the established scope: A4 report, 16:9 presentation, English, approximately 12–16 pages and 16–22 slides as adjustable targets, a cohesive technical editorial identity, all sixteen slide layouts, both diagram paths and all supported DiagramForge families with coordinated themes. The navy/teal direction is provisional, not approved artwork.

## Planner-owned design deliverables before readiness

| Deliverable | Required resolution | Status |
|---|---|---|
| Shared design system | Explicit colors, typography with locally available fallback fonts, spacing, hierarchy, contrast, diagram palette and page/slide grid | Open |
| DOCX design | Cover, front matter, ordinary chapter, table/figure/caption, code/quote and header/footer examples with dimensions, styles, native numbering and fields; distinguish dynamic from static content | Open |
| PPTX design | Representative finished slides and precise reusable geometry/formatting for all sixteen layouts, including safe region sizes and content budgets, native editable table/text roles and image containment | Open |
| Content plan | Actual history and claims checked against repository; chapter and slide outline with planned placements, assets, figure/table references and mapping to supported capabilities; representative real text | Open |
| DiagramForge plan | Actual pin capability inventory, valid theme vocabulary and representative concrete source/visual references, including readable light/dark use | Open |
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
