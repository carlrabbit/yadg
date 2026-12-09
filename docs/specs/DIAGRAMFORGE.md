# DiagramForge Embedded Diagrams

Status: active from M0021. This specification is the durable contract for semantic, conceptual and wireframe diagrams rendered by YADG. It supersedes [CONTENT-PRODUCERS.md](CONTENT-PRODUCERS.md) for diagrams and retires the external Mermaid integration.

## Dependency

- DiagramForge is a built-in, source-distributed .NET dependency. YADG builds it through a `ProjectReference` from `Yadg.Core`; there is no NuGet package, custom feed, vendored copy, command-line tool or runtime Git/network fetch.
- The source is a Git submodule at `third-party/DiagramForge`, backed by the fork `https://github.com/carlrabbit/DiagramForge` (upstream `https://github.com/jongalloway/DiagramForge`). The parent gitlink and `eng/diagramforge-pin.json` must name the same revision. The current revision is determined by the parent gitlink and `eng/diagramforge-pin.json`, not a duplicate literal SHA in this specification; it must remain reachable on the fork's `yadg` integration branch.
- The packaged YADG tool bundles `DiagramForge.dll` and its MIT notice under `THIRD-PARTY-NOTICES/DiagramForge/`. The package has no dependency on a separate DiagramForge package.
- Pin record (M0027): the state-transition correction is carried on the fork's `yadg` branch as three fast-forward commits from the previous pin `cbb84ee`. They route transitions that would cross an intervening state through outer corridors, place state edge labels clear of nodes, labels and connectors, size the canvas from the painted label boxes (including negative origins), and forward unresolved-label warnings once per transition. Non-state diagram kinds are unchanged. The exact current revision is the one in `eng/diagramforge-pin.json`.
- Upgrading DiagramForge is a deliberate change: commit the fix on the fork's `yadg` branch, merge the chosen upstream revision there, update the submodule and the pin in one reviewed change. Never rebase or force-push the integration branch, and never let ordinary checkout track a floating branch.

Workflow details are in [DIAGRAMFORGE-WORKFLOW.md](../engineering/DIAGRAMFORGE-WORKFLOW.md).

## Authoring contract

- The fence is `diagramforge {#id caption="..."}` with a lower-case label, the existing figure ID grammar `[A-Za-z][A-Za-z0-9_-]*` and an optional caption. No other attributes are accepted. The ID is required and is a stable figure reference.
- The body is native DiagramForge input: its own front matter, indentation, line breaks and the supported Mermaid subset, conceptual and wireframe syntaxes. YADG does not translate, preprocess or extend the grammar, and native parser selection is automatic.
- Workspace `{{value:...}}` substitution applies to caption and surrounding text. The fenced body is not substituted, as with other diagram sources.
- An explicit `diagramforge` fence is never treated as generic code or as auto-detected text. Empty bodies, malformed attributes, unsupported native syntax and invalid generated output are errors with the source path and line where known, and with the figure ID.
- Duplicate IDs follow the existing workspace-wide figure and reference rules. In PPTX, IDs are also unique across the deck and across existing identified diagrams.

## Theme

- Optional `diagrams.diagramforgeTheme` in `YADG.md` or an explicit direct `--config` file is a relative path to a native DiagramForge JSON theme. Absolute paths, paths that escape the configuration directory, wildcards, URIs, missing files and malformed JSON are fatal. The file is validated through DiagramForge's own theme deserializer even when no diagram uses it. The JSON root must be an object; unknown or incorrectly cased native camelCase properties are rejected.
- Without the key, DiagramForge's default theme is used. YADG adds no theme schema, per-fence theme attribute or template-specific theme resolution.
- Precedence is native: source front-matter theme and per-source options win over the configured theme, which is passed as the library theme argument. Each render deserializes the theme afresh, so no mutable theme state is shared between diagrams.

## Rendering and validation

- Rendering is in process through DiagramForge's public `DiagramRenderer`. Warnings are surfaced as non-fatal `YADG-DIAGRAMFORGE-WARN-001` diagnostics with the figure ID and location. Explicit parse, configuration, render or unsafe-SVG failures are fatal diagnostics in both strict and YOLO mode: `YADG-DIAGRAMFORGE-003` (native source or configuration rejected), `YADG-DIAGRAMFORGE-004` (unsupported generated SVG). Configuration failures use `YADG-DIAGRAMFORGE-CONFIG-001`, `-THEME-001` and `-THEME-002`.
- No external process is started, no temporary producer file is written and no persistent SVG cache exists. Output is ephemeral and derived; the native source is the only authority.
- Generated SVG must parse without DTD or external entity resolution and must be passive: no `script`, event-handler attributes, `foreignObject`, animation elements, `data:`, `javascript:`, `://` or non-local URL references. Local fragment references (`href="#id"`, `url(#id)`) are allowed, so defs, gradients, markers and built-in icons are accepted. Processing instructions are rejected (an ordinary XML declaration is allowed). Root `width` and `height` must be finite positive invariant-culture lengths (plain numbers or `px`); `viewBox` must contain exactly four finite numbers with valid separators, allowing zero/negative origins but requiring positive width and height. Unsafe content is rejected, not stripped.

## Output placement

- DOCX: an ordinary identified figure with the generated SVG embedded as a vector picture. The existing caption, reference, width and placement rules apply.
- PPTX: one identified diagram in a typed image region, with no other blocks in that region. The picture is a native vector picture contained in the prototype's region with its aspect ratio preserved. The caption is accessibility metadata, not a visible numbered caption; without one, the picture uses the diagram's text labels, or the figure ID if there are none. Companion raster output is not used.
- Check and build use the same render and configuration rules for workspace, direct DOCX/PPTX and selected-deck paths. `check` renders and validates without writing normal output. A failed check writes no normal outputs. A failed build preserves the affected uncommitted result set or direct/selected output; already committed independent results remain, including a DOCX set committed before a PPTX failure. No cross-format transaction is promised.

## Retired Mermaid behavior

- The `mermaid` fence is not supported. Strict and YOLO both report `YADG-MIGRATE-MERMAID-001`; there is no automatic translation or fallback.
- The `producers` root, including an empty one, is not supported. Strict and YOLO authoring configuration both report `YADG-MIGRATE-PRODUCERS-001`; downstream render/publish retain independent input boundaries. The `producers` configuration and external process execution were removed. Configuration schema v1 is otherwise unchanged.
- Migration: replace a compatible fence label with `diagramforge`, keeping the ID and caption; remove the `producers` root; run `yadg check`; adapt unsupported native Mermaid syntax manually.

## Known limits

- DiagramForge implements a subset of Mermaid, plus its conceptual and wireframe syntaxes. Unsupported Mermaid syntax is an error, not an approximation. See the native README at the revision recorded in `eng/diagramforge-pin.json` for the native syntax reference.
- Output is deterministic for one build of YADG and DiagramForge, but visual layout and text metrics are not promised to be identical across operating systems, fonts or Office versions.
- Known upstream layout limits are documented in the user guide. They are not fixed by YADG and are not silently accepted as successful integration when they hide content.
- Flowchart and graph lines take one edge per line. A chained line such as `A --> B --> C` is a fatal native parse failure (`YADG-DIAGRAMFORGE-003`) rather than a silently garbled label; edge-like text inside quoted or bracketed labels and edge labels is not an edge.
- Icon packs other than the built-in icons are not loaded. External icon, remote and CLI-only features are not enabled.

## Licensing

DiagramForge is MIT licensed. Its notice is distributed with the source submodule and with the packaged tool.
