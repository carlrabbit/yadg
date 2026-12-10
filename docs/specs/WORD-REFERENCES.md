# Word References and Template Metadata Specification

## Status

Authoritative for M0004/M0016 template prototypes, numbered captions, bookmarks, ordinary semantic links, and generated cross-references.

## Design principle

Presentation vocabulary and Word-native conventions are template-owned. YADG front matter binds semantic roles to existing template structures; it does not define labels, fonts, numbering formats, or punctuation.

## Compatibility

Front matter is optional. Templates without it retain M0003 defaults:

```text
Heading1 ... Heading6
ListBullet
ListNumber
TableGrid
Caption
```

and retain M0003 unnumbered caption behavior.

## Template control region

If present, the control region starts at the first non-empty main-body paragraph:

```text
{{yadg:frontmatter}}
```

and front matter ends at:

```text
{{/yadg:frontmatter}}
```

Each intervening Word paragraph contributes one YAML line using logical text; blank paragraphs contribute blank lines.

Zero or more prototype blocks may immediately follow. Normal document content must not be interleaved with control content.

All control markers, YAML paragraphs, prototype markers, and prototype content are removed from authored output.

Control content is visible ordinary Word text; content controls or hidden custom XML are not required.

## Front matter schema version 1

Example:

```yaml
version: 1

styles:
  headings:
    1: Heading1
    2: Heading2
    3: Heading3
    4: Heading4
    5: Heading5
    6: Heading6
  lists:
    unordered: ListBullet
    ordered: ListNumber
  generatedTable: TableGrid
  caption: Caption

prototypes:
  figureCaption: figure-caption
  tableCaption: table-caption
```

Unknown keys are errors.

Style values select existing Word styles. Exact internal style IDs remain supported for compatibility; primary Word UI names and aliases are also supported under the precedence, ambiguity, and role type rules in `docs/specs/TEMPLATE-STYLES.md`. Omitted bindings fall back to M0003 defaults. A configured style changes only which existing template style represents a semantic role.

`prototypes.figureCaption` and `prototypes.tableCaption` refer to template-local prototype IDs matching:

```text
[A-Za-z][A-Za-z0-9_-]*
```

Prototype IDs are not workspace semantic IDs.

## Prototype blocks

Prototype blocks use marker paragraphs:

```text
{{yadg:prototype:<prototype-id>}}
```

and:

```text
{{/yadg:prototype:<prototype-id>}}
```

M0004 caption prototypes contain exactly one Word paragraph between the markers.

A valid caption prototype contains:

1. exactly one Word `SEQ` field, simple or complex;
2. exactly one logical textual placeholder `{{caption}}`;
3. no other YADG authoring/control placeholder.

The prototype owns literal label text, sequence identifier, field switches, punctuation, paragraph/run formatting, and style.

Conceptually:

```text
Abbildung { SEQ Abbildung }: {{caption}}
```

is valid, but the actual Word field structure is authoritative.

When authoring, YADG clones the prototype, replaces `{{caption}}` with semantic caption text, preserves unrelated prototype structure, and creates an internal bookmark around the cloned sequence target.

## Semantic captions

Figure alt text remains the semantic figure caption. Empty alt text means no caption.

If no figure-caption prototype is configured, M0003 plain-caption behavior remains and the figure is not a numeric target.

M0004 extends table attributes:

```markdown
{#interface-matrix caption="Interfaces"}
```

The M0003 form remains valid:

```markdown
{#interface-matrix}
```

The attribute line supports only an optional stable ID and optional `caption` attribute in M0004; caption-only metadata is valid. Unknown attributes are errors.

A captioned table without a configured table-caption prototype may render plain caption text using the mapped/default caption style, but is not a numeric target.

## Semantic cross-reference syntax

M0004 introduces:

```markdown
[@<stable-id>]
```

Examples:

```markdown
See Figure [@system-context].
See Table [@interface-matrix].
See Section [@architecture].
```

The syntax emits only the numeric Word result. Surrounding Markdown supplies human-facing labels and grammar.

References are supported in existing inline-capable contexts: ordinary paragraphs, flat list items, and table cells.

M0004 introduced generated numeric references. M0016 adds ordinary Markdown links as a separate construct; the two syntaxes do not share display behavior.

## M0016 ordinary semantic links

An ordinary internal fragment link uses an explicit workspace semantic ID:

```markdown
[the model description](#liquidity-model)
```

It preserves the authored link text exactly and emits a Word-native hyperlink to the unique rendered target. A local fragment must resolve to one actual emitted heading, figure, or table in the selected DOCX. Stable IDs that are missing, ambiguous, or not emitted are errors in strict mode. A `{{content:id}}` insertion does not emit the target heading, so it cannot establish a heading link target.

External URLs and file links remain ordinary Word hyperlinks with their authored wording. They do not enter numeric-reference validation. `[@id]` remains the only generated semantic-number syntax.

Under YOLO, an unresolved internal fragment keeps its authored visible wording and is explicitly reported as unclickable; it does not point at a guessed target. Duplicate workspace IDs remain fatal.

## M0016 workspace reference display

Root `YADG.md` schema version 1 may configure generated reference display:

```yaml
references:
  headings: number
  figures: label-number
  tables: label-number
```

Allowed values are `headings: number`, `figures: number|label-number`, and `tables: number|label-number`. Omitted keys default to `number`, preserving legacy output. Unknown or invalid keys/values are strict errors. The setting applies only to generated `[@id]` fields, not to ordinary Markdown link wording.

For figure/table `label-number`, the actual selected caption prototype supplies the label text and spacing/punctuation before its sequence number, as well as the sequence number format. YADG bookmarks that prototype-derived label-plus-SEQ range and emits an updateable Word `REF` field to it. A prototype without a clear non-empty label before its one `SEQ` field cannot satisfy this mode. Strict validation reports the missing template capability; YADG does not invent localized labels, punctuation, or cached numbers.

Heading references remain number-only. Figure/table `number` mode continues to reference the existing SEQ field as before.

## Canonical Markdown profile

The supported profile is CommonMark core, supported GFM pipe tables, and explicit Pandoc-inspired `{#id}` attributes on existing YADG semantic objects. This profile does not imply full Pandoc, MyST, or vendor-specific Markdown compatibility. Unsupported extensions are not silently accepted as new semantic behavior.

## Figure/table targets

A figure/table reference is valid in a template only when:

- the ID resolves to that semantic object;
- the object renders exactly once in that template;
- it has non-empty semantic caption text;
- the matching caption prototype is configured and valid.

YADG bookmarks the cloned `SEQ` target and emits a Word `REF` field with hyperlink behavior.

If the target renders zero or multiple times, the numeric reference is invalid.

## Section targets

A section reference is valid only when the referenced Markdown heading renders exactly once in that template and has effective Word paragraph numbering.

YADG bookmarks the rendered heading and emits a Word `REF` field using paragraph-number plus hyperlink semantics.

M0022 AC-09 corrects the switch for heading-number targets to `REF bookmark \w \h`. The cached result is the full-context paragraph number of the target (for example `4.2.1` for a nested heading), so forward and backward references to nested headings show the complete number. Earlier builds used `\p \h`, which yields only relative position words such as "above" or "below". Caption and table/figure references keep their existing switches. LibreOffice may re-emit `\w \h` as `\w \w \h`; the cached numbers agree with Word, which is the regression evidence.

`{{content:id}}` does not render the referenced heading and therefore does not by itself create a section-number target.

M0004 does not bind Markdown section IDs to separately template-owned heading paragraphs. That requires a later explicit contract.

## Internal bookmarks

Generated Word bookmark names are artifact mechanics, not public YADG syntax.

They must be valid and unique within the document and consistently referenced by generated fields. Stable IDs remain the only author-facing semantic identity.

## Field evaluation boundary

M0004 authors field structure but does not evaluate it.

After `build`, `SEQ`/`REF` cached results may be stale, placeholder, or inherited prototype results. Those values are not correctness evidence.

The later renderer owns evaluation of:

- `SEQ`;
- `REF`;
- TOC;
- list of figures;
- list of tables;
- pagination-dependent and related Word fields.

## Template-owned TOC and lists

M0004 does not generate TOC/list-of-figures/list-of-tables from scratch.

Existing template field structures are preserved. Caption prototype sequence identifiers remain template authority and may align with those existing list fields.

## Validation

`check` validates real DOCX structure and diagnoses at least:

- malformed/duplicate front matter;
- unsupported schema version;
- unknown YAML keys;
- nonexistent mapped styles when used;
- missing/duplicate prototype IDs;
- invalid caption prototype `SEQ`/`{{caption}}` counts;
- unresolved/type-invalid semantic references;
- uncaptioned figure/table numeric references;
- missing required prototype;
- non-unique rendered targets;
- unnumbered section targets.

## Deferred behavior

M0004 does not define:

- binding stable Markdown sections to separately template-owned headings;
- deliberate duplicate targets with disambiguation;
- auto-injected localized labels;
- page-number references;
- workspace-global presentation configuration (superseded for generated reference display by M0016's constrained `references` mapping; no other presentation configuration is added);
- prepared-table row population;
- field evaluation/rendering;
- PDF output.

## M0012 resilience specialization

The failures above describe strict validation. Explicit `check --yolo` / `build --yolo` preserves missing value tags visibly as `{{value:id}}`; unresolved numeric semantic references remain visible as `[@id]`-equivalent source identity rather than inventing a number. Duplicate/ambiguous object identities remain fatal. See `AUTHORING-RESILIENCE.md`.
