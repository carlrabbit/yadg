# Native graphics v1

**Status:** Accepted M0024 v1 contract (merged PR #34).

Built-in passive SVG producer, separate from DiagramForge and character-grid text diagrams. Author owns composition, topology, content and semantic endpoints; renderer owns measured geometry and content-preserving presentation recovery. The current native grammar has twelve directives: ten original kinds plus waterfall and timeline. User-supplied raw SVG is a separate image input, not a native directive. No new dependency, external data, computed values, arbitrary SVG/CSS or auto graph layout.

Read together: [grammar](native-graphics-grammar.md), [layout](native-graphics-layout.md), [connections](native-graphics-connections.md), [theme and typography](native-graphics-theme.md), [primitives](native-graphics-primitives.md), [integration and resources](native-graphics-integration.md), and [binding design corrections](native-graphics-corrections.md). The last document supersedes conflicting earlier wording. The existing ordinary Markdown, DiagramForge, text diagrams, template placement, rendering/publishing and CLI contracts remain applicable except for explicit M0024 extensions. Historical research is not operative.

[Reference corpus](../research/native-graphics-references/README.md) contains design inputs; actual output quality must be verified, not inferred from manually authored SVGs.

## User-authored SVG figures (M0026)

Markdown may contain a passive user-authored SVG figure:

````text
```svg {#figure-id caption="Optional caption"}
<svg xmlns="http://www.w3.org/2000/svg" width="240" height="100" viewBox="0 0 240 100">...</svg>
```
````

The language is exact lowercase `svg`. The ID is optional and, when present, follows the stable figure-ID grammar; the caption is optional. An ID-less svg fence is anonymous: it renders at its source position and is not selectable or listed. Metadata is read from the actual opening fence line. The body is preserved literally and is not subject to workspace value substitution or rendering. It is embedded as native SVG in DOCX and PPTX using ordinary figure placement and dimensions. PPTX uses the caption or ID as accessibility text and does not add a visible caption.

User-authored SVG uses the existing shared passive-SVG validation and embedding boundary. YADG rejects malformed XML, DTDs, active content, external resources and `xml:base`; it does not assess graphic correctness, visual quality, complexity, feature selection or consumer rendering compatibility. Validated source is embedded without rewriting or normalization beyond UTF-8 decoding.

SVG features and styling remain author-owned. The shared validator checks only its existing passive-content boundary and intrinsic dimensions needed for native embedding.

An ordinary Markdown image may also refer to a local `.svg` file. Its path follows source-relative workspace containment rules and may not traverse reparse points. Its bytes are read once, validated and reused for native embedding without SVG-specific resource limits. PPTX uses image alt text as accessible text and does not require an SVG file ID. SVG is fatal when missing or unsafe in both strict and YOLO authoring; existing PNG/JPEG recovery behavior is unchanged.

## M0027 status

M0027 adds two discrete leaves (`waterfall` and `timeline`), an opt-in final canvas inset (`canvas-inset` and theme `canvasInset`) and the layout and label fixes that go with them. The authoritative rules are in [native-graphics-primitives.md](native-graphics-primitives.md) (leaves), [native-graphics-grammar.md](native-graphics-grammar.md) (syntax and applicability), [native-graphics-theme.md](native-graphics-theme.md) (inset) and [native-graphics-layout.md](native-graphics-layout.md) (sizing). The user guide is [../user/NATIVE-GRAPHICS.md](../user/NATIVE-GRAPHICS.md).
