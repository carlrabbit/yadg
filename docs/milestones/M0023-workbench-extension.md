# Milestone — Workbench planning-extension adoption and pilot

**ID:** M0023
**State:** ready
**Type:** migration (engineering-migration)
**Base:** YADG main f0cab7c7ef5d24339fd332572d6ea24ccd89aba3; guide v1.2.0; baseline latest Luna or Haiku.
**Authority:** docs/ENGINEERING.md, AGENTS.md, global.json, Directory.Build.props, eng/validate.ps1, .gitmodules; this milestone is operative for the pilot. The unregistered .guide/extensions/dotnet-ai-workbench/EXTENSION.md is a planner-owned candidate; do not read guide methodology or reconstruct provider policy.

## Goal and target capability

Evaluate and, if safe, adopt the standalone Autoformat and AgentTrace tools and the reusable planning extension. Deliver working consumer setup and real observed pilot evidence, not a new YADG feature. Registration is authorized only following successful compatibility checks. A failed bounded experiment is a valid diagnostic outcome but is not successful adoption; report BLOCKED for unfulfilled obligations and return to planning. M0022 is separate and unchanged.

## Architecture and invariants

Provider revision f2c7991f9b186f2ae644c706e9f6f613b7e77424, tool version 0.13.0-preview.0; local deployment only. Preserve SDK 10.0.400/latestFeature/no prerelease, net10.0, warning policy, package/public contracts, Office independence, fixtures, DiagramForge gitlink and its entire working tree. No broad baseline reformat in this pilot: authorize only src/Yadg.Core/ValueSubstitution.cs as the real normalization target, and then future changed tracked first-party C# files explicitly named by their milestones. Do not use bare normalize, folder paths or --changed. No source semantic changes; if the selected file is already canonical, use a disposable whitespace perturbation in the separate pilot worktree, never commit it as product work. Do not transplant historical experiment branch changes.

Run the compatibility experiment in a dedicated local implementation worktree on the planning branch from the accepted planning revision (or an implementation branch from that exact revision), with exact initialized DiagramForge submodule. Treat this branch/worktree as disposable until adoption succeeds; the implementation commits remain the proposed PR changes, not a second cherry-pick workflow. Use a clean checkpoint and commit only agent-owned pilot configuration/changes to the dedicated branch after review; no stashing/resetting/cleaning user work. If the formatter rejects SDK 10, cannot scope safely, produces semantic changes, or causes validation failures attributable to its policy, preserve a sanitized diagnostic, leave adoption inactive and return to planning. No SDK override, warning suppression, provider hotfix, tool installation, activation, or changes outside the authorized repository. Restore existing declared dependencies is permitted. No changes to existing canonical validation or release scripts. The experiment is bounded to one initialization, one selected-file normalize and one repeat for idempotence; ordinary corrective retries only for routine execution mistakes. No broad rewrite.

## Acceptance and material obligations

- **AC-01:** Verify both tools resolve to the approved clean source revision and same deployment ID; pin that deployment across actual execution shells without persistent environment changes.
- **AC-02:** Establish Autoformat managed .editorconfig with init, review policy, and prove compatibility with unchanged YADG SDK/warning policy; retain configuration only on successful adoption.
- **AC-03:** Synchronize the two embedded skills to .claude/skills (Claude/Luna/Haiku executor) and .agents/skills (portable executor); preserve ownership records, verify exact bytes against skill show, do not force overwrite.
- **AC-04:** Register the planner-authored candidate extension ID dotnet-ai-workbench version 0.1.0 in .guide-profile.json only after AC-01/02/03/05/06 pass; preserve all other metadata. Candidate stays outside snapshot.
- **AC-05:** Execute real scoped normalization, inspect diff and repeat for idempotence; verify canonical YADG validation passes and protected paths unchanged.
- **AC-06:** Exercise real AgentTrace command pairs and lifecycle, normal and paused/resumed/correction paths, and truthful failure recording; preserve local trace privacy and show sanitized evidence.
- **AC-07:** Planner/reviewer independently checks discovery and generates a sample subsequent handoff from the registered extension and durable engineering instructions, without changing M0022 or inventing a product task. Implementer supplies evidence and requests this review; planner owns this obligation's verification, implementer records actual disposition.
- **DOC-01:** Establish durable engineering instructions in docs/ENGINEERING.md or linked docs/engineering/WORKBENCH.md, including the accepted operations below and scope/failure rules; add root .agenttrace/ ignore before first trace; no raw events tracked.
- **DOC-02:** Record concise pilot outcomes, actual commands, deployment ID/revision, validation, limitations and observed overhead/failure attribution in completion note. No invented measurements or generic feedback gate.

## Execution obligation ledger

Planner-seeded .execution/M0023.md. Preserve IDs and update truthful dispositions. The tracked seed is transport only; follow existing YADG untracked operational-state policy: before the first clean-checkpoint formatter run (and before validation), copy seed to a temporary file outside repo, remove tracked seed via git rm --cached on the implementation branch, commit that transport removal, restore seed as ignored local file if needed. Keep local ledger for review; do not commit operational state in final PR.

## Operational instructions

At earliest feasible entry, import missing WORKBENCH_SOURCE/HOME from user scope into process only (do not print values). Use PowerShell 7. Check both build-info outputs, then run & (Join-Path $env:WORKBENCH_SOURCE 'eng/use.ps1') to select current deployment; verify exact approved source revision and common deployment ID, record ID; subsequent independent shells set WORKBENCH_REVISION to that ID (or invoke use.ps1 -Revision ID) and import the same two variables. Recheck both commands in actual consumer directory. If unavailable/mismatched, stop; no activation. Perform the minimal .gitignore change and checkpoint it before first trace; if working tree is not agent-owned/clean, stop. Record these pre-trace steps in completion note.

Use default local JSONL storage; session key YADG-M0023-<first 8 chars of accepted planning commit>-<unique attempt suffix chosen once>, actor implementer-01 (new actor for a distinct agent, reuse key on resume). Record key in local ledger. Commands:
- agenttrace start --session KEY --actor ACTOR; on resume use resume (and start if new session segment; lifecycle markers are annotations).
- Before each material non-sensitive shell command, including skill sync, init, normalize, Git checkpoint and validation: agenttrace command start --session KEY --actor ACTOR --command EXACT; run exact text yourself; immediately capture exit code; agenttrace command end --session KEY --actor ACTOR --command EXACT --exit-code N --status complete|failed|interrupted|incomplete (choose actual status, omit unknown code). Use identical text and label if overlapping. Never record trace commands recursively. For material external/MCP operations use operation start/end --kind external|mcp --name NAME and actual status. No secrets, private paths or document content in recorded commands/notes; if needed use --sensitive both ends and avoid secret arguments entirely.
- Sync: dotnet autoformat skill sync --target .claude/skills; agenttrace skill sync --target .claude/skills; repeat for .agents/skills. Compare installed SKILL.md to exact skill show output via byte-preserving native redirection or hash of captured raw stdout; verify ownership, rerun sync unchanged. Checkpoint skill/config changes before formatting. Do not force on conflict.
- From clean repo root: dotnet autoformat init; inspect .editorconfig diff; checkpoint accepted init. Run dotnet autoformat normalize src/Yadg.Core/ValueSubstitution.cs --output json. Inspect changed paths, whitespace and syntax differences; reject out-of-scope or semantic changes. Commit accepted agent-owned change as independent formatting checkpoint; rerun identical normalize from clean state; expect no source diff. If already canonical, commit a whitespace-only perturbation on a separate disposable scratch branch/worktree from the clean checkpoint, normalize there, verify the original canonical file is restored byte-for-byte, and retain the original file on the implementation branch. No perturbation commit enters the PR. Do not fabricate changed count.
- Run ./eng/validate.ps1 after final formatting, capture full exit and results. If a failure leaves partial edits, inspect and report rather than blind rerun.
- For pause: agenttrace pause --session KEY --actor ACTOR then stop; on resumed session record resume; on completion or blocked exit stop before final report. For sudden termination, next session marks interruption and reports any unmatched events without fabricating outcomes. Exercise a deliberately harmless failing command (git rev-parse --verify refs/heads/__m0023_nonexistent__) and record actual failure; verify ref absent first. Exercise pause/stop/resume in a bounded pilot segment, label a simulated correction as simulation, not real independent session. An actual correction session when needed uses same accepted contract. On trace failure stop if possible and report missing events; do not claim complete trace.
- agenttrace report --session KEY --format markdown; agenttrace export --session KEY --format json (local only). Inspect report for actual pairing and lifecycle; share only sanitized excerpt/summary, not raw events. Record trace-stop result in completion note. No automatic external upload.

## Validation

Windows interactive developer host, PowerShell 7.7.0 and SDK 10.0.403 selected under existing global.json; .NET 11 RC SDK/runtime also installed. **Checked by supplied workstation preflight:** both CLIs run with matching clean f2c7991f source and version, user-scope environment variables point to existing dirs. **Documented:** provider commands and scope from pinned embedded skills; ordinary YADG Tier 2 on Windows and initialized submodule. **Assumed/routine preflight:** common deployment ID is available through actual build-info/use.ps1, clean accepted checkout and submodule initialization; fallback stop without persistent changes. Implementation feasibility: direct CLI steps and Git inspection, no novel algorithms. Verification feasibility: real CLI on same host, canonical YADG validation; compatibility is a bounded reversible experiment with explicit rejection above, not presumed success.

Check baseline SDK and target metadata before/after; compare git diff against accepted baseline and check git submodule status, fixture hashes and protected file paths; no third-party, SDK/project/validation script changes. Inspect actual formatter diff (not only counts), repeat from clean checkpoint; run existing Tier 2 exactly once after final accepted changes unless affected inputs change. Inspect report/export for actual successful and failed pairs, start/stop, pause/resume, no claimed exact runtime or model thinking time. git check-ignore .agenttrace/sessions/test.jsonl and git ls-files ensure traces/operational state absent from final tracked files. Independently review skill bytes and registration/version against candidate. No Office matrix or package/release validation: no consumer/runtime behavior change; release qualification remains separate. No formal new human gate; ordinary planner PR review verifies AC-07.

## Documentation and other obligations

Required: engineering policy, trace ignore, skills, conditional registration. Conditional: policy and selected source normalization only if compatibility passes. No-op: guide snapshot, profiles, AGENTS routing, product specs, completed milestones and M0022. Deprecated: none. Manual review: formatter diff and trace evidence, planner checks extension composition. Future sessions use explicit changed first-party C# file list from milestone, clean checkpoint, normalize then final validation; tracing applies to implementation and correction sessions including doc-only. Preserve current contract for existing ready milestones unless amended. No deferred sync hint required. Provider extension upstreaming is a separate decision; this is a project-authored pilot.

## Completion note

**Outcome: BLOCKED — returned to planning.** The bounded compatibility experiment did not produce successful Autoformat adoption: the selected-file normalization was not idempotent (AC-05). Per the milestone, the managed policy and normalized source were reverted, the extension was not registered (AC-04), and the policy remains inactive. The Workbench skills, trace ignore, transport-seed removal, engineering guidance and AgentTrace lifecycle evidence are retained.

### Pre-trace steps (in order)

1. Imported `WORKBENCH_SOURCE` and `WORKBENCH_HOME` from user scope into the process only (values not printed; not present in the process environment at start).
2. `dotnet autoformat --build-info` and `agenttrace --build-info` both reported `0.13.0-preview.0`, source revision `f2c7991f9b186f2ae644c706e9f6f613b7e77424`, `sourceState: clean`, deployment ID `f2c7991f9b186f2ae644c706e9f6f613b7e77424-20261205T100816Z-c568bd93`.
3. Ran the Workbench `eng/use.ps1` (no `-Revision`, pinning the active deployment) and reran both build-info checks; the same deployment ID was reported. `WORKBENCH_REVISION` was set per process only. No activation, installation or update was performed.
4. Committed the minimal `.gitignore` change (`.agenttrace/`, commit `133b9bc`) after confirming `git check-ignore` matches the trace store, before the first trace.

### Trace evidence

- Session key `YADG-M0023-38074edd-a1`, actor `implementer-01`, default local JSONL storage under the ignored `.agenttrace/` directory. Raw events are not tracked and are not shared.
- Final state: stopped on blockage. `agenttrace report` shows 78 events, 35 paired commands, 5 reported failures, 2 starts with no matching end, 0 unmatched ends, 0 ambiguous pairs, 0 cross-actor overlaps. Observed command coverage 00:05:24; the remaining 00:04:53 of the observed window is unattributed gap (not model thinking time).
- Lifecycle exercised: start, pause, stop, resume (same key), stop on blockage. Failure recorded truthfully: `git show-ref --verify --quiet refs/heads/__m0023_nonexistent__` (absence check, exit 1) and `git rev-parse --verify refs/heads/__m0023_nonexistent__` (deliberate failure, exit 128).
- Correction path: **simulated** within the same session (marked as a simulation); no independent correction session was run.
- Not exercised: sudden termination and the next-session interruption path.
- Known trace imperfections, disclosed rather than repaired:
  - Two harness invocations were recorded as failed (exit 1) because `cmd.exe` could not resolve `dotnet`/`agenttrace` in this shell; they were replaced by a process-based capture that is recorded as complete. These were harness errors, not formatter or tool results.
  - Two `cmd /c` command starts have no end because a helper call passed an invalid `--status` argument; they appear as unmatched starts.
  - The `dotnet autoformat init` start was recorded without `--output json`, which was used in the actual run. The recorded text is therefore not an exact match for that run.

### Operations and results

| ID | Result | Evidence |
|---|---|---|
| AC-01 | Done | Both tools report the approved revision and common deployment ID from the consumer directory; pin is process-only. |
| AC-02 | Not adopted (reverted) | `init` produced `.editorconfig` (commit `827a23a`). A Release build with unchanged SDK 10.0.400/warning policy passed with 0 warnings. Adoption then failed at AC-05, so the file was removed by the revert commit (`7782561`). |
| AC-03 | Done | `skill sync` created `dotnet-autoformat` and `dotnet-agenttrace` under `.claude/skills` and `.agents/skills` with `.workbench-skill.json` ownership records (commit `afc4759`). Bytes equal `skill show` output for all four files (SHA-256 match). Unchanged rerun reported `unchanged` for all four. |
| AC-04 | Not done | Registration withheld: prerequisite AC-05 failed. `.guide-profile.json` still has `planningExtensions: []`. Candidate `.guide/extensions/dotnet-ai-workbench/EXTENSION.md` unchanged. |
| AC-05 | Blocked (non-idempotent) | First scoped normalize (`src/Yadg.Core/ValueSubstitution.cs`, 1 file) changed 194 lines; token-level review shows only added braces around single-statement bodies and explicit local types for `var` with identical target types, no semantic change (commit `e606837`). The identical repeat changed the file again (brace and `with` layout placement only; 24 insertions, 11 deletions) and was therefore not a fixed point. The repeat diff was kept as a sanitized diagnostic outside the repository, and the working-tree change was discarded. The source is back to the `main` base. |
| AC-06 | Done with limitations | Command pairs, lifecycle and failure paths recorded as above; trace outcome reported; no raw events shared. |
| AC-07 | Pending planner (not performed here) | Requested planner verification of discovery and composition. Not applicable as an approval of composition because no registration exists. |
| DOC-01 | Done | `docs/engineering/WORKBENCH.md` (commit `c58a0c9`), linked from `docs/ENGINEERING.md`; `.agenttrace/` ignored before the first trace. The guide states that Autoformat is inactive and gives its future operating rules. |
| DOC-02 | Done | This note. |

Transport seed: `.execution/M0023.md` was removed from the index in `796c1c6` and retained locally as an ignored file. Operational state is not committed.

### Validation

- Compatibility build (before normalization, with the policy file): `dotnet restore Yadg.slnx` exit 0; `dotnet build Yadg.slnx --no-restore --configuration Release` exit 0, 0 warnings, 0 errors.
- Code-style probe (informational, not part of the canonical build): with `-p:EnforceCodeStyleInBuild=true` and `--no-incremental`, the generated policy's severities produced 651 errors (dominantly `IDE0011` braces and `IDE0040` accessibility modifiers) and 2 `IDE0004` warnings across the existing code. The canonical build does not enforce code style, so this does not affect YADG's current validation, but it confirms the generated policy is not compatible with enforced code style without a planner decision.
- Final canonical validation (`./eng/validate.ps1` once, on the final state at `c58a0c9`, before this note): exit 0; `Passed: 223, Failed: 0, Skipped: 0`; fixture provenance and hash verifiers passed; M0018 review-manifest consistency deferred by the script's own rule; repository hygiene verified.
- Protected paths: no net change against `main` under `src`, `tests`, `eng`, `third-party`, `global.json`, `Directory.Build.props`, `.gitmodules`, the solution file, `docs/specs`, M0022 and `.guide/system`. DiagramForge gitlink `cbb84ee` unchanged and its working tree clean.

### Observed overhead and attribution

- Per AgentTrace start or end call: roughly 0.3–0.5 s (UTC timestamp differences; not a measured process runtime).
- Longest recorded commands: `dotnet autoformat normalize` about 48–54 s per run; `./eng/validate.ps1` about 2 min 25 s; `dotnet autoformat init` about 11 s.
- Failure attribution: the two `cmd.exe` invocation failures and the `--output`/`--status` recording mistakes are harness or operator errors. The non-idempotent normalization is a formatter-output failure of the policy. The code-style probe failure reflects the generated severities under enforcement.

### Requests to planning

1. Decide whether a non-idempotent normalization is acceptable, or whether the pilot is abandoned, the policy severities are revised, or the file set changes. Any retry requires a new accepted experiment.
2. Decide whether the generated code-style severities (`IDE0011` and `IDE0040` as errors) are acceptable for a future enforced build.
3. Perform the AC-07 composition review. No extension is registered yet, so the review can only assess the candidate and the durable guidance.
4. Confirm whether sudden-termination tracing must be exercised before a later adoption.

Remaining blockers: AC-04, AC-05 and AC-07 depend on planning decisions above.
