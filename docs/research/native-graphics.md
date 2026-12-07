# Research — Native composition graphics

Status: retained planning research, 2026-12-06. Selective adoption of the documentation-graphics discussion and repository investigation. Not an implementation contract. Companion: [Graphics language design draft](native-graphics-grammar.md).

## Question and motivation

How can YADG produce rich, author-controlled documentation graphics without turning DiagramForge into a different product or requiring authors to position every SVG primitive by hand?

The documentation exercise produced 125 diagram sources in 45 documents. Reported technical rendering success did not imply visual success: the owner's review found many trivial/low-density illustrations, curved connecting arrows, overlapping labels, and region headings colliding with the first sequence message. Those observations concern that exercise, not a reproducible benchmark of every diagram type. The original source documents and rendered review artifacts are not included here.

Subsequent deliberately information-rich, manually composed SVG sketches used a synthetic credit portfolio in a fictional beaver economy (Señor Bibernetto). The owner explicitly liked the new visual direction. The sketches showed:
- concrete Contract/Leg/Cashflow instances with attributes, dates, amounts and hierarchy;
- an interest workflow with actual record tables, source revisions, calculation rules, intermediate results and aggregation;
- before/after record values and the affected processing path, with selective semantic highlighting.

This is evidence of a desired presentation and information model, not evidence that a new DSL or engine already produces it. Synthetic illustrative data can be used publicly; no confidential project data is needed.

## Observed repository evidence

Verified at YADG main `138895e3711df9087e23141cef0b45af1e42f6e3`, with DiagramForge pinned to `cbb84ee62df8c9680a6d1b597d388b18c7b6e862`.

| Evidence | Finding |
|---|---|
| [Current DiagramForge contract](../specs/DIAGRAMFORGE.md), [text diagrams](../specs/TEXT-DIAGRAMS.md), [structured content](../specs/STRUCTURED-CONTENT.md) | Existing explicit figure fences, local-only passive SVG, common figure identity/placement and DOCX/PPTX integration. The character-grid renderer already demonstrates author-controlled geometry. |
| [DiagramForgeAdapter.cs at inspected revision](https://github.com/carlrabbit/yadg/blob/138895e3711df9087e23141cef0b45af1e42f6e3/src/Yadg.Core/DiagramForgeAdapter.cs) | Native source is passed to the embedded renderer; generated SVG is validated before figure consumption. No external process is needed. |
| [DiagramForge native README](https://github.com/carlrabbit/DiagramForge/blob/cbb84ee62df8c9680a6d1b597d388b18c7b6e862/README.md) | Class members, multiplicity, block spans/composite blocks, wireframe cards and rows, architectural ports, and numerous diagram families already exist. Mermaid support is a subset. |
| [Node](https://github.com/carlrabbit/DiagramForge/blob/cbb84ee62df8c9680a6d1b597d388b18c7b6e862/src/DiagramForge/Models/Node.cs), [NodeCompartment](https://github.com/carlrabbit/DiagramForge/blob/cbb84ee62df8c9680a6d1b597d388b18c7b6e862/src/DiagramForge/Models/NodeCompartment.cs), [Label](https://github.com/carlrabbit/DiagramForge/blob/cbb84ee62df8c9680a6d1b597d388b18c7b6e862/src/DiagramForge/Models/Label.cs) | Model supports compartments and label typography, particularly for classes. These do not establish native arbitrary Markdown table/layout composition in graph nodes. |
| [Class commerce fixture](https://github.com/carlrabbit/DiagramForge/blob/cbb84ee62df8c9680a6d1b597d388b18c7b6e862/tests/DiagramForge.E2ETests/Fixtures/mermaid-class-commerce.input) | Richer class models and orthogonal routing are already expressible. Poor authoring examples are not necessarily missing engine capabilities. |

Prior integration research: [DiagramForge integration](diagramforge-integration.md). Revalidate native limitations when the pin changes. The sequence fragment fix and routing follow-ups belong to the fork's separate maintenance workflow, not this capability.

## Alternatives and owner direction

| Option | Assessment |
|---|---|
| More sophisticated DiagramForge authoring | Useful for ordinary diagrams; insufficient as the sole answer to freely composed, data-bearing graphics. |
| Extend Mermaid or DiagramForge block/flowchart dialect | Could expose more node compartments but would couple composition-language evolution to an unrelated grammar and fork maintenance. Owner rejected extending Mermaid; retain DiagramForge for plain diagrams and UI mockups. |
| Handwritten SVG / general SVG source import | Maximum freedom, but verbose coordinates, difficult edits and layout maintenance. General file-backed SVG is not currently enabled; can be considered independently. |
| Native YADG composition language | Preferred direction: author controls relative layout and relationships; renderer measures text, sizes containers, arranges elements, resolves anchors and emits passive SVG. Complements rather than replaces other renderers. |

Owner direction accepted in discussion on 2026-12-06: native DSL; SVG; no automatic graph layout; Markdown-oriented authoring; DiagramForge remains important. Initial design accepted as starting point, with further grammar extensions to design. Do not equate this agreement with acceptance of every detailed grammar or an implementation authorization.

## Design implications

- Information richness is the goal, not box count. Composition needs nested containers, structured text, tables, properties/metrics, selective highlighting and explicit connections.
- Author determines ordering, grouping, layout tracks, spans and endpoints. Renderer calculates geometry from content and constraints; graph topology never repositions elements.
- Prefer actual Markdown for existing text/table semantics; introduce dedicated directives only for layout, styles, anchors and connections. Keep language passive, static, compact and diffable.
- Separate composition model, parser, layout (measure/arrange), routing and SVG writing. Keep Office dependencies out of the graphics core. Reuse existing validation and embedding, not a second document writer.
- Theme and named styles provide consistent typography/color/spacing; local overrides allow meaningful emphasis. Do not invent CSS or arbitrary code execution.
- Stable local element IDs and figure IDs are separate namespaces. Owner refinement (2026-12-06): recoverable presentation issues must generate actionable nonblocking warnings in ordinary strict mode. Preserve authored information and permit layout growth rather than fail on cosmetic issues; reserve errors for ambiguity, unsupported/invalid source semantics and unsafe/unproducible output. See [layout recovery](native-graphics-layout.md#content-preserving-recovery-and-diagnostic-policy). Do not silently drop content or infer missing relationships.
- Reference visuals must guide the grammar and implementation. An accepted target SVG is not a generated snapshot. Evaluate actual renderer outputs at document scale, including real consumer compatibility when materially new SVG features warrant it.

## Open investigations

1. [Consolidated grammar](native-graphics-grammar.md) now defines the parser boundary, lexical rules, element/attribute matrix, Markdown subset, icon token, declarations and diagnostics; retain companion [layout](native-graphics-layout.md) and [connection](native-graphics-connections.md) algorithms. Existing Markdig 0.38.0 pipelines inspected; graphic-only structural scanner plus focused Markdig pipeline proposed, no global extension or library upgrade. Actual AST/native output unverified; preview/integration and bounded implementation planning remain.
2. Text measurement, font resolution, line breaking and Office rendering compatibility: [typography candidate research](native-graphics-typography.md) compares managed and native options, licensing, font policy and SVG text versus outlines. Owner favors precomputed restricted-font metrics and native SVG text for English/German. A local same-font advance comparison (136 cases, mean absolute relative error 0.23%, max +4.78%, no underestimates in sample) supports the approach. resvg geometry APIs reviewed, retain only optional development use; earlier librsvg probe also retained. No runtime/native dependency selected. Exact data provenance and static metric resource are prepared; consumer fidelity and wrapping/spacing verification remain open.
3. [Theme and styling draft](native-graphics-theme.md) proposes palettes, role patches and JSON customization. [Product integration design](native-graphics-integration.md) proposes single-file preview, explicit producer dispatch, config/diagnostics and shared SVG validation, existing DOCX/PPTX embedding, exact Heroicons candidate and data-only metrics packaging. Font metrics and complete independent Heroicons resource prepared and accepted; runtime integration, packaging and rendering verification remain open. See [resource preparation](../../eng/graphics/README.md).
4. [Reference design catalog](native-graphics-references/README.md): paired authored source and independently designed SVG targets; actual native rendering and realistic baseline implementer feasibility before milestone readiness.
5. [Visual primitive research](native-graphics-primitives.md): owner approved Heroicons only, retain original notices, independent direct upstream resource, no DiagramForge reliance, standalone/heading/inline icons. Lucide and Tabler retained as later candidates. No custom icons; separate SVG primitive deferred. Owner accepted basic geometric shapes and proportional bars, with proposed concrete sizing and out-of-range behavior; compose badges, annotations and qualitative timelines using existing elements. Other later possibilities include reusable parameterized components, local data binding, charts and direct SVG import.

No new renderer, milestone, package, dependency, guide upgrade or existing product authority is introduced by this research. The operative implementation contract will be promoted into normal project authority once material decisions are resolved. Existing diagram contracts remain in force. Revalidate on material changes to Markdown parsing, SVG consumer policy, renderer pin, font/runtime dependencies or reference quality requirements.
