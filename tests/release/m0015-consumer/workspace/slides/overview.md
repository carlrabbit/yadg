# Narrative overview {#content}

This paragraph was authored for the YADG 1.2.0 release-candidate consumer sample.

### Design intent

The deck uses only synthetic content and the committed PowerPoint-origin template.

- Readable body formatting
  - A nested point remains editable

# Audience choices {#two-columns}

## Left column {#left}

The left column keeps its own prototype formatting.

- First left point
  - Nested left detail

## Right column {#right}

The right column uses a separate native text placeholder.

- First right point
  - Nested right detail

# Architecture map {#text-image}

## Summary {#text}

This text sits beside a built-in box diagram rendered as a vector picture.

## Diagram {#image}

```diagram {#deck-service caption="Deck service layout"}
┌──────────┐
│ Edge     │
│ ┌──────┐ │
│ │Worker│ │
│ └──────┘ │
└──────────┘
```

# Release flow {#text-image}

## Notes {#text}

A DiagramForge semantic flow occupies the image region.

## Picture {#image}

```diagramforge {#deck-flow}
flowchart LR
  A[Plan] --> B[Build]
  B --> C[Release]
```

# Measures {#table}

| Measure | Value |
|---|---:|
| Coverage | Four layouts |
| Editing | Native objects |
