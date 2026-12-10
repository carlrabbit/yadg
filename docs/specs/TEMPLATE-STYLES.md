# Template Styles and List Presentation Specification

## Status

Authoritative for YADG 1.1 template style discovery, style selector resolution, inline-code style binding, and list presentation.

Where this specification conflicts with earlier statements that style configuration values must be raw Word style IDs, this specification supersedes those statements.

Where this specification conflicts with the M0003 list requirement that list presentation must resolve exclusively through `ListBullet` / `ListNumber` paragraph styles, this specification supersedes that requirement.

The template remains authoritative for presentation.

## Why style discovery is required

WordprocessingML distinguishes:

- internal style ID;
- primary style/UI name;
- aliases;
- style type;
- visibility/UI flags;
- numbering definitions and style-to-numbering relationships.

Ordinary Word users primarily see names in the Word UI and should not be required to know internal IDs.

YADG therefore treats style IDs as an implementation identifier and user-visible names/aliases as first-class configuration selectors.

## Inspect styles

YADG 1.1 adds:

```text
yadg inspect styles [--workspace <path>] [--template <filename.docx>]
```

Without `--template`, inspect all top-level `YadgTemplates/*.docx`.

`--template` selects one top-level workspace template by filename. It must not escape `YadgTemplates`.

The command inspects the DOCX directly and does not require Markdown parsing, diagram rendering, or a valid `check`.

For every concrete style definition, output enough information to answer what a template author can configure:

- style type: paragraph, character, table, numbering;
- primary Word UI/display name;
- internal style ID;
- aliases;
- relevant visibility flags (`hidden`, `semiHidden`, `unhideWhenUsed`, `quickFormat`) when present;
- for paragraph styles, numbering capability/source when determinable.

Human-readable example shape:

```text
paragraph  "List Bullet 2"   id=ListBullet2  aliases=ListBullet  numbering=style
character  "Code"            id=Code          aliases=-           numbering=-
table      "Table Grid"      id=TableGrid     aliases=-           numbering=-
```

Exact spacing is not a compatibility contract.

Output is deterministic and grouped by template when multiple templates are inspected.

The command lists concrete serialized styles. Documentation explains that Word may expose latent/built-in gallery styles that are not serialized as usable concrete definitions until the document actually uses/materializes them.

## Style selector resolution

Existing template front-matter style values remain scalar strings.

A configured style string is resolved for the semantic role's required style type.

Resolution rules, in order:

1. exact ordinal match of internal style ID;
2. otherwise case-insensitive exact match of primary style name;
3. otherwise case-insensitive exact match of one alias;
4. no match -> configuration/validation error;
5. more than one candidate at a name/alias step -> ambiguity error listing candidate names and IDs.

An exact internal ID match wins before UI-name/alias matching to preserve 1.0 templates.

Aliases are read from the Word style definition using WordprocessingML alias semantics; YADG does not parse UI display strings heuristically.

Diagnostics for failed/ambiguous selectors tell the user to run `yadg inspect styles`.

Style selectors do not use substring/fuzzy matching.

## Role type constraints

Template roles require:

```text
heading1..heading9 -> paragraph
unordered           -> paragraph
ordered             -> paragraph
caption             -> paragraph
generatedTable      -> table
codeInline          -> character
blockquote          -> paragraph
codeBlock           -> paragraph
```

A selector that uniquely resolves to the wrong style type is an error with the actual/required type shown.

The `codeInline` role is introduced by M0012. The workspace default is `markdown.codeInline: style`, so templates used with inline code must provide a character style for that role. A workspace may explicitly select `ignore` to preserve code text without styling, or legacy `error` to reject inline code.

M0017 also accepts `styles.blockquote` and `styles.codeBlock` paragraph-style selectors. When omitted, their template compatibility selectors are `Quote` and `HTMLPreformatted`. These two capabilities are required only when selected Markdown content uses the corresponding blocks. A concrete paragraph style must exist in the template; otherwise strict check/build reports the unresolved role. Blockquotes use the selected quote style at each nesting level, and code-block lines use the selected preformatted style without inheriting the placement paragraph style.

M0029 also accepts an optional styles.thematicBreak paragraph-style selector. It is resolved only when the selected Markdown content contains a thematic break. When omitted, DOCX renders each break with a native horizontal-rule paragraph (paragraph bottom border, no heading, list or outline semantics) and needs no template change. When selected, the paragraph carries the selected style, and the visible rule must come from that style's effective bottom border, directly or through asedOn inheritance; the native paragraph does not restate the rule. A selector that is missing, of the wrong type or without a visible bottom border is a strict check/build error reporting the unresolved role; under --yolo the native default rule is used and one degradation is recorded. Template front matter remains schema version 1.

Nested lists use the existing ordered/unordered paragraph role and the corresponding Word numbering level, through level nine. The template owns numbering formats and visible list styling at each level.

## Front-matter compatibility

Template front matter remains schema version 1.

The existing style/prototype syntax is additively extended.

Conceptual example:

```yaml
version: 1

styles:
  headings:
    1: "Heading 1"
    2: "Heading 2"
  lists:
    unordered: "List Bullet 2"
    ordered: "List Number"
  generatedTable: "Table Grid"
  caption: "Caption"
  codeInline: "Code"
  blockquote: "Quote"
  codeBlock: "HTML Preformatted"

prototypes:
  figureCaption: figure-caption
  tableCaption: table-caption
  unorderedListItem: bullet-item
  orderedListItem: number-item
```

Existing raw IDs such as `Heading1`, `ListBullet`, and `TableGrid` remain valid when those IDs exist.

## Paragraph-style numbering

For style-based list rendering, YADG recognizes Word numbering semantics rather than requiring one narrow XML shape.

A paragraph style is considered list-capable when its effective Word numbering can be established from the concrete document through supported WordprocessingML relationships, including:

- direct/inherited paragraph-style numbering properties referencing a valid numbering instance;
- a valid numbering-level association to the paragraph style through the numbering definitions.

The implementation must not assume that a list is invalid merely because the paragraph style itself lacks a direct `numPr`.

If numbering resolution is absent or ambiguous for a selected style, `check` explains the condition and points to either another inspectable style or the list-item prototype escape hatch.

YADG does not synthesize an arbitrary new numbering definition merely to make an invalid style work.

## Explicit DOCX style repair (M0026)

`yadg template repair <template.docx>` adds only independent styles for strict role selectors that do not currently resolve. It does not create defaults during check/build or mutate any existing style or numbering definition. Existing valid selectors and precedence remain authoritative. A broken explicit list/caption prototype or an ambiguous style selector is a repair conflict; resolve that binding explicitly before retrying. For an unresolved role, the selected/default selector line is rebound to a unique `YadgRepair<Role>` style identity; any replaced resource remains in the package and is reported.

New heading styles are paragraph styles with outline levels 0–8, keep-next, bold, and sizes 28/24/22 half-points for levels 1/2/3–9. Caption uses italic 18 half-points; blockquote uses left indent 360 twips and italic; codeBlock uses Consolas 20 half-points and 240-twip left indent; codeInline is a Consolas character style; generatedTable is a table style with single auto-color 4-eighth-point borders on all six edges. New list paragraph styles bind to independent native nine-level Word numbering definitions: unordered uses U+2022 bullets and ordered uses decimal periods, with 360-twip per-level indents and 180-twip hanging indents. Document defaults are inherited by omission. Repair never mutates an existing style or numbering resource, even when its ID resembles the intended role.

Front matter is edited only in the selected style binding lines. Missing metadata is inserted as the existing visible body control format; unrelated controls, prototypes, formatting and ordering are preserved. Duplicate selected role keys and malformed front matter fail before output publication. Strict resolution is rerun against the repaired package; no claim is made that an arbitrary template passes unrelated authoring requirements.

## List item prototype escape hatch

A template may avoid style-to-numbering discovery entirely by binding:

```text
prototypes.unorderedListItem
prototypes.orderedListItem
```

to template-local prototypes.

When a prototype is configured for a list kind, that prototype is authoritative and takes precedence over the corresponding `styles.lists` binding for emitted list items.

### Prototype shape

A list-item prototype:

- contains exactly one Word paragraph;
- contains exactly one logical `{{item}}` placeholder;
- contains no other YADG authoring/control placeholder;
- has effective list numbering through its own paragraph/style/numbering structure;
- may use any template-owned paragraph/run formatting.

The prototype should be created in Word/LibreOffice as an actual list paragraph, not by editing raw OOXML.

Example conceptual visible content:

```text
• {{item}}
```

The visible bullet/number is produced by Word numbering, not literal bullet text in the placeholder contract.

### Authoring behavior

For every Markdown list item, YADG clones the prototype paragraph and substitutes `{{item}}` with the semantic inline content.

The clone preserves the prototype's:

- paragraph style;
- numbering properties;
- indentation;
- paragraph formatting;
- unrelated run formatting.

The placeholder's run formatting is the base formatting for ordinary item text; Markdown strong/emphasis/code/reference semantics overlay as applicable.

Configured ordered-list prototype clones must remain part of the same effective numbering sequence as intended by the prototype/template.

The prototype itself and control markers are removed from authored output.

### Validation

When a list prototype is selected, validation verifies the prototype rather than requiring the list style role to independently resolve numbering.

If prototype numbering is not valid, diagnostics identify the prototype and structural reason.

## List compatibility

If no list prototype is configured, the existing style-based approach remains and now uses the improved style selector/numbering rules.

This preserves valid 1.0 templates while making Word UI names and aliases usable.

## Inline code rendering

When workspace configuration selects:

```yaml
markdown:
  codeInline: style
```

YADG renders the code span using the template's `codeInline` character style.

Only the code span receives that character style.

The surrounding paragraph retains its normal paragraph/run presentation.

Strong/emphasis nesting with inline code must have deterministic semantics; implementation must preserve the code character style while applying supported explicit inline emphasis where both occur.

`markdown.codeInline: ignore` does not require the template role and renders code content as ordinary text.

## Documentation requirements

The user templates guide must include a troubleshooting section for:

```text
List style '<x>' does not resolve to a valid numbering definition.
```

It must explain:

- style ID vs UI name vs aliases;
- how to run `yadg inspect styles`;
- why renaming a style in Word may not change its internal ID;
- why Word may show a gallery/list choice that is not a concrete usable paragraph style;
- how to configure the actual display name/alias;
- when to use a list-item prototype instead.

Users are not expected to inspect raw `styles.xml` or `numbering.xml`.

## Validation evidence

Focused tests cover style ID/name/alias selection, ambiguity, type mismatch, numbering relationship variants, hidden/semi-hidden styles, and list prototypes.

Authoritative realistic compatibility uses actual Word/LibreOffice-produced templates, including at least one Word-origin list scenario whose UI-visible style name/alias differs from its internal ID.

## Non-goals

M0012 did not:

- expose arbitrary raw numbering IDs as normal workspace configuration;
- create a Word style editor;
- create new Word styles on behalf of the user;
- support nested Markdown lists (superseded by M0017, which uses the same template-owned list role and corresponding Word numbering level through level nine);
- make fuzzy style matching a public behavior;
- promise that every latent style visible in the Word gallery is directly bindable.

## Presentation and resilience authority

Styles are one mechanism under the common template-example model. `docs/specs/TEMPLATE-PRESENTATION.md` governs strict/YOLO role resolution and deterministic related-resource selection. `docs/specs/AUTHORING-RESILIENCE.md` governs explicit recoveries, visible degradation diagnostics, renderer substitution, and fatal boundaries. Prior strict style/list requirements in this document continue to define strict mode; they do not prohibit the specifically authorized YOLO built-in examples.

Use `yadg inspect template` to see role resolution and safe fallback previews. `inspect styles` remains the concrete style inventory.
