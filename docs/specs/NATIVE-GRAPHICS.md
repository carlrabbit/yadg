# Native graphics v1

**Status:** Accepted M0024 v1 contract (merged PR #34).

New built-in passive SVG producer, separate from DiagramForge and character-grid text diagrams. Author owns composition, topology, content and semantic endpoints; renderer owns measured geometry and content-preserving presentation recovery. Exactly ten directive kinds. No new dependency, external data, computed values, arbitrary SVG/CSS or auto graph layout.

Read together: [grammar](native-graphics-grammar.md), [layout](native-graphics-layout.md), [connections](native-graphics-connections.md), [theme and typography](native-graphics-theme.md), [primitives](native-graphics-primitives.md), [integration and resources](native-graphics-integration.md), and [binding design corrections](native-graphics-corrections.md). The last document supersedes conflicting earlier wording. The existing ordinary Markdown, DiagramForge, text diagrams, template placement, rendering/publishing and CLI contracts remain applicable except for explicit M0024 extensions. Historical research is not operative.

[Reference corpus](../research/native-graphics-references/README.md) contains design inputs; actual output quality must be verified, not inferred from manually authored SVGs.

## User-authored SVG figures (M0026)

Markdown may contain a passive user-authored SVG figure:

````text
```svg {#figure-id caption="Optional caption"}
<svg xmlns="http://www.w3.org/2000/svg" width="240" height="100" viewBox="0 0 240 100">...</svg>
```
````

The language is exact lowercase `svg`. The ID is required and follows the stable figure-ID grammar; the caption is optional. The body is preserved literally and is not subject to workspace value substitution or rendering. It is embedded as native SVG in DOCX and PPTX using ordinary figure placement and dimensions. PPTX uses the caption or ID as accessibility text and does not add a visible caption.

User-authored SVG is accepted only within a bounded passive subset: UTF-8, at most 2 MiB, depth 64, 20,000 elements, intrinsic dimensions at most 16,384 px, and the explicit element and attribute allowlist in `UserSvgValidator`. Unsupported markup, external or active references, CSS, scripts, event handlers, animation, and invalid XML are rejected without stripping or rewriting. This subset does not change validation or accepted inputs for YADG-generated SVG producers.

An ordinary Markdown image may also refer to a local `.svg` file. Its path follows source-relative workspace containment rules, and its bytes are read and validated once before native embedding. SVG is fatal when missing or unsafe in both strict and YOLO authoring; existing PNG/JPEG recovery behavior is unchanged.
