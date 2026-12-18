# Migrating to YADG 2.0

YADG 2.0 makes document and presentation authoring independent domains. It intentionally removes the v1 YAML configuration grammar, implicit Markdown/template discovery, and the old root inspection command. Update workspaces and scripts before adopting the 2.0 CLI; no legacy compatibility mode is provided.

See the [complete v2 configuration and CLI contract](../specs/M0029-DOMAIN-CLI-V2.md) for the JSON schema, artifact declarations, selection/ownership behavior, downstream operations, DOCX metadata migration and examples.

## What changes

- `YADG.md` JSON front matter requires `"version": 2`; direct `--config` files are plain JSON version 2 without front matter or a `yadg` wrapper.
- Every document and presentation has an explicit ID, template, ordered source list and output basename. Unassigned files are ignored.
- Use `document check/build/render/publish/inspect` or `presentation check/build/publish`; root `inspect` and legacy domain options are removed.
- DOCX template metadata between the existing visible marker paragraphs is JSON version 2.
- Build, render and publish act on declared artifacts and preserve the documented output ownership boundaries.

Run `yadg init --format document`, `yadg init --format presentation`, or `yadg init --format all` to start a new workspace. `yadg init --example --format all` extracts the complete mixed example; choose `document` or `presentation` to extract a domain subset.
