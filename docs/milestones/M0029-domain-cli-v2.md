# Milestone — Independent document and presentation domains (YADG 2.0)

**ID:** M0029
**State:** draft
**Type:** migration

## Implementation responsibility
Own delivery of the whole milestone. Use the condensed planning context to reason independently, investigate and adapt technical recommendations with evidence. Explain consequential deviations. Ask the owner only for unresolved product intent or authorization; no live planner or vendored guide reading is needed.

## Goal
One CLI and workspace, independent document and presentation authoring domains, explicit artifact declarations and operational CLI/configuration parity. Owner explicitly authorizes breaking CLI/config compatibility for 2.0; no aliases, dual schema or automatic migration. Existing Markdown and template semantics are protected except the explicitly authorized JSON template metadata migration. Root operations delegate document first, presentation second; no cross-domain transaction.

## Architecture and invariants
Authority: AGENTS.md, docs/ENGINEERING.md, docs/engineering/WORKBENCH.md, docs/specs/{CLI-CONTRACT,AUTHORING-EXPERIENCE,CROSS-FORMAT-AUTHORING,PRESENTATION-AUTHORING,RENDERING,PUBLISHING,AUTHORING-RESILIENCE,TEMPLATE-STYLES,TEMPLATE-PRESENTATION,WORKSPACE-VALUES}.md and native-graphics-integration.md. This milestone supersedes conflicting CLI/config/discovery/publication rules only. Preserve passive SVG and asset containment, native editable Office structures, template preservation, strict/YOLO truthfulness, cancellation, stream/exit codes, Office-independent authoring and pinned DiagramForge.

Observed baseline 5e7eae5b415ea0acd61dfd487e253ba6438b31da: Program.cs registers root and direct handlers separately, WorkspaceLoader.Load recursively enumerates Markdown, excludes declared presentation sources, merges all document sources and renders figures before template validation. Publisher enumerates only YadgWords and its reserved list omits YadgPresentations. Word and Presentation already reference Core independently. Prefer extracting domain application services from Program.cs, a shared typed configuration resolver, common safe staging/copy helpers; keep existing Word/Presentation generators, no generic artifact framework or duplicated parser. Core must not depend on either domain; no domain-to-domain references; CLI composition only. Do not rename assemblies merely for symmetry. Parse only effective explicit source lists, reuse parsed inputs within an operation where semantics and settings permit; no persistent cache. Unassigned Markdown/templates are never opened or validated. Same source may explicitly be assigned to both domains, interpreted independently.

### Command contract
Root check/build/publish delegate configured domains in document then presentation order; render delegates document only. Skip absent domains, fail if no applicable configured domain; stop on first failure/cancellation, retain prior committed domain outputs. Domain check/build/publish, document render, all accept --workspace or --config (mutually exclusive), --id for domain selection, and relevant options below. Root accepts --workspace/--config and shared relevant options, not --id or per-artifact template/source/output overrides; no subprocess. Root --publish-path applies to both configured domains. Root check --list lists effective selected inventory as well as validating. Domain check --list equivalent. Explicit domain operation with absent domain fails unless complete standalone inputs supplied.

Keep init, graphics preview, template repair, debug cancellation. Move Word-only inspect styles/template under document inspect styles/template; no legacy alias. Keep format-dispatched template repair as shared utility, with extension determining domain. No presentation render. Help/version/debug do not read configuration.

### Schema and resolution (planner design)
Owner decision: JSON is the sole YADG-owned configuration grammar. Retain YADG.md with existing exact --- front matter delimiters, optional BOM and human-facing Markdown body; explicit --config is a plain JSON object with the identical workspace schema. Require integer root version: 2 in configuration payloads; no YAML or v1 compatibility. A marker without front matter may retain empty/default configuration semantics, but cannot supply artifacts. Example:

```json
{
  "version": 2,
  "document": {
    "artifacts": [
      {"id":"report","template":"YadgTemplates/report.docx","sources":["chapters/intro.md","chapters/design.md"],"output":"report.docx"}
    ],
    "render":{"renderer":"libreoffice"},
    "publish":{"path":"Published/Documents"}
  },
  "presentation": {
    "artifacts":[
      {"id":"briefing","template":"YadgTemplates/briefing.pptx","sources":["slides/intro.md"],"output":"briefing.pptx"}
    ],
    "publish":{"path":"Published/Presentations"}
  },
  "defaults":{"yolo":false,"verbose":false}
}
```

Use built-in System.Text.Json, no additional dependencies. Extract container payload separately from parsing. Parse once into JsonDocument; reject malformed JSON, non-object roots, duplicate properties recursively, comments, trailing commas and invalid version globally; case-sensitive keys and strict JSON types, no scalar coercion. Bind and validate only applicable sections after structural parsing. Shared existing values/markdown/diagrams/graphics/references roots retain semantics (references document only); values remain single-line strings. Do not retain custom YAML parsers.

DOCX template metadata also migrates to JSON with integer root version 2. Preserve visible {{yadg:frontmatter}} and {{/yadg:frontmatter}} marker paragraphs, extraction of logical paragraph text, removal of controls, prototype discovery and style defaults when metadata absent. JSON schema retains styles.headings (string keys 1–9), styles.lists (unordered/ordered), styles.generatedTable/caption/codeInline/blockquote/codeBlock and prototypes.figureCaption/tableCaption/unorderedListItem/orderedListItem, all selectors string values. Reject unknown keys, wrong nesting/types and duplicate properties; malformed metadata remains fatal in strict and YOLO. Share JSON parsing/diagnostic infrastructure with workspace config but keep distinct semantic binders. Migrate template writers, repair/inspection consumers, shipped binary templates and fixtures. Do not add PPTX metadata or Markdown-source front matter. Preserve DiagramForge native source front matter and existing JSON theme contracts unchanged.

Domain artifacts ordered nonempty sequence when declared; unique case-sensitive IDs within domain, unique output basenames case-insensitively per domain, extension appropriate. Sources ordered nonempty explicit local paths, no glob/discovery; duplicate resolved source within artifact invalid. Workspace and explicit-config artifact paths anchored to workspace/config directory respectively; CLI paths caller-relative except workspace publication path retains workspace-relative semantics (explicit config publication relative to config directory). Theme paths remain config-relative. Effective authoring root is workspace/config directory, or existing direct-mode root calculation for standalone; preserve asset and linked-path restrictions. Configured template/source paths must remain inside effective root. Global JSON syntax/version/duplicate-property errors affect all commands reading it; validate only applicable sections/keys and selected artifact values, but validate domain IDs/output collision metadata for all declared artifacts. Other domain semantic errors must not block targeted operations. Shared settings validated only when consumed.

CLI explicit > operation/domain config > defaults. Source override replaces entire ordered list; explicit false must override true (support --yolo false/--verbose false etc via parser). Omitted options do not inject parser defaults ahead of config. --id selects one configured artifact; domain check/build template/source overrides allowed only with single selected artifact (one declaration or explicit id); output override only build, same selection rule. Configured output is basename; CLI override in configured mode is basename in owned output dir; standalone build output explicit path. No configured artifacts plus complete CLI inputs permits standalone check/build without ambient config; if --workspace/--config explicitly supplied, load it, never silently fallback from invalid config. Without explicit locator, complete standalone inputs use direct mode ignoring ambient marker; otherwise load current workspace. Standalone check requires template and source; build also output. A config containing artifact declarations alone is sufficient for check/build. No implicit source discovery.

Operational options inventory: check list/yolo; build yolo; render renderer/renderer-path/yolo/verbose; publish publish-path; check/build id/template/source and build output. Config equivalents: domain check/build/render/publish mappings with id (default selection), yolo/verbose where supported, check.list, render.renderer/rendererPath, publish.path; template/sources/output via artifacts. Shared defaults yolo/verbose only for operations accepting them. Domain operation mapping overrides shared defaults; explicit CLI overrides both. Root orchestration honors each domain defaults; root check/build yolo and check list override both; root render same as document. Locator/help/version are invocation controls, not persisted settings. Add config equivalents for utility commands: root init mapping example/format; templateRepair mapping path/output/dryRun/component/layout/columns; graphicsPreview mapping source/output/id; document.inspect mapping template (optional). Utility --config explicit only, --workspace where already supported; init may use explicit config outside target, never read target marker to bootstrap; repair and preview retain direct isolation, no implicit ambient config. Utility paths from explicit config directory, CLI caller-relative. Repair input positional becomes optional when configured; preserve dry-run/output incompatibility and no overwrite. Init --format document|presentation|all (default document), --example optional, config same keys; generate appropriate minimal starter or corresponding subset of existing full example, mixed full example retains all capabilities. No new template design or markup. Inspection uses declared document templates or explicit template, no PPTX inspection requirement. No configurable debug wait or help/version.

### Outputs and downstream
Keep existing owned directories YadgPreWords, YadgWords, YadgPdfs, YadgPresentations. Configured document build emits one intermediate per artifact output basename; presentation emits final PPTX. All-artifact build stages and replaces only its domain owned extension set after success; selected build replaces only selected output; failure preserves prior bytes. Direct build writes only requested path atomically and never overwrites protected inputs. Document render consumes existing intermediate files, never parses source or builds. Selected render processes selected basename, preserves siblings; all render replaces owned finalized DOCX/PDF sets using existing renderer behavior. Preserve Word/LibreOffice selection/fallback and PDF availability; selected render removes stale PDF for that selected basename only when successful renderer produces none. Publish copies existing finalized DOCX and available corresponding PDFs, and PPTX for presentation; never builds/renders/parses Markdown. Selected publish only selected artifact; all publish only declared outputs, missing required DOCX/PPTX fails, absent PDF allowed. No stale unrelated output publication; per-file atomic replacement, no destination pruning, preserve unrelated files. Reject destination within any owned output/template directory (including PPTX), input aliases and linked escapes; preflight collisions in effective destination before copying. Root publication may share destination where names do not collide. Downstream commands read only required config metadata; explicit publication destination does not require authoring settings or sources to be valid. Preserve cancellation checkpoints and no misleading success.

## Scope and exclusions
CLI, config, DOCX metadata grammar migration, domain orchestration, publication, initialization, affected tests/scripts and direct docs. No Markdown dialect markers/extensions, new authoring features, presentation rendering/PDF export, separate packages, release publication, machine provisioning, broad unrelated refactor or native template redesign.

## Acceptance and material obligations
- **AC-01:** Domain commands and root delegation, help and exit semantics.
- **AC-02:** Schema v2 named artifacts, explicit ordered sources, domain isolation.
- **AC-03:** Complete operational parameter parity and precedence.
- **AC-04:** Document check/build with selected and full result ownership.
- **AC-05:** Presentation check/build with selected and full result ownership.
- **AC-06:** Document render selection and protected output handling.
- **AC-07:** DOCX/PDF/PPTX publication and destination safety.
- **AC-08:** Independent domain architecture and shared infrastructure.
- **AC-09:** Initialization and complete example.
- **AC-10:** Inspection, repair and graphics preview configuration parity.
- **AC-11:** Regression and discriminating process/fixture verification.
- **AC-12:** Shared dependency-free JSON parsing and workspace/direct payload migration; strict structural validation and domain-specific binding.
- **AC-13:** DOCX JSON metadata migration preserving style/prototype/control behavior; migrate template producers and consumers.
- **DOC-01:** Update operative specs, direct user docs, examples and migration notes.

## Execution obligation ledger
**Ledger:** `.execution/M0029.md` — planner-seeded and tracked. Preserve every obligation ID and reconcile progress before completion. Review artifacts remain untracked.

## Validation
Use existing tests/Yadg.IntegrationTests and eng/validate.ps1 on authorized Windows x64 .NET 10 worktree. M0021CliContractTests, M0019FocusedTests, M0022FocusedTests, M0026RepairCliTests and prior authoring/renderer tests are relevant; migrate old invocations/fixtures, do not delete behavioral assertions just to obtain green. Run actual CLI process with disposable fixtures and inspect exit/stdout/stderr, generated Open XML content and sentinel bytes. Key discriminators:
- Mixed workspace with invalid unrelated Markdown and broken presentation config: document check/build succeeds, presentation fails; reverse domain case; root first domain commits then second fails; unrelated file not read (use invalid/unsupported source and inventory, instrument read boundary if needed). Two documents with different sources and same shared source verify no cross-contamination, ordered content and correct template/output.
- Same artifact via workspace, explicit config and standalone CLI produces equivalent semantic package content (not byte identity); explicit config ignores invalid ambient marker; list replacement and explicit false override true; config-only invocation works; invalid v1 and conflicting locator/selection produce documented failure classes.
- Seed old outputs and unrelated sibling files; selected build/render preserves siblings, full build removes stale owned extension only, failing/cancelled operation preserves previous output. Root and domain use same operation behavior. Use existing deterministic cancellation seam rather than new timing harness.
- Publish real synthetic finalized DOCX/PDF/PPTX bytes with missing/invalid authoring source and stale unrelated output; verify exact copied bytes, no authoring/renderer activity, selected scope, reserved destination rejection including YadgPresentations, prior destination preserved on failure/cancel. Test actual render with existing representative LibreOffice fixture and Word renderer boundary regression tests; reuse native consumer evidence where generation unchanged.
- Init each format and full example; check/build generated mixed workspace with actual Office-independent authoring; inspect native text/table/image relationships with existing fixture assertions. Verify utility config-only and CLI override cases, dry-run no mutation and direct preview isolation. Check help surface including moved inspection and removed legacy options. Review project references and shared operation call sites.
- Verify JSON workspace/direct equivalence, malformed/duplicate/wrong-type/version rejection, old YAML rejection, inactive domain semantic isolation; DOCX metadata with split runs, multiple paragraphs, style/prototype bindings and control removal, missing metadata defaults, malformed metadata strict/YOLO rejection, repair/inspect and generated templates. Preserve native DiagramForge source front matter verbatim.
- Run canonical eng/validate.ps1 after formatting; update affected engineering/release fixture invocations for v2, retain historical evidence as historical. No new CI or formal human gate. Defer installed package and broad real Office consumer matrix to 2.0 release readiness; do not defer actual changed render boundary.

**Feasibility:** documented Windows x64 local implementer, .NET 10, existing PowerShell validation, pinned submodule, Office/LibreOffice installations and existing Workbench skills; baseline latest Luna or Haiku. Planner inspected source and scripts, not live workstation. Initial preflight confirms SDK, submodule, existing renderer and Workbench; missing mandatory real renderer or formatter blocks corresponding completion, no provisioning. Existing architecture and fixtures make this a reversible coherent migration; implement in internal slices, keep source changes on authorized branch. No shared production data mutations.

## Operational instructions
Follow docs/engineering/WORKBENCH.md: native trusted Claude Code/Codex hooks, no manual duplication or assigned keys; confirm installed tools/skills. Report recording failure once and continue; inspect actual attributable session, sanitized report/export under C:/AgentTrace/YADG/reports and transfer to G:/My Drive/Transfer/YADG-M0029; disclose uncertainty, never export unrelated histories. No unsupported-runtime fallback without planner resolution. Commit clean agent-owned checkpoint, run repository-wide dotnet autoformat normalize, inspect diff, then final validation; no policy migration, no repeat gate, no submodule pin changes. No installation, environment changes or Hygiene/Biome. Material missing trace evidence or failed required formatter blocks unqualified completion.

## Documentation
Update operative CLI/config/authoring/render/publish specs and directly affected README/user guides, example assets/config, engineering scripts and release fixtures; describe manual migration and breaking changes. Historical milestones remain historical. Release/version packaging qualification separate.

## Completion note
Planning amendment: owner selected JSON across YADG-owned configuration surfaces. Readiness remains draft pending remaining planning review findings; no implementation authorized yet.
