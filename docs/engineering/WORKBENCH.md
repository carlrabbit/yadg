# Workbench tooling (M0023)

Status: operative for YADG implementation and correction sessions. Autoformat is **not** adopted (see [Autoformat status](#autoformat-status)). AgentTrace is the active session-recording tool.

Tool provider: the local Agentic/.NET AI Workbench at revision `f2c7991f9b186f2ae644c706e9f6f613b7e77424`, tool version `0.13.0-preview.0`, local deployment only. Tools are never installed, updated or activated by an implementation session.

## Environment and deployment pin

- `WORKBENCH_SOURCE` and `WORKBENCH_HOME` are user-scope variables on the interactive developer host. Import them into the current PowerShell process only; do not print their values or persist them.
- Select the approved deployment for the current process with the Workbench `eng/use.ps1` (no `-Revision` pins the active deployment). It sets `WORKBENCH_REVISION` for that process only. Independent shells must pass the same deployment ID.
- Before any material use, check `dotnet autoformat --build-info` and `agenttrace --build-info` from the consumer directory. Both must report the approved source revision, `sourceState: clean` and the common deployment ID. On mismatch or absence, stop; do not activate another deployment.

## AgentTrace (active)

- Local JSONL storage under the repository-root `.agenttrace/` directory, which is ignored by Git. Raw events are never tracked, shared or uploaded.
- Session key: `YADG-M0023-<first 8 characters of the accepted planning commit>-<attempt suffix>` for the M0023 pilot; future milestones choose their own key once per attempt. Actor: one caller-selected key per distinct agent (for example `implementer-01`). Resume reuses the key.
- Start with `agenttrace start --session KEY --actor ACTOR`; resume with `resume`. Pause with `pause` and stop with `stop` on pause, completion or blockage.
- Before each material non-sensitive shell command (including skill sync, init, normalize, Git checkpoints and validation): `agenttrace command start` with the exact command text, run the command unchanged, then `agenttrace command end` with the same text, the actual exit code and an actual status (`complete`, `failed`, `interrupted`, `incomplete`). Trace-tool commands are not themselves traced.
- Material external or MCP operations use `agenttrace operation start|end --kind external|mcp --name NAME`.
- Commands containing secrets, confidential content or private paths must use `--sensitive` on both ends and must not carry secret arguments at all.
- Coverage: implementation and correction sessions, including documentation-only sessions. Do not invent outcomes for unmatched events after an unexpected termination; report them as unmatched.
- After stop: `agenttrace report --session KEY --format markdown` and `agenttrace export --session KEY --format json` are local evidence. Share only sanitized summaries in completion notes.

## Autoformat status

The M0023 pilot ran one initialization, one selected-file normalization and one repeat for idempotence on `src/Yadg.Core/ValueSubstitution.cs`. The repeat was not a fixed point, so adoption did not succeed. The managed `.editorconfig` and the normalized source were reverted and the policy is inactive. Skills remain installed. The unaccepted policy's diagnostics are recorded in the M0023 completion note.

Any future adoption requires a planner decision that revisits this status; implementers must not reintroduce the configuration or formatting changes silently.

## Autoformat operating rules (for a future accepted adoption)

- Scope: only explicit, authorized first-party C# file paths listed by the milestone. Never bare `normalize`, folder paths, `--changed` or a whole-repository run. No broad baseline reformat.
- Clean checkpoint first: the working tree must be clean and agent-owned before `init` or `normalize`. Commit accepted changes as an independent checkpoint; never stash, reset or clean user work.
- Each `normalize` run is followed by inspecting the actual diff (token-level for semantic changes), then a repeat from the clean checkpoint. A repeat that changes the file is a failed experiment.
- Reject any semantic change, out-of-scope change, SDK override, warning suppression or provider hotfix. Report the failure with a sanitized diagnostic and return to planning instead of retrying blindly; ordinary corrective retries are only for routine execution mistakes.
- Run `./eng/validate.ps1` once after the final accepted formatting and record its full exit and results.

## Scope and failure rules

- No Hygiene integration, no changes to canonical validation or release scripts, no SDK or warning-policy changes, and no changes to the DiagramForge pin or its working tree.
- Missing or mismatched Workbench tooling, a failed required operation or an unrecoverable trace failure blocks the affected completion; report it and do not claim the step as complete.
- Tracking gaps are evidence gaps, not evidence that no work happened.
