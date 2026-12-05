---
name: dotnet-agenttrace
description: Record agent-declared session events with the agenttrace CLI, a local append-only log that never runs the commands it records. Use when a task needs a local trace of exact command text, outcomes, declared operations or lifecycle notes under a caller-chosen session key.
---

# agenttrace

`agenttrace` (tool package `DotNetAiWorkbench.AgentTrace.Tool`) appends the events that you report to a local, append-only store. It never executes a recorded command, observes a process, or connects to a model, hook or MCP server. You run each command yourself with your normal tools and then record what happened.

Use `agenttrace --build-info` to identify the executing workbench revision. For local setup, session pinning, deployment and authorized hotfixes, see [Workbench operating instructions](https://github.com/carlrabbit/dotnet-ai-code-hygiene#local-workbench-setup). Follow the workbench revision and hotfix authority specified by your milestone.

## Keys

- `--session <key>` groups the events of one unit of work, for example `PR-45`. Choose it deliberately and reuse it.
- `--actor <key>` tells concurrent agents apart. Omit it only when a single actor works in the session.
- Keys never gate recording. Lifecycle commands are annotations, not state changes.

## Recording a command

1. Before running, record the exact full command text:
   `agenttrace command start --session <key> --actor <key> --command "<exact text>"`
2. Run that same text yourself.
3. Afterwards, record the outcome with the same text byte for byte:
   `agenttrace command end --session <key> --actor <key> --command "<exact text>" --exit-code <n> --status <complete|failed|interrupted|incomplete>`

Supply `--exit-code`, `--status`, or both on `command end`. Pairing uses a deterministic fingerprint of the text plus the actor and an optional `--label`. Give identical overlapping commands distinct labels, because otherwise they pair first in, first out and the report flags the ambiguity.

## Sensitive commands

For a command that may contain secrets, pass `--sensitive` on both start and end. AgentTrace then stores only an unkeyed SHA-256 fingerprint, the sensitivity flag, an optional label and the outcome, never the command text. A hash supports matching only. It does not protect a low-entropy secret from guessing, and the text can still appear in shell history. Never put a secret into a command or a label; this skill does not authorize reading or handling secrets.

## Other events

- `agenttrace start|pause|resume|stop --session <key> [--actor <key>] [--note <text>]` add lifecycle annotations. Repeated or late calls are valid.
- `agenttrace mark --session <key> --note <text>` adds a timestamped note.
- `agenttrace operation start|end --session <key> --kind <external|mcp> --name <operation-name> [--label <label>]` declare an external or MCP operation. `operation end` also requires `--status`. Names belong to declared operations, never to commands.

## Reading a trace

- `agenttrace sessions [--format text|json]` lists the session keys in the store.
- `agenttrace report --session <key> [--format text|markdown] [--out <file>]` renders a chronological report.
- `agenttrace export --session <key> [--format json|jsonl] [--out <file>]` writes the raw events and derived pairs.

Durations are differences between separate UTC timestamps. They include the gap between your start and end calls, so they are not exact process runtimes. Reports show observed windows and unattributed gaps. A gap does not prove that no work happened.

## Storage

Without configuration, events append to JSONL under `.agenttrace/sessions/` in the repository. A root `.agenttrace.json` can select JSONL or SQLite, for example `{"schemaVersion":1,"storage":{"provider":"sqlite","path":"C:/AgentTrace/traces.db"}}`. Changing stores does not migrate earlier events. To measure a command, pass `--metrics <new-file>` outside the trace store; the record contains timings and counts, never note or command text, and the configured store and its lock are refused as destinations. Pass `--repo <path>` when the current directory is not inside a Git repository. Never edit trace files by hand; use the CLI.
