# Native graphics v1

**Status:** M0024 target contract; not a claim of existing runtime support.

New built-in passive SVG producer, separate from DiagramForge and character-grid text diagrams. Author owns composition, topology, content and semantic endpoints; renderer owns measured geometry and content-preserving presentation recovery. Exactly ten directive kinds. No new dependency, external data, computed values, arbitrary SVG/CSS or auto graph layout.

Read together: [grammar](native-graphics-grammar.md), [layout](native-graphics-layout.md), [connections](native-graphics-connections.md), [theme and typography](native-graphics-theme.md), [primitives](native-graphics-primitives.md), [integration and resources](native-graphics-integration.md), and [binding design corrections](native-graphics-corrections.md). The last document supersedes conflicting earlier wording. The existing ordinary Markdown, DiagramForge, text diagrams, template placement, rendering/publishing and CLI contracts remain applicable except for explicit M0024 extensions. Historical research is not operative.

[Reference corpus](../research/native-graphics-references/README.md) contains design inputs; actual output quality must be verified, not inferred from manually authored SVGs.
