> **YADG 2.0 current command surface:** use `document` and `presentation` domain commands, `--id`/`--all`, JSON v2 `--config`, and `document inspect`. Root `inspect` and v1 workspace discovery are retired. See [Migrating to YADG 2.0](MIGRATING-TO-2.0.md).

# Command-line behavior

This guide describes what automation and scripts can rely on when running `yadg`. The authority is [CLI-CONTRACT.md](../specs/CLI-CONTRACT.md). Human-readable diagnostic wording may change; the stream, exit-code, configuration and cancellation rules below are the stable parts.

## Help and version

- `yadg --help`, `yadg <command> --help` and `yadg --version` (or `-v`) succeed with exit code `0` on stdout. They do not load a workspace or require Word, PowerPoint or LibreOffice.
- Version output is the single product version line from the executing package.

## Workspace initialization

```text
yadg init [--workspace <path>] [--config <file.json>] [--format document|presentation|all] [--example]
```

Without `--example`, `init` creates a minimal starter for `--format` (default `document`). With `--example`, it extracts the complete embedded example or the selected domain subset. Either form refuses any existing owned path before writing (exit code `2`) and needs neither Office nor LibreOffice. An explicit config may set `init.example` and `init.format`.

## Explicit template repair

```text
yadg template repair <path> [--output <path>] [--dry-run] [--component <role>] [--layout <id>] [--columns <n>]
```

Repair is an explicit, non-destructive operation that adds selected missing native template resources. It writes a new file, never overwrites the input or an existing destination, and does not repair arbitrary corrupt Office packages or redesign existing formatting. Inspect a dry run first, then use the repaired copy as the template after reviewing it. DOCX repairs cover supported style roles and independent native ordered/unordered numbering. PPTX repairs cover selected supported layouts, regions and formatting samples; existing valid resources are preserved. A missing layout can be constructed with `--layout` alone or with `--component prototype`. `--columns` (1–8) is for construction of a table-bearing layout. Strict authoring still checks the resources actually needed by the content.

```powershell
yadg template repair report.docx --component unordered --dry-run
yadg template repair report.docx --component unordered --output report.repaired.docx
yadg template repair overview.pptx --layout image-text --dry-run
yadg template repair overview.pptx --layout image-text --output overview.repaired.pptx
```

Do not combine `--output` and `--dry-run`. Existing valid no-op copy remains unchanged. Repair can fail on ambiguity or insufficient geometry rather than overwrite existing material.

## Preview a native graphic

```text
yadg graphics preview [--source <file.md>] [--output <file.svg>] [--id <figure-id>] [--config <file.json> | --workspace <path>]
```

Source and output are explicit local paths relative to the caller, or may come from the `graphicsPreview` JSON section. Select one top-level `graphic` fence by its case-sensitive ID; omit ID only for a file with exactly one candidate. Preview renders only the selected graphic body, not its caption or any Office output. Without explicit configuration it uses the built-in light theme and ignores ambient YADG.md. `--workspace` reads the named workspace configuration; `--config` reads a direct JSON file. These options are mutually exclusive. No `--yolo` is needed or accepted.

Successful output is a passive SVG file; the success summary goes to stdout and warnings to stderr. Invalid invocation, failed operation and cooperative cancellation follow the exit-code contract below. The destination is replaced only after successful validation/render and the safe commit boundary; an invalid source or selection leaves the previous output intact. Preview cannot overwrite protected source/config/theme inputs. See [native graphics](NATIVE-GRAPHICS.md).

## Standard streams

| Content | Stream |
|---|---|
| Successful results (`check`, `build`, `render`, `publish`, `presentation`/`document` results, `graphics preview`), `check --list`, template inspection, help and version | stdout |
| Errors, invalid-operation summaries (`check: invalid`, `document build: invalid`, …), warnings, YOLO degradation notices, verbose progress and cancellation notices | stderr |

Stdout never contains an invalid-operation summary or invalid-invocation help. An invalid invocation prints its diagnostics to stderr with a pointer to `yadg --help`.

## Exit codes

| Code | Meaning |
|---:|---|
| `0` | The requested operation succeeded. This includes a successful `--yolo` run that reports degradations on stderr, and requested help or version. |
| `1` | Invalid invocation: unknown command or option, a missing required argument, or an incompatible option combination (for example `--id` with `--template`, or `--renderer-path` with `--renderer word`). |
| `2` | The operation failed: invalid content or configuration, unreadable or invalid explicit input, a renderer, dependency or Office failure, an explicit diagram or graphic failure, or an unexpected application error. |
| `130` | An interruption was acknowledged at a safe boundary before the operation completed. |

A failed operation never reports success. A warning or a successful YOLO degradation does not change a successful exit code.

## Configuration selection

Each command reads only the configuration it documents:

- Workspace commands use the selected workspace's `YADG.md`, which contains schema-v2 JSON front matter. `--workspace` selects its root; otherwise the current directory is used.
- Direct authoring commands use explicit CLI inputs or an explicit JSON `--config`. They never read an ambient `YADG.md`, so a malformed workspace marker in the current directory does not affect them.
- Workspace and config locators are mutually exclusive. A supplied invalid config is an error. Configured `--id` selections may use invocation-local output overrides; standalone inputs use caller-relative paths.
- Explicit command options take precedence over operation settings and shared defaults. `--publish-path` overrides the configured publication destination. A relative configured publish path is workspace-relative (or config-relative for a direct config).
- `--yolo` and `--verbose` apply to one invocation and are never written back to configuration.
- There is no implicit user-global configuration, parent-directory overlay or general environment-variable override.

## Cancellation (Ctrl+C)

On Windows, pressing Ctrl+C asks YADG to stop cooperatively. YADG checks for the request before it starts each workspace check unit, each DOCX template or presentation build unit, each renderer document, each publication file, before a renderer fallback, before each file replacement, and before it commits each output set. When a request is acknowledged at one of those points, YADG:

- stops further processing and starts no new commit;
- prints a concise notice on stderr and exits with `130`;
- leaves the output at that point uncommitted; outputs committed earlier in the same invocation (for example, earlier published files) are kept, and everything else is unchanged;
- removes its own staging files on a best-effort basis, and does not stop unrelated Office processes.

Cancellation is not immediate. A synchronous renderer, Office automation call, diagram/graphics render or filesystem copy that is already running finishes before YADG reaches the next checkpoint. Interruption does not reach inside those calls. A second Ctrl+C uses the normal process termination and is not a cooperative cancellation; the shell or operating system then reports the status.

### Developer diagnostic: `yadg debug cancellation`

`yadg debug cancellation` verifies Ctrl+C handling without a workspace, document or Office application. It registers the same production handler, writes `READY_FOR_CANCELLATION` to stderr and flushes it, then waits up to 60 seconds for an interruption. Pressing Ctrl+C acknowledges cancellation at the `debug-cancellation` checkpoint: stderr names that boundary and the command exits 130. If nothing interrupts it within 60 seconds, stderr reports `YADG-DEBUG-001` and the command exits 2. Neither outcome writes to stdout or changes files. `yadg debug --help` and `yadg debug cancellation --help` print help and exit 0 without waiting. Use the readiness line to know when to send Ctrl+C; a readiness line alone is not a result.

## Scripting notes

- Parse stdout for the result of a successful run, and stderr for diagnostics. Diagnostic identifiers such as `YADG-PPT-DIAGRAM-003` keep their documented meaning.
- Do not depend on exact human-readable wording or ordering. There is no JSON output mode.
- Office automation requires an interactive, logged-on Windows session. Redirected standard streams do not make Word or PowerPoint a headless service.
