# Native graphics v1

**Status:** Accepted M0024 v1 contract (merged PR #34).

New built-in passive SVG producer, separate from DiagramForge and character-grid text diagrams. Author owns composition, topology, content and semantic endpoints; renderer owns measured geometry and content-preserving presentation recovery. Exactly ten directive kinds. No new dependency, external data, computed values, arbitrary SVG/CSS or auto graph layout.

Read together: [grammar](native-graphics-grammar.md), [layout](native-graphics-layout.md), [connections](native-graphics-connections.md), [theme and typography](native-graphics-theme.md), [primitives](native-graphics-primitives.md), [integration and resources](native-graphics-integration.md), and [binding design corrections](native-graphics-corrections.md). The last document supersedes conflicting earlier wording. The existing ordinary Markdown, DiagramForge, text diagrams, template placement, rendering/publishing and CLI contracts remain applicable except for explicit M0024 extensions. Historical research is not operative.

[Reference corpus](../research/native-graphics-references/README.md) contains design inputs; actual output quality must be verified, not inferred from manually authored SVGs.

## M0027 status

M0027 adds two discrete leaves (`waterfall` and `timeline`), an opt-in final canvas inset (`canvas-inset` and theme `canvasInset`) and the layout and label fixes that go with them. The authoritative rules are in [native-graphics-primitives.md](native-graphics-primitives.md) (leaves), [native-graphics-grammar.md](native-graphics-grammar.md) (syntax and applicability), [native-graphics-theme.md](native-graphics-theme.md) (inset) and [native-graphics-layout.md](native-graphics-layout.md) (sizing). The user guide is [../user/NATIVE-GRAPHICS.md](../user/NATIVE-GRAPHICS.md).
