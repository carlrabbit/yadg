# Architecture {#architecture}

This section is placed inside a template-owned Word section. The release value is {{value:story-value}}.

The service layout in [the sample figure](#sample-figure) is a built-in box diagram embedded as a vector figure.

```diagram {#sample-figure caption="Service layout"}
┌──────────┐
│ Service  │
│ ┌──────┐ │
│ │Worker│ │
│ └──────┘ │
└──────────┘
```

The release flow below is a DiagramForge semantic diagram in the same section.

```diagramforge {#release-flow caption="Release flow"}
flowchart LR
  A[Plan] --> B[Build]
  B --> C{Review}
  C -->|approve| D[Release]
```
