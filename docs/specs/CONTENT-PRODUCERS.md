# External Content Producers Specification (Retired)

## Status

Retired by M0021. This document is kept so existing links resolve. It no longer describes behavior.

- The external content-producer boundary, the `producers` configuration root, the `mermaid` fence and external process execution were removed in M0021.
- Diagrams are now rendered in process by the embedded DiagramForge library. The authority is [DIAGRAMFORGE.md](DIAGRAMFORGE.md).
- `producers` (even empty) and `mermaid` fences produce explicit migration errors in strict and YOLO mode. There is no compatibility alias and no automatic translation.

Migration: replace a compatible fence label with `diagramforge {#id caption="..."}` keeping the ID and caption, remove the `producers` root, run `yadg check`, and adapt unsupported native Mermaid syntax manually.

Historical M0008 and M0019 decisions remain in the milestone records and in git history.
