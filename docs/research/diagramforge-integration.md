# Research — DiagramForge integration and source dependency ownership

Status: retained historical research and current architectural rationale; implementation completed in M0021 (A4). Initial spike observations below are historical, not current validation obligations.

Initial research verified: 2026-11-29. Disposition updated: 2026-11-30.

Current authority: [DiagramForge specification](../specs/DIAGRAMFORGE.md), [maintenance workflow](../engineering/DIAGRAMFORGE-WORKFLOW.md), [architecture](../ARCHITECTURE.md) and [engineering](../ENGINEERING.md). [M0021](../milestones/M0021-diagramforge.md) is completed implementation history.

## Post-implementation disposition

M0021 is merged to main. The fork's `yadg` integration branch was established; at the 2026-11-30 audit its HEAD, parent gitlink and pin JSON agreed on the initial tested revision. Build through ProjectReference, dependency packaging, native SVG consumption and isolated installed-tool checks were reported successful. Canonical validation was reported 215/215 at A4; actual interactive Ctrl+C delivery remained unobserved and was accepted as residual risk. See the completion note for provenance and limitations.

A3 replaced the initial broad native-validation proposal with compositional verification: validate the new SVG producer and existing embedding boundary, reuse prior consumer/caption/reference evidence and check materially new SVG features only. The dedicated M0021 human gate was withdrawn; do not reconstruct it from the historical research below. Future pin updates follow the maintenance workflow, with changed-contract verification and separate release-readiness policy. Initial native layout limitations remain observations at that revision; recheck when relevant.

## Question

Can YADG adopt DiagramForge for its 80/20 authoring model, including unreleased wireframe support, with a small operational footprint and a credible maintenance exit strategy? Which dependency transport best supports simultaneous work on YADG and DiagramForge?

## Context and scope

YADG already authors DOCX and PPTX from prepared templates and supports two diagram paths: deterministic character-grid geometry rendered internally as SVG (M0014/M0020) and Mermaid through a configured external process producing PNG (M0008/M0019). The user prefers native DiagramForge syntax and a single semantic engine, and accepts retirement of the external Mermaid contract because there is no established YADG user base. The box engine remains complementary. Research covers the tested upstream revision, source architecture, distribution, themes and integration/maintenance choices; it does not certify native Office compatibility or reproduce confidential spike content. This is selective adoption of valuable discussion and spike evidence, not a chat transcript.

## Evidence

| Evidence/provenance | Version/date | Establishes |
|---|---|---|
| Internal DiagramForge spike, PR 134 (private source retained outside public YADG; installation script and completion report reviewed) | 2026-11-28 | Reported successful CLI pack from exact upstream revision and repeated SVG generation; 3 wireframes + 10 semantic diagrams + 12 theme/layout/conceptual experiments + 7 dark-theme/short-label variants = 32 SVGs. XML parse/root/namespace validation and byte-identical repeated runs on the tested host. Human visual review still open. |
| [Pinned upstream source](https://github.com/jongalloway/DiagramForge/tree/74b555cf60e1ea485e050a78f319ad225ea02d81) | 74b555cf60e1ea485e050a78f319ad225ea02d81 | Observed core project, renderer, native parser registration, build settings, license, source tree. |
| [Library project](https://github.com/jongalloway/DiagramForge/blob/74b555cf60e1ea485e050a78f319ad225ea02d81/src/DiagramForge/DiagramForge.csproj), [renderer](https://github.com/jongalloway/DiagramForge/blob/74b555cf60e1ea485e050a78f319ad225ea02d81/src/DiagramForge/DiagramRenderer.cs), Directory.Build.props, Directory.Packages.props | same pin | net10.0; MinVer 8.0.0 private build dependency, no runtime package references in core. DiagramRenderer.Render(string, Theme?) returns SVG and selects native parser; warning callback. Source frontmatter theme > parsed diagram theme > caller-supplied theme > default. |
| [MIT license](https://github.com/jongalloway/DiagramForge/blob/74b555cf60e1ea485e050a78f319ad225ea02d81/LICENSE) | same pin | Modification and redistribution permitted subject to retaining copyright/license; no warranty. |
| YADG main 1d3342e136b5b7fb65bd9357ae25d26d416ed23f: MarkdownDocumentParser, PresentationMarkdownParser, Workspace, Program, PresentationAuthoring, WordAuthoring, AssetValidation, eng/validate.ps1, eng/pack.ps1 and M0019/M0020 specs | 2026-11-29 | Existing SVG product/placement in both formats; external process/PNG contracts are separate and threaded through workspace and direct/selected paths; existing SVG dimensions/packaging logic is narrower than arbitrary DiagramForge output. YADG already packages its own project references as a .NET tool. |
| [Owner fork](https://github.com/carlrabbit/DiagramForge), connected GitHub repository, branches and commit inspection | 2026-11-29 | Initially 404; after owner created fork, confirmed parent jongalloway/DiagramForge, exact pin readable and main at same SHA, connected read/write permissions. Dedicated yadg branch not yet present. |

Evidence classes: source reads and repository responses are observed; spike execution outcomes are reported by the spike's implementer, not rerun by this planner; maintainability and integration estimates are inferred; current execution-host credentials and package/Office interoperability are unverified.

## Findings

### Diagram capabilities and limits

The spike used a self-packaged CLI version 1.1.1-wireframe.74b555cf, because the then-released 1.1.0 did not contain the necessary wireframe functionality. This does not imply 1.1.0 is still the newest public release indefinitely. All 32 outputs technically rendered in the spike. The library at the tested pin registers Mermaid, Conceptual DSL and Wireframe DSL parsers by default. Mermaid support is a subset, not a drop-in full Mermaid implementation; preserve native input rather than promising full compatibility. The spike demonstrates architecture/block/flow, sequence/class, conceptual pillars/chevrons, wireframes, custom themes. It does not prove pixel-perfect appearance or arbitrary syntax support.

The internal A4 planning note identifies fixed 192x100 image placeholders with one-line centered text and no automatic label wrap at the tested pin, a very wide nine-column overview without native grid primitive, and unreliable alignment of row actions. A2 architecture/block comparison uses surrogate service/block shapes rather than confirmed native named ports. These are native engine limitations, not YADG bugs. Candidate future fix: wrap labels using the existing text measurement and ensure consistent layout/writer sizing; regression tests should cover long and short labels and overflow. No upstream change authorized in M0021. Revalidate these limitations after a pin update.

### Dependency options and decision evolution

| Approach | Benefits | Costs / assessment |
|---|---|---|
| External DiagramForge CLI | Process isolation, independent installation | Separate tool installation/version contract, process errors, temporary paths; unnecessary for this dependency-free .NET library. Rejected for YADG. |
| Official NuGet package | Conventional versioning and restore | Tested wireframes not present in the spike's release; would defer capability and impede active upstream fixes. Could reconsider if requirements change. |
| Fork + self-packaged NuGet | Immutable binary artifact, ordinary restore semantics | Fork synchronization + package build/version/hash/feed lifecycle + integration restore; a second artifact boundary on every source change. Initially recommended, then rejected after the user's challenge. |
| Upstream submodule | Exact source pin, source-level debugging | No independent control over upstream availability or local fixes. |
| Fork + pinned Git submodule + ProjectReference | Exact commit, immediate cross-project edits/build/debug, independent maintenance, no custom feed | Requires recursive checkout, remote access at acquisition, gitlink discipline and nested MSBuild/MinVer integration validation. Selected. |
| Vendor source into YADG | Self-contained repository | Loses clean upstream sync boundary unless separately managed; unnecessary initially, a possible later consolidation path. |

The decisive observation is that the fork is needed for local maintenance regardless of whether NuGet or a submodule transports the source. Packaging every fix adds an avoidable iteration and distribution mechanism. For a small .NET tool that builds both projects together, the submodule's Git lifecycle is more economical. User explicitly asked whether fixes can be committed inside the submodule and pushed to the fork before advancing the parent gitlink: yes. Use a branch inside submodule (default checkout detached), test both projects, publish the submodule commit, merge into long-lived fork branch, checkout the accepted commit, update parent gitlink, push with recursive check. Upstream updates are explicit fetch/merge and validation, not floating branch tracking. Gitlink points to an exact commit; .gitmodules URL is the fork. Never force-push away published integration history.

### Maintenance and retirement

The pinned core library tree contains approximately 681,286 bytes (~665 KiB) of source/project content and more than 80 C# files, with separate parsers (Mermaid, conceptual, wireframe), semantic models, default layout engine (per-family partial classes), SVG renderer/writers, abstractions and built-in icons/sanitization. There is no runtime NuGet dependency in that core project. These are observed tree/project facts, not a measured porting experiment.

If upstream stops development, keep the same fork, pin and direct reference; no immediate migration. Local layout/parser repairs stay in the separate engine. If consolidation is worthwhile later, import the entire library project with namespace/license/history (and useful tests) and replace submodule transport without changing document syntax. This is qualitatively low effort compared with selective extraction of closely connected parser/model/layout/rendering subsystems (medium–high) or rewriting the engine (high); not an implementation estimate in hours. Avoid merging into YADG's character-grid engine: it preserves explicit geometry rather than calculating semantic graph layout.

### YADG integration implications

Use one explicit diagramforge fence (native content dispatch) and keep diagram; retire the legacy Mermaid fence and producers root rather than maintain redundant engines or silently redirect sources. Use existing figure IDs, captions, references, SVG parts and PPTX typed image-region geometry. Native internal styling belongs to DiagramForge; workspace JSON can serve as native theme default, native source overrides remain native. Office templates retain document presentation and placement. No generic external SVG authorization. Generated SVG validation must account for legitimate native defs/gradients/markers and ensure passive self-contained output. Reuse shared service boundary without merging ASTs.

## Initial uncertainty (historical, before M0021)

- Fork existence, parent, exact revision and connected read/write permissions now verified. Implementer's credential and dedicated integration branch still require routine preflight/setup; no need to change the dependency decision.
- Direct library compilation in the parent/submodule context, nested central package management/MinVer, dependency closure and MIT notice inside the final tool package require verification; CLI packing in the spike does not prove this.
- Native Office SVG rendering (especially richer defs/gradients/icons/text, aspect ratios and fallback behavior) is untested for DiagramForge. Existing M0020 proves box SVG only. Native Word/Writer/PowerPoint/Impress checks and human artifact review are justified.
- Native DSL/theme support may evolve, and the reported layout limitations may have been fixed upstream. No claim about latest release state is needed for the exact initial pin.

## Initial implications and authority promotion (historical)

| Conclusion promoted | Authority path | Status |
|---|---|---|
| One semantic engine, explicit fence, preserved box engine, retirement/migration rules | M0021 architecture and acceptance | promoted to ready contract |
| Fork, submodule, pinned SHA, ProjectReference, clean pack and independent ownership | M0021 dependency workflow | promoted to ready contract |
| Native theme semantics, SVG validation, Office and installed-tool checks | M0021 authoring and validation | promoted to ready contract |
| Ongoing normative architecture/spec/engineering documentation | Active DiagramForge spec, architecture and maintenance workflow | implemented; synchronized after M0021 |

## Revalidation triggers

Reassess when the pin changes, an adequate official release makes transport choice worth reopening, fork access changes, .NET SDK/MinVer/package behaviour changes, a new Office SVG incompatibility appears, or native layout limitations affect actual authoring. No periodic review requirement.

## Retention

Keep this research because the spike provenance, source-dependency trade-off reversal and exit rationale would otherwise need reconstructing from a private PR and conversation. The implementation contract stands independently. Do not copy private source, screenshots, names or generated SVGs into public YADG.
