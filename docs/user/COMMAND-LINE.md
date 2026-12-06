# Command-line behavior

This guide describes what automation and scripts can rely on when running `yadg`. The authority is [CLI-CONTRACT.md](../specs/CLI-CONTRACT.md). Human-readable diagnostic wording may change; the stream, exit-code, configuration and cancellation rules below are the stable parts.

## Help and version

- `yadg --help`, `yadg <command> --help` and `yadg --version` (or `-v`) succeed with exit code `0` on stdout. They do not load a workspace or require Word, PowerPoint or LibreOffice.
- Version output is the single product version line, for example `1.2.0`.

## Workspace initialization

```text
yadg init [--workspace <path>] [--example]
```

Without `--example`, `init` creates the minimal starter (`YADG.md`, `content.md`, `YadgTemplates/`). With `--example`, it extracts the complete embedded example workspace. Either form refuses any existing owned path before writing (exit code `2`) and needs neither Office nor LibreOffice.

## Standard streams

| Content | Stream |
|---|---|
| Successful results (`check`, `build`, `render`, `publish`, `presentation`/`document` results), `check --list`, template inspection, help and version | stdout |
| Errors, invalid-operation summaries (`check: invalid`, `document build: invalid`, …), warnings, YOLO degradation notices, verbose progress and cancellation notices | stderr |

Stdout never contains an invalid-operation summary or invalid-invocation help. An invalid invocation prints its diagnostics to stderr with a pointer to `yadg --help`.

## Exit codes

| Code | Meaning |
|---:|---|
| `0` | The requested operation succeeded. This includes a successful `--yolo` run that reports degradations on stderr, and requested help or version. |
| `1` | Invalid invocation: unknown command or option, a missing required argument, or an incompatible option combination (for example `--id` with `--template`, or `--renderer-path` with `--renderer word`). |
| `2` | The operation failed: invalid content or configuration, unreadable or invalid explicit input, a renderer, dependency or Office failure, an explicit DiagramForge failure, or an unexpected application error. |
| `130` | An interruption was acknowledged at a safe boundary before the operation completed. |

A failed operation never reports success. A warning or a successful YOLO degradation does not change a successful exit code.

## Configuration selection

Each command reads only the configuration it documents:

- Workspace commands (`check`, `build`, `render`, `publish`, `presentation check|build --id`) use the selected workspace's `YADG.md`. Select the workspace with `--workspace`, or use the current directory.
- Direct commands (`document check|build`, `presentation check|build` without `--id`) use only the explicit `--config` file, if any. They never read an ambient `YADG.md`, so a malformed workspace marker in the current directory does not affect them.
- `--config` and a workspace `YADG.md` are different sources. `--id` cannot be combined with direct `--template`, `--source`, `--output` or `--config`.
- Explicit command options take precedence over configuration where both apply. An explicit `--publish-path` overrides `publish.path`, and it does not read authoring configuration. A relative `--publish-path` is relative to the workspace.
- `--yolo` and `--verbose` apply to one invocation and are never written back to configuration.
- There is no implicit user-global configuration, parent-directory overlay or general environment-variable override.

## Cancellation (Ctrl+C)

On Windows, pressing Ctrl+C asks YADG to stop cooperatively. YADG checks for the request before it starts each workspace check unit, each DOCX template or presentation build unit, each renderer document, each publication file, before a renderer fallback, before each file replacement, and before it commits each output set. When a request is acknowledged at one of those points, YADG:

- stops further processing and starts no new commit;
- prints a concise notice on stderr and exits with `130`;
- leaves the output at that point uncommitted; outputs committed earlier in the same invocation (for example, earlier published files) are kept, and everything else is unchanged;
- removes its own staging files on a best-effort basis, and does not stop unrelated Office processes.

Cancellation is not immediate. A synchronous renderer, Office automation call, DiagramForge render or filesystem copy that is already running finishes before YADG reaches the next checkpoint. Interruption does not reach inside those calls. A second Ctrl+C uses the normal process termination and is not a cooperative cancellation; the shell or operating system then reports the status.

### Developer diagnostic: `yadg debug cancellation`

`yadg debug cancellation` verifies Ctrl+C handling without a workspace, document or Office application. It registers the same production handler, writes `READY_FOR_CANCELLATION` to stderr and flushes it, then waits up to 60 seconds for an interruption. Pressing Ctrl+C acknowledges cancellation at the `debug-cancellation` checkpoint: stderr names that boundary and the command exits 130. If nothing interrupts it within 60 seconds, stderr reports `YADG-DEBUG-001` and the command exits 2. Neither outcome writes to stdout or changes files. `yadg debug --help` and `yadg debug cancellation --help` print help and exit 0 without waiting. Use the readiness line to know when to send Ctrl+C; a readiness line alone is not a result.

## Scripting notes

- Parse stdout for the result of a successful run, and stderr for diagnostics. Diagnostic identifiers such as `YADG-PPT-DIAGRAM-003` keep their documented meaning.
- Do not depend on exact human-readable wording or ordering. There is no JSON output mode.
- Office automation requires an interactive, logged-on Windows session. Redirected standard streams do not make Word or PowerPoint a headless service.
