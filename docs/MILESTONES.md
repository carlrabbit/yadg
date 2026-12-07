# Milestones

| ID | Title | State | Purpose |
|---|---|---|---|
| M0001 | Initial implementation substrate | complete | Establish the .NET solution, Office-independent authoring architecture, textual-tag OOXML proof, CLI/check path, and repository validation interface. |
| M0002 | Workspace and core document authoring | complete | Establish workspace-aware authoring, explicit section/content tags, structured Markdown blocks/inlines, global stable references, and multi-template DOCX output. |
| M0003 | Structured content authoring | complete | Add lists, generated tables, figures/assets, captions, and explicit float-like table/figure placement. |
| M0004 | References and Word document structures | complete | Add template-local front matter/prototypes, numbered captions, bookmarks/SEQ/REF fields, and semantic numeric references. |
| M0005 | LibreOffice renderer and finalization | complete | Add real LibreOffice field/index finalization, finalized DOCX/PDF artifacts, runtime isolation, renderer validation, and blocking artifact-quality review. |
| M0006 | Workspace values | complete | Add source-controlled scalar workspace values in `YADG.md` and inline template `{{value:<id>}}` substitution while preserving template-owned formatting. |
| M0007 | Prepared table row population | complete | Populate template-owned Word table body rows from semantic Markdown tables while preserving template presentation. |
| M0008 | External content producers and Mermaid diagrams | complete | Add a constrained external-process content-producer boundary and inline Mermaid fenced blocks producing PNG-backed semantic figures. |
| M0009 | Microsoft Word renderer and publishing | complete | Add real Microsoft Word finalization on Windows and explicit publication of finalized DOCX to a configurable/CLI-selected delivery path. |
| M0010 | Realistic document composition and template compatibility | complete | Prove application-produced Word/LibreOffice templates, add template-relative heading composition, and extend visible value substitution across Word stories. |
| M0011 | V1.0 release readiness | complete | Prepare and validate the YADG 1.0.0 .NET tool release line and its public documentation/release engineering. YADG 1.0.0 is released. |
| M0012 | V1.1 authoring ergonomics and template introspection | complete | Improve workspace bootstrap, Markdown policy, diagnostics/discovery, template presentation introspection, explicit YOLO resilience, renderer fallback, and generated-artifact lifecycle behavior. |
| M0013 | V1.1 release readiness | complete | Prepare the YADG 1.1.0 package, verify the complete installed CLI/authoring/YOLO surface, validate real Word/LibreOffice consumption, and bind release evidence plus human release review. |
| M0014 | Text diagrams | complete prerequisite | Add built-in character-grid diagrams with vector rendering, conservative box layering/occlusion, and opt-in auto-detection for unlabeled/`text` fences. M0015 execution requires M0014 to be complete, reviewed, and merged. |
| M0015 | V1.2 release readiness | complete — HR-M0015-01 approved 2026-12-01 for candidate `f840e7f2165cadc3de5d9d448dd6c03b76453500` (package SHA256 `86532A19…E762B`); not published | A1 candidate `f840e7f2165cadc3de5d9d448dd6c03b76453500` (package SHA256 `86532A19…E762B`) approved; preserve exact package, reconcile existing ledger, then complete. No publication. |
| M0016 | Canonical Markdown links and configured Word references | complete | Preserve authored words in semantic fragment links, add workspace-wide generated reference display backed by real template caption prototypes, and validate real Word/LibreOffice plus packed-tool behavior. |
| M0017 | Markdown core completeness and Markdig tables | complete | Support Markdig pipe/grid tables and common Markdown blocks while preserving template-owned Word semantics; validate real renderers, packed-tool use, and blocking artifact review. |
| M0018 | Template-based editable PowerPoint presentations | complete | Author editable PPTX slides from Markdown and prepared prototypes while preserving the established DOCX contract; both Office-origin validation paths and blocking artifact review are complete. |
| M0019 | Unified authoring pipeline and cross-format consistency | complete | Harmonize DOCX/PPTX Markdown policy, values, Mermaid production, YOLO recovery, direct and selected authoring; prove real Office and installed-tool consumption and blocking artifact review. |
| M0020 | Shared SVG box diagrams in PowerPoint and complete authoring guides | complete | Reuse the shared character-grid SVG in PPTX image regions; add user guides, native-origin validation, installed-tool consumer evidence and blocking artifact review. |
| M0021 | Embedded DiagramForge and retirement of external Mermaid | COMPLETE (A4) — canonical validation 215/215 on f381f69; owner accepted the unobserved interactive Ctrl+C check as residual risk; merged, not released | Add a fork-backed pinned source dependency and native DiagramForge vector diagrams in DOCX/PPTX; retire Mermaid; verify Office and installed-tool integration. |

| M0023 | Workbench planning-extension adoption and pilot | complete (A1) — planner review accepted; 223/223 tests passed | Adopt scoped Autoformat, central persistent AgentTrace across worktrees, skills and extension registration; independent composition review pending. |
| M0024 | Native declarative graphics | complete (PR #34; not merged) | Add an Office-independent declarative SVG producer for Markdown-oriented graphics, with preview, DOCX and PPTX integration; final short-marker geometry correction and focused verification complete. |

Milestone implementation starts from the active milestone document and its explicitly listed authority.
