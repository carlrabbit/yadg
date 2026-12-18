# Template Presentation Specification

> **Current YADG 2.0 contract:** DOCX metadata is JSON version 2. Its accepted marker, style and prototype semantics are detailed in the [M0029 domain and CLI contract](M0029-DOMAIN-CLI-V2.md).

## Status

Authoritative for YADG 1.1 template-presentation resolution after M0012 corrections.

This supersedes narrower statements that make style lookup or per-command ad hoc resolution the presentation model.

## Principle

YADG is template-first.

Presentation can come from:

- placement/context paragraphs;
- explicit YADG prototypes;
- Word styles;
- numbering definitions;
- prepared table structures;
- placeholder-run formatting;
- template-owned fields/structures;
- explicit built-in YOLO fallback examples.

These are mechanisms under one semantic presentation resolver.

## Single source of truth

Strict validation, actual authoring, `inspect template`, and YOLO preview consume the same semantic presentation result.

They must not independently answer whether a role is resolved.

Implementation structure is free, but behavior must be equivalent to:

```text
ResolvePresentation(role, template, context, mode)
    -> PresentationResolution
```

with enough data to express:

```text
role
strict status
selected source kind
selected source identifier/name
capability
YOLO related candidate
YOLO built-in fallback
diagnostics
```

## Source kinds

A role may resolve through:

```text
prototype
contextual-example
configured-resource
compatibility-default
related-template-resource   # YOLO only
builtin-fallback            # YOLO only
plain-representation        # YOLO only
visible-placeholder         # YOLO only where defined
```

## Strict resolution

Role-specific precedence is authoritative.

Generic shape:

```text
explicit prototype/example
-> contextual example where applicable
-> configured resource
-> role-specific compatibility default
-> error
```

A source earlier in the chain suppresses irrelevant later requirements.

A valid `unorderedListItem` prototype means the unordered-list role is strictly resolved even if the configured/default list style is absent. The same rule applies to ordered-list and caption prototypes and prepared-table/contextual examples.

## YOLO resolution

YOLO first evaluates the complete strict chain.

If strict resolution fails for a recoverable presentation reason:

```text
compatible related template resource
-> versioned built-in fallback
-> plain truthful representation
-> visible placeholder where defined
-> degradation
```

YOLO does not change strict selector matching rules.

## List capability

### Unordered

A usable unordered-list source has effective real Word numbering whose effective level is bullet format.

### Ordered

A usable ordered-list source has effective real Word ordered numbering and is not restricted to decimal.

Roman, alphabetic, decimal variants, and other Word ordered formats qualify when the effective level represents a visible ordered sequence.

Bullet and explicit no-numbering/plain formats do not qualify.

The same capability classifier is used by:

- strict validation;
- related-candidate discovery;
- authoring;
- `inspect template`.

## Role contracts

### PPTX list exemplars (M0026)

When a presentation template provides explicit native list exemplars, unordered Markdown lists select an `a:buChar` paragraph and ordered Markdown lists select an `a:buAutoNum` paragraph. Selection prefers the exact effective level, then the first exemplar of the requested kind. Legacy native placeholder exemplars with a level but no explicit kind remain eligible after kind-specific samples; the historical first-exemplar fallback remains when the deck has no kind-specific sample. Explicit `a:buNone` paragraphs are never list exemplars. Nested lists resolve their own kind independently.

This selection only chooses existing native paragraph formatting. It adds no numbering continuation, reset, or sequence semantics and does not change validation's compatibility treatment of legacy generic samples. Missing kinds are addressed only by the explicit `yadg template repair` operation.

## Explicit PPTX structural repair (M0026)

`yadg template repair <template.pptx>` is opt-in. By default it fills missing plain-text, heading, unordered-list, ordered-list and inline-code examples in recognized existing prototypes, without rewriting present examples, slide order, masters, layouts, themes, or unrelated shapes. It warns when a recognized prototype lacks a title or region marker; use `--layout <id>` to explicitly repair all missing structures in that layout. `--component plain|heading|unordered|ordered|codeInline` selects one formatting sample; `--component title|region` requires `--layout`. Malformed or duplicate markers within the selected prototype are conflicts. Existing unknown/unmarked slides remain in place.

`--component prototype --layout <id>` or `--layout <id>` without a component creates a missing standard prototype. It adds a native editable slide related to an existing blank layout when available, otherwise the first layout in the first presentation master. It does not import masters or clone another prototype. The new slide suppresses master shapes, uses the approved normalized title and region geometry, and contains only native PowerPoint text shapes and editable tables. All sixteen standard layout IDs are supported. A missing selected layout with a formatting-only component fails; an existing incomplete prototype requires an explicit `title` or `region` repair.

New text-region examples use plain `Body text` at 18 pt, a bold 22 pt `Content heading`, and nine explicit native examples for each list kind. Level `n` uses `(n + 1) × 228,600` EMU left margin and −114,300 EMU hanging indent for levels 0–8. Unordered levels use U+2022; ordered levels use Arabic-period numbering. A separate code-only paragraph contains exactly one Consolas 18 pt `{{codeInline}}` run. Table regions are native 2-row, unmerged tables with an equal-width grid, a top-left `{{table}}` marker, sample text elsewhere, and code examples in each cell. `--columns` accepts 1–8 only when a selected table-bearing layout needs a table; existing tables are never resized.

Formatting samples are added only to semantic text regions; table examples are added only to the recognized native table region. Image marker shapes and unmarked static tables remain untouched. Newly added text and table regions receive their complete required examples. Repair counts literal marker occurrences, including repeats within one shape, and rejects malformed or wrongly typed selected structures before publishing. Constructed and affected structures receive scoped strict structural preflight; unrelated missing structures do not block targeted formatting repair.

When explicitly adding a title or region to an existing prototype, repair uses the same normalized rectangles as a new prototype and never repositions existing shapes. If the proposed area overlaps bounded content, a grouped shape or unknown bounds prevent a safe placement, repair fails with placement guidance. New structures use the selected layout and its existing theme relationship. Strict authoring remains the independent check that the resulting prototype can serve authored content.

### Ordinary/contextual paragraph

Preferred source:

```text
contextual placement/insertion paragraph
```

YOLO fallback:

```text
builtin:plain-v1
```

### Heading

Strict:

```text
configured heading resource
-> existing HeadingN compatibility default
-> error
```

A heading resource's effective outline level is resolved using direct and inherited style semantics.

YOLO may select a compatible paragraph style with the required effective outline level.

If none exists and structurally safe, use plain paragraph presentation with direct outline level as a degradation.

### Unordered list

Strict:

```text
unorderedListItem prototype
-> configured/default bullet-capable paragraph style/resource
-> error
```

YOLO:

```text
compatible related bullet resource
-> builtin:unordered-list-v1
-> plain item paragraphs
```

### Ordered list

Strict:

```text
orderedListItem prototype
-> configured/default ordered-numbering paragraph style/resource
-> error
```

YOLO:

```text
compatible related ordered-numbering resource
-> builtin:ordered-list-v1
-> plain item paragraphs
```

### Generated table

Strict uses configured/default table presentation.

YOLO may select another compatible table style, then a structurally valid unstyled table.

### Prepared table

The prepared-table prototype row owns its row presentation.

If the prepared prototype is unusable and the semantic table is unambiguous, YOLO may degrade to generated-table rendering.

Inspection reports whichever source authoring actually uses.

### Caption

Strict:

```text
figure/table caption prototype
-> existing role-specific plain/style fallback where already allowed
-> error when required semantics cannot be established
```

A valid caption prototype owns SEQ semantics and presentation. Missing caption style is irrelevant when the prototype fully owns the role.

YOLO may degrade to a plain caption; numeric semantics are never invented.

### Inline code

Strict:

```text
configured codeInline character style
-> error when policy=style
```

YOLO:

```text
compatible related code/source/monospace character style
-> ordinary text
```

### Blockquotes and literal code blocks

M0017 requires template-owned paragraph presentation for selected blockquotes and literal code blocks. These roles do not inherit paragraph properties from the template placement marker, because that paragraph may carry an unrelated layout style.

Strict resolution uses the configured paragraph-style selector when present, otherwise the compatible defaults `Quote` for `blockquote` and `HTMLPreformatted` for `codeBlock`. The selected style must be a concrete paragraph style in the template. If it is absent or resolves to another style type, strict analysis reports the missing template capability. Workspace authors may bind `styles.blockquote` and `styles.codeBlock` to other concrete paragraph styles.

Nested blockquotes retain their nesting with increasing paragraph indentation while keeping the selected template quote style. Each literal code source line is emitted as a separate paragraph with the selected code-block style; blank source lines remain blank paragraphs and source whitespace is preserved. Code and language labels are not fabricated. Nested list paragraphs use the bound list prototype/style and its Word numbering definition at the source nesting level.

### Value replacement

Existing placeholder-run formatting remains the contextual example.

Missing-value recovery is governed by resilience, not by inventing content.

## Built-in fallbacks

Required identities:

```text
builtin:plain-v1
builtin:unordered-list-v1
builtin:ordered-list-v1
```

List built-ins use real numbering definitions.

They are:

- YOLO-only;
- versioned;
- inspectable;
- clearly identified as implementation-owned, not template-owned;
- tested through Word and LibreOffice.

## `inspect template`

`inspect template` consumes the same presentation resolution used by strict analysis/authoring.

It reports semantic roles, not competing raw mechanisms.

Example with prototype:

```text
unordered-list
  strict: resolved
  source: prototype
  id: bullet-item
  near: "{{item}}"
```

It must not also claim the role is unresolved because `ListBullet` is absent.

Example without prototype:

```text
unordered-list
  configured: ListBullet
  strict: unresolved
  yolo:
    related: "Corporate Bullet" (id=CorpBullet)
    builtin: builtin:unordered-list-v1
```

Raw style inventory remains the job of `yadg document inspect styles`.

## Human location context

Presentation inspection and Word diagnostics use the shared structured location model.

For body content, nearest heading path derives from effective outline semantics, including:

- direct paragraph outline level;
- paragraph style outline level;
- inherited `basedOn` outline level;
- equivalent heading semantics already used by document composition.

Literal `Heading1`...`Heading9` IDs are not required.

Visible shape:

```text
YadgTemplates/report.docx
body > "Risk Model" > "Assumptions" > paragraph 16
near: "Missing values are treated as..."
```

CLI keeps the file path workspace-relative.

## Deterministic related-resource selection

Only capability-compatible resources qualify.

Within equally capable candidates:

1. stronger role-specific semantic/name hint;
2. normalized visible name;
3. internal ID.

Do not use incidental document/hash-map enumeration order.

## Compatibility

Existing valid strict templates remain valid.

These corrections remove contradictory duplicate resolution logic; they do not make YOLO heuristics part of strict mode.

## Non-goals

This specification does not create a GUI template editor or make fallback examples a substitute for production template design.

## YADG 2.0 domain migration

M0029 introduces the breaking independent-domain, explicit-artifact and schema-v2 JSON contract. This contract supersedes earlier version-1 YAML, implicit source-discovery, root inspection, and downstream DOCX-only statements in this document. See [M0029 domain and CLI contract](M0029-DOMAIN-CLI-V2.md) and [the manual migration guide](../user/MIGRATING-TO-2.0.md).
