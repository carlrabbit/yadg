# Diagrams and themes {#diagrams}

YADG offers two distinct ways to author diagrams. The built-in text-grid engine uses the typed character canvas as layout authority. DiagramForge interprets native diagram descriptions and computes layout. Both provide SVG figures for native Office authoring.

## The character grid

With auto-detection enabled, a strong complete box in an exact text fence can be recognized as a figure. Its meaning is the typed geometry.

```text {#detected-workspace caption="Auto-detected text-grid containment"}
┌──────────────────┐
│ Workspace        │
│ ┌──────────────┐ │
│ │   Sources    │ │
│ └──────────────┘ │
└──────────────────┘
```

The recognized figure [@detected-workspace] uses the same placement and reference mechanics as an explicit identified text-grid diagram. Weak punctuation or ordinary prose is not enough to qualify. A source may also contain an anonymous detected diagram, without a public figure ID or numeric reference.

## Native DiagramForge

DiagramForge accepts a subset of Mermaid-compatible descriptions and its own conceptual and wireframe languages. The active fence label is diagramforge. The retired external Mermaid fence is not an alias.

The appendix contains one meaningful example of each of the 22 native kinds at the pinned dependency revision. A wireframe in that appendix is a hypothetical design illustration, not an implemented interface.

The corporate theme is selected in the workspace configuration. Monochrome, dark and presentation alternatives are supplied as native JSON. A native source theme takes precedence over that workspace choice, as the following small figure illustrates.

```diagramforge {#theme-override caption="Native neutral theme override"}
---
theme: neutral
---
flowchart LR
  A[Source] --> B[Build]
  B --> C[Result]
```

The default theme and a source override can look different while expressing identical semantics. Theme colors do not guarantee readability of every possible graph. Keep labels short, use adequate figure space and inspect actual rendered results. Source-specific Venn styles and native ring colors may differ from the ordinary node palette.

The [diagram atlas](#diagram-atlas) is an illustrated reference, not a compatibility or performance matrix.
