---
name: dotnet-agenttrace
description: Record agent session events with the agenttrace CLI, a local append-only log that never runs the commands it records. Use when a task needs a local trace of exact command text, outcomes, operations or lifecycle notes. Native Claude Code and Codex hooks record shell and tool activity automatically when installed; manual recording covers every other runtime.
---

# agenttrace

`agenttrace` (tool package `DotNetAiWorkbench.AgentTrace.Tool`) appends events to a local, append-only store. It never executes a recorded command, changes an agent decision, reads a transcript, or connects to a model or MCP server. It records what happened: either events the agent reports, or events observed at documented native hook callbacks.

Use the existing CLI directly while carrying out your agent session. This is an operational instruction, not a product integration task. Do not create tracing scripts, wrappers, instrumentation or dependencies. Do not trace the recorder's own calls.

Use `agenttrace --build-info` to diagnose the executing workbench build. Ordinary work uses the installed default; no version selection is required. For setup or explicitly authorized workbench development, see [Workbench operating instructions](https://github.com/carlrabbit/dotnet-ai-code-hygiene#local-workbench-setup).

## Recording mode

- **Hook-first (preferred when available).** When the assignment uses hook-first mode in an adopted repository and the operator has installed and trusted the hooks for your runtime, shell commands and tool operations are recorded automatically at the documented native hook boundaries. Do not repeat `command start`, `command end`, or `operation` calls for those actions; that would duplicate them. Runtime lifecycle events are automatic; do not manually duplicate them with `start` or `stop`. Use optional marks for milestone outcomes and explicit annotations only for genuinely unobserved activity. Do not switch to per-command manual recording just because a gap is suspected; report the gap.
- **Manual (fallback).** For an unsupported or unconfigured runtime, record every command yourself as described below. Hook status (`agenttrace hooks status claude` or `agenttrace hooks status codex`) reports registration only; it does not prove runtime trust or live hook execution. Do not install or change runtime hooks or their configuration as part of ordinary work. For operator setup see [Hook-first recording](https://github.com/carlrabbit/dotnet-ai-code-hygiene#hook-first-recording).

## Keys

- `--session <key>` groups the events of one unit of work, for example `PR-45`. Choose it deliberately and reuse it. Hook recording uses the runtime's native session key, `<runtime>:<native session id>`, which `agenttrace sessions` lists.
- `--actor <key>` tells concurrent agents apart. Omit it only when a single actor works in the session. Hook recording uses the native actor: the session key, or `<session key>:<agent id>` for a subagent.
- Keys never gate recording. Lifecycle commands are annotations, not state changes.

## Recording a command manually (manual mode)

1. Before running, record the exact full command text:
   `agenttrace command start --session <key> --actor <key> --command "<exact text>"`
2. Run that same text yourself.
3. Afterwards, record the outcome with the same text byte for byte:
   `agenttrace command end --session <key> --actor <key> --command "<exact text>" --exit-code <n> --status <complete|failed|interrupted|incomplete>`

Supply `--exit-code`, `--status`, or both on `command end`. Pairing uses a deterministic fingerprint of the text plus the actor and an optional `--label`. Give identical overlapping commands distinct labels, because otherwise they pair first in, first out and the report flags the ambiguity. Manual events never pair with hook-observed events.

## Sensitive commands

For a command that may contain secrets, pass `--sensitive` on both start and end. AgentTrace then stores only an unkeyed SHA-256 fingerprint, the sensitivity flag, an optional label and the outcome, never the command text. A hash supports matching only. It does not protect a low-entropy secret from guessing, and the text can still appear in shell history. Never put a secret into a command or a label; this skill does not authorize reading or handling secrets.

Hook recording is fingerprint-only with the sensitivity flag by default. It stores command text only when the operator has set full capture for the repository with `agenttrace config capture --mode full`, and then only on command starts.

## Other events

- `agenttrace start|pause|resume|stop --session <key> [--actor <key>] [--note <text>]` add lifecycle annotations. Repeated or late calls are valid.
- `agenttrace mark --session <key> --note <text>` adds a timestamped note.
- `agenttrace operation start|end --session <key> --kind <kind> --name <operation-name> [--label <label>]` declare an operation. `external` and `mcp` are the usual manual kinds; any nonempty caller-selected kind is accepted. `operation end` also requires `--status`. Names belong to declared operations, never to commands.

## Reading a trace

Before final reporting, inspect the available report for the actual session in either mode. In hook-first mode no session key was supplied: find the recorded native session with `agenttrace sessions` in the adopted repository and use it only if you can identify it as your own from the recorded activity. If concurrent sessions make your own session uncertain, use `agenttrace report --all` and disclose the uncertainty rather than choosing an arbitrary session. Do not assume the milestone ID is the recorded session. Disclose meaningful gaps; do not reconstruct missing events or manufacture a runtime stop. Continue authorized work if tracing fails.

- `agenttrace sessions [--format text|json]` lists the session keys in the store.
- `agenttrace report --session <key> [--format text|markdown] [--out <file>]` renders a chronological report. For traces containing hook events, it states how many events are hook-observed and how many are manual, and which activity is agent-reported.
- `agenttrace export --session <key> [--format json|jsonl] [--out <file>]` exports raw events (JSON includes derived pairs). Hook events carry `source`; absent source means manual.

Durations are differences between separate UTC timestamps. Manual durations include the gap between your start and end calls; hook-observed durations are differences between hook callback timestamps. Neither is an exact process runtime. Reports show observed windows and unattributed gaps. A gap does not prove that no work happened, and it can come from missing hooks, untrusted hooks, or unwrapped commands.

## Storage

Without configuration, events append to JSONL under `.agenttrace/sessions/` in the repository. A root `.agenttrace.json` can select JSONL or SQLite, for example `{"schemaVersion":1,"storage":{"provider":"sqlite","path":"C:/AgentTrace/traces.db"}}`. Changing stores does not migrate earlier events. To measure a command, pass `--metrics <new-file>` outside the trace store; the record contains timings and counts, never note or command text, and the configured store and its lock are refused as destinations. Pass `--repo <path>` when the current directory is not inside a Git repository. Never edit trace files by hand; use the CLI.
