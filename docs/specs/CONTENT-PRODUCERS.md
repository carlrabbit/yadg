# External Content Producers Specification (Retired)

## Status

Retired by M0021. This document is kept so existing links resolve. It no longer describes behavior.

- The external content-producer boundary, the `producers` configuration root, the `mermaid` fence and external process execution were removed in M0021.
- The embedded [DiagramForge](DIAGRAMFORGE.md) producer replaced the external Mermaid integration. [Character-grid diagrams](TEXT-DIAGRAMS.md) and [native graphics](NATIVE-GRAPHICS.md) are separate built-in SVG producers; none require external diagram execution.
- `producers` (even empty) and `mermaid` fences produce explicit migration errors in strict and YOLO mode. There is no compatibility alias and no automatic translation.
- M0026's passive SVG fence and local SVG image input are validated assets, not external content producers; they do not restore process execution or the retired `producers` configuration.

Migration: replace a compatible fence label with `diagramforge {#id caption="..."}` keeping the ID and caption, remove the `producers` root, run `yadg check`, and adapt unsupported native Mermaid syntax manually.

Historical M0008 and M0019 decisions remain in the milestone records and in git history.
