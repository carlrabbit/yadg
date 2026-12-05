# Workbench tooling (M0023)

Status: operative after M0023 A1 adoption and merge. Updated 2026-12-05 by owner decision to permit repository-wide normalization. Existing accepted milestones retain their contracts unless explicitly amended.

Tool provider: local .NET AI Workbench, approved source revision f2c7991f9b186f2ae644c706e9f6f613b7e77424, version 0.13.0-preview.0. No automatic installation, upgrade or shared activation. Future tool revision changes are explicit planning decisions.

## Deployment

Import missing WORKBENCH_SOURCE and WORKBENCH_HOME from user scope into current PowerShell process only, without printing paths. Use Workbench eng/use.ps1 to pin the approved existing deployment; check dotnet autoformat --build-info and agenttrace --build-info from consumer directory for approved clean revision and common deployment ID. Independent shells pass same WORKBENCH_REVISION and environment. On mismatch stop; no activation. Use synchronized .claude/skills or .agents/skills provider instructions.

## AgentTrace

Central local SQLite store C:/AgentTrace/YADG/traces.db selected by tracked root .agenttrace.json; all YADG worktrees share it. No cloud-synced live store. Keep .agenttrace/ ignored; original JSONL history is separate and preserved. Do not overwrite or migrate stores automatically.

Use one work key YADG-Mxxxx per milestone and one actor per independent execution attempt (implementation-01, correction-01, etc.; reuse on resume of same attempt). Start as early as feasible after preflight, note task type, known executor model or unknown, planning revision, implementation baseline and deployment identity. Resume/pause/stop as appropriate; stop on normal, blocked or paused exit, note actual outcome. On unexpected termination preserve unmatched events.

Record material commands (formatting, build/test/validation, significant failure/retry) and meaningful external/MCP operations using embedded AgentTrace skill. Pair exact command text and actual outcome, no trivial command bookkeeping or recursive tracing. Do not add wrappers or fake events. Avoid secrets/private content; use sensitive mode where appropriate. No raw database publication.

After substantive completion or blocked handoff, stop then generate Markdown report and JSON export locally under C:/AgentTrace/YADG/reports; inspect and transfer sanitized copies to G:/My Drive/Transfer/YADG-Mxxxx for planner review, preserve valid JSON, disclose redactions. Use attempt-specific filenames rather than overwrite history. No mandatory transfer on routine pause. Planner analyzes across milestones/actors, repeated failures, retries, command and validation cost; no analytics subsystem or agent compliance metrics.

## Autoformat

Use standalone dotnet autoformat, not Hygiene. Run `dotnet autoformat normalize` from the YADG repository root as the normal repository-wide mechanical formatting operation. It may normalize files unrelated to the current functional change; no changed-file inventory or mandatory path list is needed. Use explicit paths only when a narrower operation is useful or required by an accepted milestone. Incidental formatter changes within a submodule working tree are not an adoption blocker; no special submodule exclusion check is required. Do not commit or publish submodule changes or change the pinned dependency revision without separate authorization. Start from clean agent-owned Git checkpoint; never stash/reset/clean user work. Inspect actual diff for behavior preservation; keep mechanical formatting separate from functional changes when practical, and normalize before final affected-code validation. No mandatory repeated run or idempotence verification. Minor subsequent whitespace/layout changes are not a YADG acceptance defect; report consequential provider issues separately. No SDK upgrade, warning changes or code-style enforcement in builds. On mutation failure inspect actual edits before recovery; do not rerun blindly. Use existing canonical validation as specified by milestone, not an additional provider test suite.

## Boundaries

No Hygiene, provider changes, new CI, release or validation infrastructure, unauthorized third-party commits or dependency pin changes, or persistent environment modifications. Preserve accepted milestone scope and tool authorization. Report unavailable required tools or failed required operations; never silently substitute a different deployment or store.
