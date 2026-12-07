# Authoring

YADG authoring is documented as source authoring, configuration and format-specific template preparation:

- [Markdown authoring](MARKDOWN-AUTHORING.md) — source Markdown, semantic IDs/references, tables/figures, all three SVG producers, and source-facing policy.
- [Box diagrams](BOX-DIAGRAMS.md) — character-grid syntax, validation, and DOCX/PPTX behavior.
- [Native graphics](NATIVE-GRAPHICS.md) — complete declarative graphics syntax, data-bearing layouts, connections, styles and SVG preview.
- [Configuration](CONFIGURATION.md) — complete workspace and direct config reference.
- [DOCX template authoring](DOCX-TEMPLATE-AUTHORING.md) — visible template tags, styles, prototypes, prepared tables, captions/references, values, inspection, and Word-owned presentation.

- [PowerPoint presentations](PRESENTATIONS.md) — slide source, named decks, prototype layouts and image/table regions.
- [Command-line behavior](COMMAND-LINE.md) — configuration selection, streams, exit classes and cancellation.

For the end-to-end workflow, start with [Getting started](GETTING-STARTED.md).

For one-off authoring without a workspace, `yadg document check/build` accepts an explicit DOCX template and ordered Markdown sources. `document build` writes one authored, unfinalized DOCX. Both `document` and `presentation` commands accept an optional explicit `--config` and invocation-local `--yolo`; neither reads an ambient `YADG.md`. For example, `yadg document check --template ./report.docx --source ./content.md` validates one document, and `yadg document build --template ./report.docx --source ./content.md --output ./out/report.docx` authors it. Direct checks do not accept `--output`; direct builds require it. See [Configuration](CONFIGURATION.md) and [PowerPoint presentations](PRESENTATIONS.md#standalone-commands) for the direct-config trust boundary and deck commands.

This path is retained so existing links to `docs/user/AUTHORING.md` continue to lead to useful current documentation.
