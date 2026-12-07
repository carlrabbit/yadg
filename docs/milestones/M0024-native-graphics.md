# Milestone — Native declarative graphics

**ID:** M0024
**State:** complete (A3) — owner and planner accepted 2026-12-07; PR #34; not released
**Type:** feature

## Goal and target capability

One Office-independent Markdown-oriented composition engine producing passive native SVG for data-bearing technical graphics, standalone preview, DOCX and PPTX. Preserve DiagramForge for ordinary semantic diagrams/mockups and existing character-grid diagrams. Deliver the ten accepted directive kinds and no additional language features.

## Architecture and invariants

Authority: AGENTS.md; docs/ENGINEERING.md; docs/engineering/WORKBENCH.md; docs/engineering/REPOSITORY-HYGIENE.md; docs/ARCHITECTURE.md; docs/specs/NATIVE-GRAPHICS.md and its seven linked companion specifications (binding corrections take precedence); existing docs/specs/CLI-CONTRACT.md, WORKSPACE-VALUES.md, STRUCTURED-CONTENT.md, PRESENTATION-AUTHORING.md, AUTHORING-RESILIENCE.md, DIAGRAMFORGE.md, CROSS-FORMAT-AUTHORING.md; eng/graphics/README.md for resource provenance. Reference fixture inputs A–G in docs/research/native-graphics-references/ are selected test/design inputs, not general research authority. Earlier exploration documents are not implementation authority.

Use the specified width-first layout and bounded greedy normalized routing, not CSS layout or general graph search. Resolve semantic model/styles before measuring; allocate widths before wrapped heights; arrange before anchors, then render. Keep safe native text and all meaningful data, warning only for recoverable presentation. Fatal errors prevent unsafe/partial normal output promotion in strict and YOLO. No Office, file discovery, runtime dependency, host font probing, or DiagramForge-specific API in the new producer. Common producer dispatch and passive validation are shared, not a new plugin system. Keep default light/dark geometry equal; deterministic SVG bytes for same body/theme/resources. Do not infer identity or data from display colors.

Work in the authorized planning branch from the exact accepted planning revision when ready; preserve unrelated work and pinned submodule. Resource data/import maintenance already exists on this branch, not runtime embedding evidence. No resource reimport in ordinary build; original notices packaged. Existing DiagramForge PPTX caption mismatch is separate, not authorization to change it. Existing ordinary Markdown and text-grid behaviors, references, output commit/cancellation, selected deck isolation, template placement, downstream render/publish and current dependency/SDK/warnings policies remain protected. No intentional breaking change.

## Scope and exclusions

In scope: the new source language, resource-backed measure/layout, theme/primitive/connection geometry, safe SVG, preview, both existing authoring seams, focused tests and direct documentation. Suggested internal sequence: model/resources/parsing; typography/style/layout; anchors/routing/SVG; preview; embedding/package. These are work packages, not approval gates. Equivalent implementation mechanics are free.

Not in scope: auto graph layout, additional features/icons/fonts, full Unicode shaping, rasterization, font distribution, arbitrary SVG/HTML/CSS, interactive editing, external dependencies, native Office object editability, new Office matrix, DiagramForge fork/pin change, release/version/publication, CI infrastructure or broad documentation sync.

## Acceptance and material obligations

- **AC-01:** Implement exact graphic fence recognition, scoped structural and Markdig parsing, source locations, typed tree and semantic validation; preserve authored content and distinguish table padding from excess.
- **AC-02:** Embed and load pinned independent Heroicons and eight-face static metric data; implement glyph/icon lookup, native text wrapping, lists, heading/inline/standalone icons and visible fallback.
- **AC-03:** Implement built-in and custom graphics theme resolution and exact style precedence, config/path safety and warning recovery.
- **AC-04:** Implement deterministic intrinsic measurement, width-first nested layout, tracks/spans/grow/alignment, cell rectangles/shared rules and size recovery including positive root bounds.
- **AC-05:** Implement measured shapes, quantitative bars and data-preserving invalid-proportion fallback with normalized arithmetic.
- **AC-06:** Implement named anchors, exact row/cell/key selectors, projected points, junctions and waypoint-preserving normalized local routing, markers, labels and collision diagnostics.
- **AC-07:** Emit finite passive SVG with stable bytes, visible content, actual bounds, accessible text and shared validation; preserve producer independence.
- **AC-08:** Add real CLI graphics preview with source/ID/config selection, streams/exit/help, cancellation and safe output replacement.
- **AC-09:** Integrate generated-source dispatch, DOCX and PPTX check/build paths, caption/identity/accessibility, scoped YOLO isolation and existing SVG embedding without changing other producers.
- **AC-10:** Package embedded resources and original MIT/OFL notices and verify resource access from one isolated local candidate.
- **AC-11:** Produce actual A–G rendered SVGs and representative DOCX/PPTX artifacts with focused discriminating verification; provide them for planner visual review.
- **DOC-01:** Update direct README/help and user-facing authoring/configuration examples for graphics and its limitations without broad documentation synchronization.
- **DOC-02:** Record actual verification, known limitations, deferred release qualification and Workbench outcomes in milestone completion note.

## Execution obligation ledger

Planner-seeded `.execution/M0024.md`; retain IDs and meanings, update status locally. Tracked seed is transport only: before the clean formatter checkpoint, copy seed outside repo if needed, git rm --cached on agent-owned implementation branch, commit removal, restore ignored local seed. Do not track operational state in final PR.

## Validation

**Milestone:** Windows local developer host, existing SDK and initialized exact DiagramForge submodule. Use existing test projects and normal dotnet test/build feedback; after final formatting run `./eng/validate.ps1`. No new validation infrastructure. Design discriminating checks as follows:

- Parse real pinned Markdig AST: explicit header with two columns, empty authored cell (paragraph) vs missing trailing cell (childless padding), extra third cell including nonempty data (fatal, no dropping), malformed wrapper, escaped pipes/code/icons; verify separate Markdown runs, strict indentation, source locations and no outer headings/table/code degradation. Compare actual displayed text and error/warning classification, not just parse success. Normal and YOLO recoverable/fatal contrast.
- Use numeric layout examples in binding corrections as independent oracles at allocator/arranged rectangle boundary: singleton fixed expansion before spans; auto deficit, fr ratio and nested max/root propagation; height and capped grow spacer; zero-height canvas; default table slack and shared rule strips. Compare measured text at actual narrower arranged width vs unwrapped height; assert nonoverlap and content-preservation, not merely finite SVG. Verify light/dark positions equal. Test ordinary fixed/max-capped alignment, no bar thickness inflation by default, explicit stretch and fixed height contrast.
- Use known static metric data and original text oracle: German/English, emphasis/code, hard/soft breaks, whitespace and unsupported scalar, unknown icon placeholder, mixed line icons and heading/standalone color/default precedence. Compare text/tspan content, chunk positions and safe SVG; no reliance on a host font metric oracle. Theme path traversal/symlink must not read outside allowed root; contrast valid custom partial patch and invalid field/file fallback. No runtime resource fetch.
- Check normal bars at 600/800 and 600+40/640, plus tiny scale 1e-12 vs 2e-12 (fallback text, not full bar), zero/negative max/value, and rounding-only excess; assert actual SVG widths and preserved values. Tiny thick-stroked shapes remain positive, cardinal and named silhouette anchors move with bounds.
- Route tests from independently specified rectangles: aligned direct wins; obstacle-free L vs colliding alternative; equivalent normalized paths with redundant collinear vertices score identically; explicit waypoints in order, same composition geometry with/without edges; coincident no-via retrace yields square loop with positive enclosed region; degenerate via retains points; explicit nondegenerate self-loop retained. Check actual row/cell coordinates after reordering and wrapping, exact key ambiguity fatal, unrelated collision warning with full route/label/marker bounds and root expansion. Validate source/target normals where possible; no global-optimality oracle.
- Render A–G actual source fences. Compare semantic information, relationships, intended hierarchy, common bar scales, track ratios, footer alignment and legibility to A–E independent design SVGs; F/G explicit technical expectations. No pixel golden. Save actual light theme SVGs; one dark representative for review. In real CLI preview test one/multiple source selection, ignored invalid unselected body, config default/explicit/workspace, conflicting flags, stderr vs stdout, exit 0/1/2, help independent of input, previous bytes preserved on fatal/cancellation and input alias rejection. Deterministic cancellation seam before replacement; reuse existing actual Ctrl+C evidence for unchanged boundary, no new signal matrix.
- Real DOCX and PPTX authoring: one representative graphic per format via existing supported fixture/template path, actual output package contains same SVG bytes as standalone preview of same body/theme, correct intrinsic dimensions/aspect fit, ID/caption/accessibility and no inner table/heading as outer content. Use existing direct/workspace/selected deck seams with contrasting config/theme and unrelated invalid deck isolation; preserve prior tests for DiagramForge/text-grid. No Office matrix; no simulated writer in lieu of actual package insertion.
- Resource packaging: use existing pack workflow, one isolated temporary local install of actual newly built candidate (explicit path/version, not stale global tool), run preview with text and Heroicons, inspect package notices and absence of new native/runtime dependency or font binaries. No publish. Earlier package smoke justified by new embedded data/notice risk; broad installed qualification deferred.
- Actual output review: collect A–G SVGs plus representative DOCX and PPTX and a dark SVG under G:/My Drive/Transfer/YADG-M0024 (synthetic only), identify revision and actual commands; inspect actual SVG visual output with existing available browser/viewer or owner review, not hand-authored reference SVG. Ordinary planner review of legibility, no unintended overlaps, correct values and relationships, and warning truthfulness; not a new formal human gate. If installed desktop applications are available, open representative outputs at intended scale; report unavailable native viewing as a limitation, not a structural-test substitute for consumer qualification. No mandatory external renderer installation.

**Execution and verification feasibility:** baseline latest Luna model or Haiku, Windows local developer host with PowerShell and supported .NET SDK, existing project validation scripts and exact initialized DiagramForge submodule. Documented from current engineering authority and M0023 workstation pilot; active Workbench deployment selection at entry is required, not pinned in this milestone. Checked at planning: reviewed PR revision 6fe8a586 and main merge base 138895e3 (zero behind), pinned guide/extension, Markdig 0.38.0 source confirms default max-width normalization creates childless cells and authored cells contain a paragraph; resource provenance and integration seam source inspection from research. No .NET execution or new renderer exists on planner host. Routine preflight: verify actual selected tool build-info, SDK, clean checkout and submodule, available viewer/Transfer path; existing authorized SDK restore/temporary install permitted, no persistent software provisioning. If required tooling missing or pinned AST contradicts source, report blocker rather than substitute/guess. Implementation design is concrete across track/routing/parse boundaries; only local types, test organization and reversible code mechanics are delegated. Actual native viewing is optional here; real package insertion is mandatory. Planning readiness review completed: checked the promoted specifications and explicit precedence, independent arithmetic oracles, F/G source and expected geometry/recovery, and exact matching of all 13 milestone/ledger obligations. F/G are unexecuted technical fixture sources, not additional handcrafted SVG designs. No new runtime or render verification claimed. The branch was compared with main (zero behind).

**Important risks:** false content-fit from measuring unwrapped lines, hidden table loss, distorted ratio, double-counted rules, retracing/waypoint loss, unsafe output, incorrect explicit source fallback, theme escaping, stale package success or mismatched preview/embed. Discriminators above target these.

**Deferred to release:** full supported installed-tool and consumer/platform qualification, broad Office compatibility and publication. Do not introduce a new native renderer or compatibility matrix.

## Operational instructions

Follow docs/engineering/WORKBENCH.md and synchronized .claude/skills or .agents/skills. At session entry in PowerShell import missing WORKBENCH_SOURCE and WORKBENCH_HOME from user scope into process only, do not print them; invoke & (Join-Path $env:WORKBENCH_SOURCE 'eng/use.ps1') without -Revision, verify dotnet autoformat --build-info and agenttrace --build-info in consumer directory, record actual versions/source/deployment ID; independent shells select same deployment ID. Start/resume AgentTrace as early as feasible using work key YADG-M0024, actor implementation-01 (correction-01 for distinct attempt), central tracked config, record baseline/deployment and actual material command/operation pairs. Use embedded skill syntax; no recursive trace, no secrets. No installation/activation/substitution if unavailable. On pause/resume record actual lifecycle and preserve actor; on normal/blocked/paused exit stop. Before final affected validation checkpoint clean agent-owned work and run `dotnet autoformat normalize` at repo root, inspect actual diff and keep mechanical separate where practical. No mandatory second pass/idempotence check, Hygiene or provider edits. Inspect failed mutation before recovery. After substantive completion or blocked handoff stop then generate Markdown report and JSON export under C:/AgentTrace/YADG/reports, transfer sanitized attempt-specific copies to G:/My Drive/Transfer/YADG-M0024; keep raw store local. Trace/format failure blocks affected completion under existing authority. No trace requirement for planner-only review.

## Documentation and other obligations

Direct documentation only; specs are planner-owned target authority, do not amend material semantics silently. Preserve planning branch resource provenance and historical research. Transfer output files and sanitized trace evidence, not secrets, raw database or confidential documents.


## A1 — Workbench operational reconciliation (2026-12-07)

**State:** ready after separate operator upgrade/registration/field check. **Original planning baseline:** `84d3fa7b8feb5b8039c7b7993b439a2ac97f96e9`. **Provider authority:** Workbench M0043 merged revision `1ca4f1141c0560f52a57449cc9bb9056ae685082`, extension 0.3.0, locally adopted in this PR. No change to native graphics design, fixtures, acceptance, packaging, implementation baseline model or required product verification.

This explicit amendment supersedes the earlier Workbench-specific statements in Execution and verification feasibility and Operational instructions above (retained for planning history). It does not change the remaining original feasibility/preflight, product validation, Transfer graphics artifacts, acceptance or ledger requirements.

- Operator prerequisite: separately upgrade the existing installed default Workbench to protocol 3, register/trust Claude Code and Codex hooks and perform a small live field check before starting M0024 in a fresh runtime. No manual launch environment or revision selection. Operator handles actual installation outside normal implementation. The planner has reviewed merged provider source and synchronized exact embedded skill bytes in this PR; actual workstation readiness is not yet verified.
- Entry: use installed default `dotnet autoformat` and `agenttrace` from the actual worktree; confirm availability and corresponding runtime registration (`agenttrace hooks status claude` or `agenttrace hooks status codex`), use the local updated skill, normal SDK/clean-checkout/submodule/viewer/Transfer preflight. No routine build-info, revision pin, use.ps1, installation, activation, environment variables, or hook changes. A real missing prerequisite is reported; do not silently substitute. Hook status alone does not establish live dispatch; use operator field-check result.
- During execution (including corrections/resumption): native hooks record automatically in existing central SQLite store. No manual lifecycle, command/operation pairs, milestone session key or actor override. Do not duplicate or reconstruct missing events. Record actual native session/actor keys when identifiable. Default fingerprint capture; do not change operator capture policy. Report recorder failure once and continue authorized product work; preserve YADG's existing requirement for meaningful trace evidence before unqualified completion, with honest gap/attribution disclosure. No manual fallback for suspected gaps. Unsupported runtime requires separately resolved manual policy.
- At the first clean agent-owned checkpoint (after removing the tracked ledger transport seed per existing instructions), authorize `dotnet autoformat init` once if needed to migrate the old managed .editorconfig policy (existing IDE0004/IDE0005 severity entries are retired in provider policy). Inspect and commit only the intended managed policy diff before normalization. If already current, do not gratuitously reinitialize. No Biome opt-in, new frontend dependency, SDK or unrelated policy change. Retain repository-wide C# `dotnet autoformat normalize` at clean checkpoint before final affected validation, inspect actual diff, no mandatory repeat or idempotence.
- Before substantive completion or blocked handoff, inspect actual session report and generate Markdown/JSON review artifacts for the identifiable native session as documented in WORKBENCH.md. Transfer sanitized attempt-specific copies to G:/My Drive/Transfer/YADG-M0024 along with original required graphics outputs. If own session cannot be identified, inspect combined report locally and disclose uncertainty; never export unrelated sessions or choose arbitrary latest. Do not fabricate runtime exit; report can precede exit. No mandatory transfer on routine pause. Preserve local raw store and manual historical events. Trace/format failure policy is as reconciled in WORKBENCH.md; normal hook gaps or fingerprint-only records do not in themselves block completion.
- Preserve all 13 original IDs; DOC-02 covers actual Workbench outcomes under this amended contract. No added product acceptance ID, new validation framework, additional product tests or broad documentation sync. No planner trace obligation. All graphics requirements and review artifacts remain unchanged.

## Completion note (2026-12-07)

**State:** implementation complete on the existing PR branch. Code and focused verification checkpoint: `e71a2651a7d8361dfbd36c019d056cf44ef9334b`; completion note added in the final PR commits. All 13 original obligations were reconciled; no planning authority or DiagramForge pin changed.

**Validation:** `dotnet autoformat init` migrated the retired managed IDE0004/IDE0005 severity entries in a separate policy commit. `dotnet autoformat normalize` completed at clean agent-owned checkpoints; inspected mechanical diffs and retained M0024 implementation/test formatting separately, leaving the pinned DiagramForge checkout unchanged. Final focused suite passed **19/19**. Final `./eng/validate.ps1` passed: **242/242** integration tests, pinned fixture provenance checks, and repository hygiene. The strict `./eng/pack.ps1 -OutputPath artifacts/M0024/package-final` verifier passed for the isolated `Yadg.1.2.0.nupkg`; an isolated local tool install successfully previewed fixture F, including embedded Heroicons data. Package inspection confirmed the expected DiagramForge, Heroicons and Liberation Fonts notices, no bundled font binaries and no separate DiagramForge dependency.

**Review outputs:** actual CLI-rendered A–G SVGs, dark E, packaged-tool smoke SVG, and real representative DOCX/PPTX packages are in `G:/My Drive/Transfer/YADG-M0024`. The integration test verifies each Office package contains the same SVG bytes as standalone rendering. The source fences produced expected visible recovery/routing diagnostics: D and F report protected-content crossings; E reports width recovery; G reports style, missing-cell, size, icon, bar and degenerate-loop recovery. These outputs are for planner visual review. This host did not complete local SVG or Office visual inspection.

**Known limitations and deferred qualification:** routing obstacle checks use conservative axis-aligned decorated-element bounds. They do not yet provide fine-grained table row/cell obstacle diagnostics or complete collision checks between paths, labels, port labels and markers; label-to-content intersections are warned and semantic paths/labels remain visible. Distinct coincident endpoint identities, visible unrelated junction pass-throughs and collinear edge overlap now warn, with authored waypoints retained. The renderer does not claim glyph-precise collisions or global-optimal routing. Broad installed-tool, platform and Office compatibility qualification remains deferred to release as specified.

**Workbench outcome:** the installed `dotnet-autoformat` and `agenttrace` commands were available. Codex hook status reported absent (`0/8` registered). `agenttrace sessions` listed only YADG-M0022 and M0023, both ending before this attempt. The documented `agenttrace report --all` fallback is unsupported by this installed CLI (`--all` unrecognized; `--session` required); local Markdown reports for both listed candidates were inspected and neither covers this attempt. No attributable M0024 session or JSON export exists. No session was arbitrarily selected, unrelated reports were not transferred, and no lifecycle events were fabricated. A sanitized trace limitation note was transferred with the review artifacts.


## A2 — Layout and connection corrections (2026-12-07)

**State:** ready for correction, subject to the separate operator prerequisite below. **Review baseline:** `cb919575976cb7c1e79304ae07241b6ece617a7b` (PR #34). Accepted A1 handoff: `ec0fb98e6e9e6400cb9e7bcc3b2d1325a91089e0`. Preserve the original milestone, A1, implementation completion note, 13 obligation IDs, resource provenance, fixtures, and valid previous verification. This amendment repairs the reviewed implementation against the existing graphics contract; it does not change the DSL, visual design, public integration boundary or dependencies. It explicitly resolves the irrecoverable first-attempt trace gap and narrows corrective verification.

### A2 scope and authority

The binding native-graphics specifications remain authoritative, especially native-graphics-layout.md, native-graphics-connections.md, native-graphics-theme.md and native-graphics-corrections.md. Use the existing implementation and M0024GraphicsTests; do not reconstruct planning research. The four findings below are concrete violations of already accepted behavior (not a request for a new layout or graph engine). Review observed the actual A–G and dark-E SVGs; transferred SVG and Office package checksums matched the manifest, and both Office packages contained byte-identical embedded SVG. Previous focused 19/19, aggregate 242/242 and isolated package smoke were implementation-reported. Do not equate these prior results with verification of changed renderer code.

### F01 — Preserve ordered content and allocate final height (high; AC-04)

In GraphicsRenderer.cs at review baseline, Arrange separates GraphicMarkdown and GraphicChild (around 2400), places all Markdown before child directives (2600–2835), and ResizeBoxHeight only changes Height (3327–3340). Actual A has equal lower card heights but unequal footer positions. Repair the ordered composition and final arrangement; the existing GraphicNode.Content already preserves source order.

- Measure direct Markdown runs as ordered internal blocks/leaves interleaved with explicit children; do not move text, tables, divider or footer past a child. Use the existing typography/table algorithms and documented gap accounting (parent gap between direct stack/card blocks; paragraph/list gaps only in their documented scope). No double charging, reordering or invented visible space.
- Keep width-first measurement and existing track allocation. After natural heights are measured at actual arranged widths, apply parent slot heights top-down, including row/grid stretch of cards and nested rows. Distribute positive remaining height in stack/card to direct grow spacers by weight with max-height redistribution, then reposition all later blocks, table rows, child boxes and descendant anchor coordinates. Keep unused surplus at bottom if no eligible grow spacer remains. No height-to-width dependency, no topology change. Preserve fixed/max-capped alignment, natural table rows and primitive defaults. Merely resizing the outer rectangle is not sufficient. Reuse an ordered measured-content representation or equivalent local mechanics; do not add special footer semantics.
- Focused oracle: use reference A unchanged, assert both lower card outer bottoms coincide and both Total text baselines coincide (within ordinary numeric tolerance), with the divider below the table and spacer before the footer. Add a deterministic mixed-content fixture with text before and after a child, e.g. stack/card containing paragraph, explicit spacer or visible shape, divider and final paragraph; assert increasing actual y coordinates in authored order. Use the existing weighted fixed-stack test and a stretched row/grid card contrast, with no width/height changes caused by adding an edge. Test capped grow redistribution if not already covered by the same fixture.

### F02 — Honor orthogonal routes and complete normalized scoring (high; AC-06)

At baseline RouteConnection (4630–4750) and DirectCompatible (4875–4888) admit a nonaligned diagonal direct candidate; A exhibits diagonal branches despite default orthogonal mode. Stub caps, final-leg scoring, and the complete degenerate-via prepended square are also missing.

- Orthogonal direct candidates only for aligned endpoints with compatible outward normals; straight mode remains a literal straight polyline through via points. Keep the existing five bounded leg candidates and stable order, no new search. Cap nominal endpoint stubs to half positive separation along facing parallel normals, and to a closer outward first/last waypoint where applicable, exactly per connections specification. Junctions have no stub.
- For each leg score the normalized accumulated prefix (including source stub; append target stub and actual target for the final candidate before normalization/scoring). Arrival is scored only when actual target is present, including via routes. Without via compare the complete eligible direct and stub routes using the same normalized score. Preserve passage through every via coordinate in authored order; collinear subdivision may not change score. Score endpoint-normal violations, immediate reversals, distinct protected obstacles, Manhattan length, bends, then enumeration order. Recheck final route for normal violations and reversals; warn when fallback is needed. No diagonal default route, no automatic rerouting by moving nodes.
- Apply binding coincident-endpoint rules: no-via zero-area closed route becomes the specified square; explicit degenerate-via prepend the complete source-returning square, THEN the original route starting at that same source, not a shortcut from the fourth square vertex to the first later waypoint. Retain the existing atomic-retrace discriminator for explicit via, preserve nondegenerate authored loops and distinct semantic identities. Markers and bounds are evaluated after recovery.
- Focused oracle: inspect the actual centerline segments of A (all horizontal/vertical; preserve three declared edges and junction), retain aligned direct test, test close facing endpoints (e.g. separation 6, nominal 8 -> stubs <=3), an outward close via point (stub <= distance), and an explicit degenerate retrace via route (square closes at source, then original waypoint passage). Compare normalized scores or resulting geometry for collinear subdivision and collision-free vs colliding L routes using small deterministic rectangles. Do not require a particular arbitrary aesthetic route or global optimum. Where checking centerlines, omit terminal markers in the fixture to avoid trim geometry obscuring the routing oracle.

### F03 — Complete protected geometry and intersection diagnostics (high; AC-06)

RouteCollisions (4952–4991) iterates only ID-indexed boxes, compares element IDs to endpoint strings, and filters to a subset of decorated nodes. SegmentEnters (4994–5016) rejects diagonal segments outright. Label/marker checks are partial. D/F warnings cannot establish their correctness. The existing contract permits conservative axis-aligned bounds, not omission of ordinary protected content or false collisions from strict enclosing containers.

- Build a stable list of protected rectangles from the final arranged tree, including unnamed decorated elements, visible Markdown/text/table content and primitives. Keep the anchor lookup separate from obstacle identity. Resolve each endpoint to its actual selected geometry (whole element, table row/cell or junction) and its enclosing chain. Strict enclosing decorated containers of nested endpoints are not obstacles for that edge; their other descendants remain protected. Count a maximal unrelated decorated subtree once, not its parent plus children. Ordinary layout-only containers/spacers are not solids. Selected whole table uses its wrapper; selected row/cell uses actual arranged rectangle, with unrelated rows/cells protected (including relevant other cells in selected row for cell endpoint); no wrapper false positive. Use stable synthetic obstacle identities for unnamed items and actual row/cell coordinates in diagnostic text. Endpoint boundary contact alone is allowed, inward penetration is not. Preserve authored endpoints and route, warn rather than silently move them.
- Use general segment/rectangle interior intersection (parametric clipping or equivalent), with consistent finite-coordinate tolerance and stroke extent as required by the existing conservative-geometry contract. Handle horizontal, vertical and diagonal segments; tangency alone is not interior penetration. Use the same obstacle selection for routing score and final route diagnosis; one count per distinct obstacle across all route segments. Do not apply a blanket exclusion of endpoint elements or table contents.
- Evaluate connection labels, named port labels, endpoint markers and junction/port dots against protected content and other labels/markers; warn for paths crossing unrelated labels, unrelated visible junction pass-through and distinct collinear overlaps, including diagonal routes. Intentional incident endpoint contact is not an unrelated collision; ordinary edge crossings are allowed. Use stable source order and named endpoints/row/cell or source locations for warnings. No glyph-precise collision engine, automatic label search or new routing dependencies. Keep recoverable content visible in normal and YOLO.
- Focused oracle: unobstructed outer-row connection out of an enclosing card (no false wrapper/ancestor collision) vs interior cell endpoint with line through another cell (warning identifies actual cell); diagonal straight edge through an unnamed visible text/card (warning) vs touching a boundary only (no interior collision). Include unobstructed/obstructed L alternative check and a small overlapping-label/unrelated-path case to establish the required cross-geometry diagnostics. F should retain its actual cell endpoint and ordered corridor waypoints; inspect D and F regenerated diagnostics against their geometry rather than preserving old warning counts.

### F04 — Paint order and final visual bounds (medium; AC-06 / AC-07)

Render currently draws all content before DrawConnections (249–284); DrawMarker/DrawNamedAnchors/DrawConnectionLabel (5050–5290) and junction drawing omit some actual extents and label geometry, and canvas expansion is not consistently diagnosed. Use the existing theme and connection geometry contract, not a new presentation design.

- Separate stable paint layers: backgrounds (including cell fills), connector strokes, content rules/borders/native text and icons, then endpoint/junction/port markers and measured labels. Preserve source/child ordering within each relevant layer. No opaque label backing over unrelated text. Existing SVG passive validation and semantics remain. Do not flatten native text, introduce raster art or change the light/dark palette.
- Use the resolved marker dimensions and stroke, with terminal-segment reduction and warning if needed; trim centerline consistently with final marker geometry (open arrow retains tip, diamond trims to back, filled arrow to base, circle to near side). Where both markers share an insufficient terminal segment reduce proportionally rather than invert or erase the connection; preserve both endpoint coordinates. Use actual painted extents, including bounded miter and marker stroke, not an arbitrary symmetric extent that invents overflow. Compute straight label arc lengths/tangents using Euclidean segment lengths, orthogonal lengths coincide; place labels using the specified normal and projected half extents, named port label outward by its projected half extent + gap and tangential clearance. Evaluate final geometry for F03.
- Union actual final stroke, marker, point radius and label bounds with arranged canvas; include negative origins, preserve composition size/coordinates and warn when connection geometry exceeds arranged root. Ordinary in-canvas edges do not warn for overflow. Do not clip or shrink content; no second layout pass. Preserve finite round-trip numeric output, deterministic bytes and passive SVG.
- Focused oracle: one fixture with a connector crossing visible text and an exterior junction/port label; inspect SVG element order (stroke below text, markers/labels above), actual measured label/mark extents contained in expanded viewBox and overflow warning. Contrast in-canvas connection (no expansion warning), and short double-marked segment (no reversed trimmed stroke). Existing marker-kind, loop, no-edge composition and light/dark geometry tests remain valid.

### Verification and artifact refresh

Use existing M0024GraphicsTests focused checks during development; add lasting deterministic regression cases for the above findings, sharing fixtures where sensible. Use actual SVG geometry/content and diagnostics, not merely render success or pixel goldens. No new test infrastructure. At clean authorized checkpoint run repository-wide `dotnet autoformat normalize` and inspect actual diff. No mandatory repeated run or idempotence; the A1 editorconfig migration is already complete and must not be repeated gratuitously. Run `./eng/validate.ps1` once after final correction/formatting because the shared rendering path changes materially; do not rerun complete suites for individual edits.

Regenerate actual A–G and dark E using corrected CLI, plus one representative real DOCX and PPTX using the existing integration fixture path and same corrected SVG bytes (reuse existing embedding test). Compare semantic content, positions, relationships, warnings and visual bounds; no pixel equivalence, no new native Office matrix. The previous package/resource notice and isolated installed-tool evidence remains evidence of unchanged packaging/resource access, not of a corrected candidate. No repeat package build/install/smoke required unless correction changes packaging, resource loading or a material package-specific boundary; broad package qualification remains release-only. Preserve the previous package-smoke.svg as historical, not a new output from corrected code. No new dependencies, CLI features, unrelated refactoring, formatter-provider work or visual redesign.

Transfer corrected outputs to a new subfolder `G:/My Drive/Transfer/YADG-M0024/A2` (preserve first-attempt artifacts); include a short manifest with correction revision, commands, actual diagnostic summary, checksums and identification of reused evidence. Native desktop viewing is optional as originally agreed; disclose any unavailable viewer. Planner reviews actual regenerated SVGs. No requirement to fabricate screenshot/native rendering proof.

### Workbench entry, exception and exit (A1 retained except as explicitly amended)

The first attempt's completion note and transferred M0024-trace-review.md establish absent Codex registration (0/8), unsupported report --all and no attributable native session. Accept the missing trace of that historical implementation attempt as an explicit M0024-only limitation; it cannot be reconstructed. This does not waive trace evidence for A2 or future milestones and does not invalidate product verification solely because no trace exists. The root cause is not established by that note. Do not rerun original implementation for tracing, invent lifecycle records or export unrelated histories.

**Separate operator prerequisite before A2:** diagnose actual executable resolution and installed capabilities in the intended execution environment (Get-Command agenttrace/dotnet-autoformat, build-info for this specific discrepancy, report --all support and runtime hook status). Resolve via the previously authorized Workbench installation/upgrade workflow, not product edits. Confirm protocol-3 default launcher, M0043-or-later compatible capabilities, registration and normal trust for the selected runtime, and fresh read-only live field check showing native events in YADG's shared SQLite store. Only the operator performs actual upgrade, registration/trust and persistent PATH correction; no new Workbench milestone or manual environment setup. Do not begin A2 edits until this prerequisite has been demonstrated. If unavailable, report the concrete prerequisite blocker; do not silently select a different deployment or start manual fallback. This one-time diagnosis is not a new routine build-info requirement.

At entry use installed default commands and existing synchronized local skills, confirm selected runtime hook registration and operator field-check result. In hook mode no manual lifecycle or command/operation recording, no milestone trace key, no launch variables. Follow A1 and WORKBENCH.md throughout; recorder failure during an otherwise properly prepared session is reported once, authorized product work continues, and any material absence of required trace evidence prevents unqualified completion. Fingerprint-only is sufficient; do not change capture policy. Before final reporting inspect actual attributable native session, generate sanitized Markdown/JSON in the existing local report directory and transfer to the A2 subfolder. If attribution is uncertain inspect combined report locally, disclose uncertainty and do not transfer unrelated data. Runtime-exit callback may occur after report; do not manufacture a stop. No raw database transfer or planner trace requirement.

### Ledger and completion

Reopen AC-04, AC-06, AC-07, AC-11 and DOC-02 in the existing ignored local `.execution/M0024.md`; add amendment label A2 and actual correction outcomes, preserve all 13 original IDs and their exact meanings and the prior A1 progress/evidence. No added or superseded IDs. AC-01/02/03/05/08/09/10 and DOC-01 retain prior applicable evidence unless actual changes affect them (recheck smallest affected behavior; AC-09 embedding check is reused/rerun for new output). The tracked seed was correctly removed by the first attempt; do not re-add or commit it. If local ledger is unavailable in this worktree, recover the original seed from the accepted A1 revision via `git show ec0fb98e6e9e6400cb9e7bcc3b2d1325a91089e0:.execution/M0024.md` into the ignored path only, without overwriting existing state, and reconcile actual prior outcomes from the reviewed implementation/completion note and current source. Do not infer individual done statuses from an aggregate completion claim; mark uncertainty honestly and resolve it from existing evidence. Reconcile all effective IDs before COMPLETE.

Append an A2 completion note with actual focused and final validation, regenerated review artifacts and source revision, remaining limitations, actual trace outcome, and ledger reconciliation. Preserve the original implementation note as historical. No merge, release, actual Workbench installation/configuration, new validation framework, broad docs synchronization, or change to accepted graphics semantics.

### A2 completion note (implementation)

**Status:** complete on the existing PR branch. **Accepted correction:** `0f6eb11a58348f1f01a61a05be1a8993ec18f832`. **Implementation checkpoint:** `294e46f9ee7a6d53aec9193f2c8af7305a6bc6c2`; **post-normalization source revision:** `73371ac12386bea0c84cbda6ccfedb19355b423c`.

**Corrections:** F01 preserves mixed Markdown/directive order, reflows descendants and anchors after grow/max redistribution, and applies arranged row/grid heights to auto cards. It also paints the existing Markdown divider and uses its actual protected bounds. The unchanged A fixture now has equal lower-card outer bottoms and `Total` baselines; its divider is below the table and before the footer. Its three connection centerlines are orthogonal. F02 rejects diagonal direct candidates in orthogonal mode, caps facing and nearby-via stubs, scores normalized complete prefixes through the actual target, preserves via points and prepends a source-closing square to degenerate via routes. F03 collects final protected geometry for visible text, dividers, primitives and selected table regions; clips diagonal segments against obstacle interiors, counts distinct obstacles and diagnoses unrelated labels/paths. F04 paints backgrounds, connection strokes, content and overlays in stable layers, measures marker/label/port extents, proportionally reduces short double-marker trims, expands negative/positive viewBox bounds and warns on authored-root overflow.

**Focused verification:** `dotnet test tests/Yadg.IntegrationTests/Yadg.IntegrationTests.csproj --filter FullyQualifiedName~M0024GraphicsTests` passed **33/33** after normalization. New assertions cover actual A geometry and routes, mixed ordered content and capped grow redistribution, row/grid stretch with fixed-height contrast, facing and via stub caps, degenerate via recovery, a collision-free L choice, unnamed text and actual table-cell obstacles, stroke tangency, label/path overlap, paint-layer membership, short double markers, exterior port labels and viewBox expansion.

**Canonical validation:** `./eng/validate.ps1` passed **256/256** integration tests, M0012 fixture provenance/hash checks and repository hygiene. The real DOCX/PPTX insertion test passed and asserted that each package embeds the exact SVG returned by the corrected renderer; PPTX caption metadata was present. `dotnet autoformat normalize` ran once from a clean authorized checkpoint before final validation. It changed 39 of 49 selected C# files; the actual formatting diff was inspected and committed separately. No editor policy, Biome, dependency or DiagramForge pin change resulted. The previous A1 isolated package/resource verification was reused because A2 changed neither package nor resources; the historical package-smoke SVG was not presented as an A2 render.

**Review artifacts:** corrected A–G SVGs, dark E, actual `representative.docx` and `representative.pptx`, manifest, checksums and sanitized AgentTrace report/export are in `G:\My Drive\Transfer\YADG-M0024\A2`. Renderer diagnostics: A–D had none; E and dark E had three expected size-recovery warnings each; F had three expected width-recovery warnings; G had ten expected content/size recovery warnings, including its preserved square loop and visible bar/icon fallbacks. A's footer and routes were checked from SVG geometry; dark/light E geometry matched when paint colors were excluded. No desktop visual pass was performed; native viewing is optional in A2 and these outputs are supplied for planner review.

**AgentTrace:** the identifiable native Codex session was `codex:01a24f98-92c0-7d53-b590-eb3be5b54edb`. Its inspected snapshot covers 2026-12-07 13:14:18.0381060Z–14:35:07.1128538Z and contains 716 events, all hook-observed with zero manual events. It reports 159 paired commands, three command starts without an end, 198 operation starts and 196 ends, one start and no stop, and 01:01:55.857 of unattributed observation gaps. No paired command failure/interruption was reported. These are actual observation gaps; they are not treated as thinking time and no lifecycle events were manufactured. Sensitive command fingerprints were redacted in the transferred report/export; native session attribution and event counts were retained. No raw store or unrelated sessions were transferred. The accepted absence of the first implementation attempt's historical trace remains unreconstructed.

**Ledger and remaining limits:** all 13 original obligation IDs remain unchanged and reconciled as done in the ignored local `.execution/M0024.md`; A1 evidence and the original completion note remain intact, and the ledger was not committed. AC-09 embedding was rerun through the focused and canonical integration suites. AC-10 packaging/resource evidence was reused as permitted. No new dependencies or producer changes were made. Broader release qualification, consumer font substitution, Office visual fidelity and manual visual inspection remain outside this correction's verification.

### Final localized correction — short connection markers (2026-12-07)

**State:** closed complete on PR #34; not merged or published. **Review baseline:** `27004df94944a6e3b224f74646bd39a46515db17`. **Functional implementation:** `4bba7e623ed0989ff22f45fcbd62ae1b92ffa2d1`; **normalized tree:** `ce8bee16e8aa527c5b661a6114170a6e1e04cc3c`; **painted geometry assertions:** `6fb058bf9d560a7b4878df07f7109745395fcf0a`.

**Correction:** each connection now resolves start and end marker dimensions once before trimming or painting. The same reduced length/width drives line trimming, marker SVG geometry and returned visual bounds. When two markers share a short straight route, both are proportionally reduced while retaining both endpoint tips and positive connecting stroke. Circle radii are reduced with their diameters. `ShortDoubleMarkedConnectionKeepsBothEndpointsAndPositiveStroke` now inspects the painted diamond/arrow extents, checks that the visible path meets their reduced bases, and verifies proportionally reduced circle radii and matching path trims.

**Verification:** repository-wide `dotnet autoformat normalize` ran from a clean detached worktree at the functional checkpoint; 24 of 49 selected C# files changed. The actual diff was inspected as formatting-only; Biome remained unadopted and the DiagramForge pin was unchanged. The focused `M0024GraphicsTests` suite passed **33/33** on the normalized tree, including the final marker geometry assertions. Package installation and broad compatibility validation were not repeated. The corrected CLI re-rendered A–G and dark E locally; all eight SVG files matched the accepted A2 bundle byte-for-byte, so review graphics and representative DOCX/PPTX were not regenerated or overwritten.

**Trace:** the attributable native Codex session `codex:01a24f98-92c0-7d53-b590-eb3be5b54edb` was inspected through `2026-12-07T15:23:06.4022700Z`; the snapshot contains 837 hook-observed events and zero manual events. It reports 200 paired commands, three command starts without an end, zero paired command failures/interruption, 218 operation starts and 214 ends (six unmatched starts and two unmatched ends), two start events and no stop event, and 01:44:45.306 of unattributed gaps. No missing lifecycle or outcome event was manufactured. Sensitive fingerprints were redacted in valid JSON and Markdown copies transferred to `G:\My Drive\Transfer\YADG-M0024\Final-correction`; the snapshot includes earlier events in this same resumed native session. A2 review and trace evidence remain preserved.

**Retained limits:** the accepted absence of the first implementation attempt's historical trace remains unreconstructed. Broader release qualification, consumer font substitution and Office visual fidelity remain outside the focused correction verification.


## A3 — Native graphics in the shipped example workspace (2026-12-07)

**State:** ready for integration and example authoring, followed by planner visual review. **Accepted native graphics baseline:** `be87e0c8da5bab77a9102641cf136080bddb5424`. **M0022 merged baseline:** `36d7259bb48045d54c93c5ed514703b7685a249e` (PR #35). Owner requested extending the init example before release. This is a bounded expansion of M0024, not a new renderer feature or release milestone. Original M0024 implementation and A1/A2/final-marker evidence remain accepted for unchanged behavior. Reconcile main into the existing PR branch first as already instructed; do not merge either milestone away or force-push. Preserve M0022 authoring, CLI, runtime, generator, resources and tests, M0024 graphics and tests, and both completion histories. No wholesale ours/theirs conflict resolution. Review any main advancement before integrating.

### Authoring design

Extend the existing 11-chapter M0022 example, not the default minimal init. Chapter 10 (`examples/showcase/workspace/chapters/10-diagram-atlas.md`) already contains 22 DiagramForge kinds. Retain every one unchanged in content, ID and order. Append one new subsection, **Three paths to native SVG** (`#atlas-native-graphics-topic`), introducing a large data-bearing portrait-oriented graphic `#atlas-native-graphics`. This is a technical explanation of YADG's three independent graphic producers and their shared passive SVG embedding boundary, not a graph benchmark, measured usage distribution, or new architecture. Explain the three source forms, that all three yield validated static SVG pictures, and that surrounding document/deck content remains native/editable. The 22-kind bar is the actual atlas family-count distribution (10 Mermaid-compatible syntax kinds, 11 conceptual kinds, 1 wireframe kind), not adoption or performance. The ten native directive kinds are not ten diagram families. Keep table values truthful: build creates authored DOCX and editable PPTX; render/publish are optional DOCX-only operations; Writer provides PDF. Use existing light graphics theme, with independent explicit `graphics: { theme: light }` (ordinary YAML mapping is equivalent) in the example's `YADG.md`. Preserve the existing four DiagramForge theme resources/config and document the independent graphics theme. No custom theme file, new asset path, new parser features or renderer redesign.

The following reviewed **design seed** fixes content, relationships, hierarchy, scope and semantic figure IDs. It uses the implemented v1 constructs from the accepted A/F/E references and current grammar, but has **not been executed** by the planner. Treat dimensions, spacing, text wrapping and equivalent short wording as adjustable to obtain a warning-free, readable result at intended placement size. Keep the two shared junctions, three producer cards, quantitative bar with legend, two output cards with unequal tables and aligned footer treatment, and clear static-SVG limitation. Use exact two-space structural indentation, unique local IDs, and preserve the original source order. The intended result is a generous near-full-width portrait-page illustration with legible body/table text, clear lanes and no material clipping, overlap, unintended crossings or arbitrary empty spaces. A page may contain the heading/caption or they may be adjacent as pagination allows; do not alter global template geometry or invent a new page-placement feature. If needed, simplify wording or adjust authored width/gaps/typography rather than forcing small text or artificially expanding the page. A normal showcase must not deliberately demonstrate recovery errors.

```graphic {#atlas-native-graphics caption="Three paths to native SVG and native Office artifacts"}
version: 1

::: stack {width=720 padding=12 gap=40}
  ::: text {style=accent}
    # Three paths to native SVG
    Static vector figures within editable Office publications
  :::
  ::: row {gap=14}
    ::: card {#grid-path}
      ### Character grid

      Typed boxes and arrows

      `diagram`

      ::: spacer {grow=1}
      :::

      **Authored geometry**
    :::
    ::: card {#forge-path}
      ### DiagramForge

      Native semantic layout

      `diagramforge`

      **22 atlas kinds**

      ::: bar {max=22 segments="10:accent,11:updated,1:muted" height=12}
      :::

      10 syntax · 11 conceptual · 1 wireframe

      ::: spacer {grow=1}
      :::

      **Computed layout**
    :::
    ::: card {#native-path style=accent}
      ### Native graphics

      Markdown, data and cards

      `graphic`

      **10 directives**

      Explicit tracks, anchors and connections

      ::: spacer {grow=1}
      :::

      **Authored composition**
    :::
  :::
  ::: card {#svg-boundary style=accent icon=document-text}
    ## Shared SVG boundary

    Passive vector pictures · no external diagram executable

    Validated before native Office embedding.
  :::
  ::: row {gap=18}
    ::: card {#word}
      ## DOCX

      Native document text, captions and references

      | Operation | Result |
      |---|---|
      | Build | `YadgPreWords` |
      | Render | `YadgWords` |
      | Writer PDF | `YadgPdfs` |
      | Publish | Explicit destination |

      ::: spacer {grow=1}
      :::

      ---

      **Finalization is optional**
    :::
    ::: card {#slides}
      ## PPTX

      Editable text, tables and picture regions

      | Operation | Result |
      |---|---|
      | Build | `YadgPresentations` |
      | Review | Editable deck |

      SVG artwork remains a picture.

      ::: spacer {grow=1}
      :::

      ---

      **No DOCX renderer required**
    :::
  :::
:::

junction combine {x=forge-path.bottom y="forge-path.bottom svg-boundary.top"}
connect grid-path.bottom -> combine {end-marker=none}
connect forge-path.bottom -> combine {end-marker=none}
connect native-path.bottom -> combine {end-marker=none}
connect combine -> svg-boundary.top {style=accent}
junction split {x=svg-boundary.bottom y="svg-boundary.bottom word.top"}
connect svg-boundary.bottom -> split {end-marker=none}
connect split -> word.top
connect split -> slides.top
```

Add a **17th slide** after the existing text-grid image slide in `examples/showcase/workspace/slides/overview.md`, using the existing reusable `image` prototype (repeat selector `#image` is permitted by PRESENTATION-AUTHORING.md; generated figure IDs must be unique within the deck). Preserve all sixteen earlier slides and all prototype selectors. This is a landscape, presentation-scale companion, not a tiny copy of the large portrait graphic. Use the existing full-image region; no new native template shape or layout.

````markdown
# Three ways to create an SVG figure {#image}

```graphic {#slide-native-graphics caption="Three source forms, one SVG boundary"}
version: 1

::: stack {width=960 padding=12 gap=44 font-size=20}
  ::: row {gap=20}
    ::: card {#grid-path}
      ## Character grid

      Typed geometry

      `diagram`
    :::
    ::: card {#forge-path}
      ## DiagramForge

      Native layout

      `diagramforge`
    :::
    ::: card {#native-path style=accent}
      ## Native graphics

      Data and explicit composition

      `graphic`
    :::
  :::
  ::: card {#svg-boundary style=accent}
    ## Passive SVG

    ::: row {gap=30}
      ::: text {weight=1}
        **DOCX figures**
        Captions and references
      :::
      ::: text {weight=1}
        **PPTX pictures**
        Native slide regions
      :::
    :::
  :::
:::

junction combine {x=forge-path.bottom y="forge-path.bottom svg-boundary.top"}
connect grid-path.bottom -> combine {end-marker=none}
connect forge-path.bottom -> combine {end-marker=none}
connect native-path.bottom -> combine {end-marker=none}
connect combine -> svg-boundary.top {style=accent}
```
````

Use chapter 07 (`07-diagrams.md`) to explain three paths rather than two, with a link/reference to the new atlas section and a concise copyable `yadg graphics preview --source chapters/10-diagram-atlas.md --id atlas-native-graphics --workspace . --output atlas-native-graphics.svg` example (run in the extracted workspace; save any ad-hoc preview outside tracked sources). Revise the existing slide's diagram-path comparison table and wording to distinguish text-grid, DiagramForge, native graphics and local raster (not a fourth SVG producer). Reconcile workspace introduction, directly affected user-facing example descriptions and `examples/showcase/INVENTORY.md`: 22 DiagramForge kinds + one native atlas graphic, 16 layout selectors used in 17 slides, native graphics theme independent. Update literal reference/slide counts only from actual output, not guesses. Keep unrelated docs/research history unchanged. Update showcase README to distinguish original M0022 proof-derived templates and generator recipe scope from the current authored example. The committed Word/PPTX proofs, templates, provenance, generator recipe and generator code **remain byte-for-byte unchanged**. They are the approved M0022 template-design baseline, not a claim that the independent proofs contain the added source-only illustration; future proof redesign is separate. The generator enumerates only figures requested by its fixed recipes; no new proof figure request or generator extension is needed for ordinary init/build. Do not rederive a template or recreate a proof to add an authored figure. Existing Markdown paths are already explicitly embedded; preserve the finite resource list and packaging notices from both milestones.

### Additional obligations and local ledger

These are scope additions, not new requirements on the previous A2 correction. Preserve the 13 original IDs and their exact meanings; append these three IDs to the existing ignored ledger with the following exact outcome text and pending state. This table is the planner's seed transport for the existing local ledger; do not recommit the removed operational ledger. If missing, use the A2 recovery procedure and preserve prior reported outcomes without inventing evidence. Reopen affected AC-09 (composition/integration), DOC-02 (final evidence), and AC-10 only if merge resolution actually changes the established packaging/resource contract beyond combining the existing embedded resources/notices. AC-11's accepted original reference graphics remain accepted; no blanket re-render A–G required.

| ID | Material outcome | Status | Brief result / blocker |
|---|---|---|---|
| AC-12 | Extend the shipped example with a readable native-graphics atlas illustration and landscape companion slide, preserving all prior atlas examples, slides and proof-derived templates. | pending | |
| AC-13 | Verify the actual extracted mixed workspace strictly builds both formats with the new native SVG figures and provide actual review graphics and representative native consumption evidence. | pending | |
| DOC-03 | Reconcile the example's diagram guidance, theme explanation, capability inventory and historical proof/generator scope with the new authored content. | pending | |

### Verification and feasibility

Checked repository: M0022's exact embedded resources and extraction allowlist include YADG.md, chapter 07/10 and slides/overview.md; the existing template includes the full-image prototype. The M0022 focused init test already invokes the real built CLI and checks strict validation. Reuse/extend it narrowly to establish new embedded content, default minimal init unchanged, and actual presence of both native figures; preserve existing collision/rollback behavior and the 11 chapter paths. Do not add a new exhaustive embedded-file registry, new infrastructure or fake images. The M0022 and M0024 reports document the same Windows x64 PowerShell/.NET 10/Git/submodule, activated Word/PowerPoint and Writer/Impress and writable Transfer execution locus; native Codex trace is demonstrated. Planner checked source, not a live workstation or the new seed render. Bounded preflight: verify current SDK, clean branch/submodule, selected runtime hook readiness, and existing Office/viewer availability; if the intended review locus is unavailable report the precise limitation, do not claim a visual pass or provision software.

After resolving merge conflicts and adding content, run focused M0022/M0024 checks as needed. If C# changes in integration, normalize once from a clean authorized checkpoint with the existing repo-wide policy, inspect diff, no repeat/idempotence or editorconfig re-init. If content-only changes after prior integration normalization, no extra formatter run. Run canonical `./eng/validate.ps1` once on the final integrated tree; do not require a separate full suite before adding A3. Perform one actual clean disposable example extraction using the rebuilt CLI outside repository inputs, then strict check and mixed build. Verify both new figure IDs, 22 prior atlas kinds, 11 chapters, 17 slides and expected all-16 layout coverage, no source/picture placeholders, exact SVG embedded in the resulting DOCX and PPTX, no generated artifacts in initialized workspace before build. Preview both graphics with the actual CLI and matching workspace config, inspect actual SVG visual geometry and diagnostics. Verify no unintended warning for these authored seeds; distinguish any unrelated preexisting example warnings truthfully. Ensure the actual page/slide legibility, caption, aspect ratio and placement using one real Word or Writer finalized view (e.g. existing Writer PDF rendering and actual atlas page preview) and one real PowerPoint or Impress view of the new slide on the existing authorized interactive workstation. Select the least expensive available real consumer per format, no exhaustive Office matrix or proof generation. Reuse existing M0022/M0024 accepted evidence for unchanged prior artifacts, resources and embedding, not for new output. Final installed-package qualification is explicitly deferred to the upcoming release milestone: the asset bytes change, so previous exact package approval cannot qualify the future release. Do not run repeated packing/installation, external push or publication here.

Transfer actual new atlas and slide SVGs, generated DOCX/PPTX from the extracted example, the corresponding actual page/slide visual evidence, short manifest identifying source revision, diagnostics and checks, and sanitized attributable native trace report/export to `G:/My Drive/Transfer/YADG-M0024/A3`. Preserve A2/Final-correction and M0022 review bundles. No screenshots of hypothetical diagrams as evidence; normal viewer differences disclosed. Planner reviews actual graphic and target-placement evidence before acceptance. Follow A1/Workbench authority, native hooks only, no manual identity/lifecycle duplication, no new capture policy. Report any gaps and reuse the existing store. Material missing evidence prevents unqualified completion.

Append an A3 completion note with actual integration revision, validation, example and artifact/trace evidence, outstanding limitations, and ledger reconciliation. Status remains awaiting planner review until the new examples are reviewed. Keep M0024 on PR #34; no merge or release publication in this assignment. Original milestone/accepted correction history remains intact.

## A3 completion note (2026-12-07)

**State:** implementation complete; awaiting planner visual review. **Integrated main:** `36d7259bb48045d54c93c5ed514703b7685a249e` at merge checkpoint `e738c07`. **Normalized implementation revision:** `ed67f56d14b4695b5505b8ca13686e8e2df10393`. PR #34 remains open and unmerged.

The shipped example adds the authored `atlas-native-graphics` section and `slide-native-graphics` on the existing reusable image layout. It retains all 22 prior DiagramForge atlas kinds, all 11 chapters, the previous 16 slides and all 16 standard layout selectors (the image selector is reused), the M0022 proofs/templates, and the generator recipes. The new graphics theme is explicitly independent from the DiagramForge theme. No proof/template regeneration or generator recipe change was made.

After repository-wide `dotnet autoformat normalize` at a clean checkpoint, the actual diff was inspected. Mechanical changes were limited to `GraphicsRenderer.cs` and the two focused integration test files; the formatter also touched the pinned DiagramForge checkout, whose working tree was restored to its original pinned revision. No policy migration or Biome opt-in was needed. `./eng/validate.ps1` passed once on the normalized tree: 274/274 integration tests, M0012 fixture provenance/hash verification, and repository hygiene. The focused init-example regression verifies that the extracted content contains both figures and that their rendered SVG bytes are embedded unchanged in the DOCX and PPTX. The pre-normalization focused run also passed; no package installation or broad compatibility rerun was performed.

A clean 20-file `yadg init --example` extraction from the post-normalization Release CLI passed strict `yadg check` (11 DOCX sources, one DOCX template, one presentation, 67 references, no diagnostics), both native previews and mixed-format `yadg build`. The extracted atlas contains 22 DiagramForge fences and 11 chapter files; the deck has 17 slides. Atlas preview is 720 × 931.6 and the companion slide preview is 960 × 327; both emitted no diagnostics. The generated authored DOCX, Writer-finalized DOCX/PDF and PPTX contain the new graphics. LibreOffice Writer 26.8.3.1 produced a 27-page A4 PDF with the new atlas figure and caption on page 27. LibreOffice Impress 26.8.3.1 exported the 17-slide deck; the new graphics slide is page 12. The actual page and slide previews were inspected and are included with the SVGs and Office files in `G:/My Drive/Transfer/YADG-M0024/A3`, along with the source-revision manifest and SHA-256 list.

The workstation was locked during this run. The review bundle therefore contains real headless Writer and Impress output and rendered page/slide previews, but no interactive Word/PowerPoint/Writer/Impress inspection. This is disclosed for planner review; no interactive native-application approval is claimed.

The attributable native Codex session is `codex:01a24f98-92c0-7d53-b590-eb3be5b54edb`. Its sanitized review export contains 1,231 hook-observed events, zero manual events, and 361 paired commands (none reported failed/interrupted). At report time, four command starts lacked ends and two command ends were unmatched; the report also lists six unmatched declared MCP starts, three MCP ends and four file-patch starts. Combined observed coverage was 00:46:42.182, with 03:26:17.440 of unattributed gaps; no session-stop event was observed before report generation. The 728 sensitive command fingerprints were redacted from the JSON export and report; no raw store or unrelated session was transferred. The report identifies no recorder failure. These are observation gaps, not reconstructed failures. The prior accepted absence of the first implementation attempt's historical trace remains unreconstructed.

AC-09, AC-12, AC-13, DOC-02 and DOC-03 are reconciled as done in the ignored local `.execution/M0024.md`; the other original obligations retain their prior evidence and statuses. AC-10 remains done because main integration only combined the existing explicit resource list with the native graphics packaging/notices contract. Installed-package qualification, full release qualification and interactive Office review remain deferred. No merge or publication was performed; planner visual review is the remaining milestone gate.

## Final planner acceptance (2026-12-07)

**Outcome: Accept.** Reviewed integrated PR revision `4fc814a7b477a0f487a7365cd85b23af9d463530`, with implementation validation reported at `ed67f56d14b4695b5505b8ca13686e8e2df10393`. Owner approved the final Word document and authorized merging PR #34. A3's atlas and presentation graphic placement are accepted. The preceding A1, A2 and final marker correction evidence remains accepted; all sixteen effective obligations are reconciled on the basis of the reported local ledger and reviewed deliverables. The ignored local ledger was not directly accessible to the planner.

The reported canonical validation passed 274/274 integration tests; the extracted example strictly checked and built both formats, preserving the 22 DiagramForge atlas kinds, 11 chapters, 16 layout selectors across 17 slides, and proof/template/generator assets. Planner reviewed the actual review bundle, embedded SVGs, generated page/slide evidence and attributable native Codex trace. The implementation and Windows test outcomes were not independently rerun. The historical first-attempt trace absence remains an accepted limitation; later native recording is demonstrated. Real headless Writer/Impress rendering and owner visual approval are accepted for milestone closure despite the unavailable interactive workstation session. Exact integrated installed-package qualification and remaining release-level Office compatibility checks are deferred to release readiness.

No runtime changes are required for closure. Merge is authorized; package publication is not. Preserve the reviewed implementation and all historical completion evidence.
