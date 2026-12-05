# Planning Extension — .NET AI Workbench (pilot)

ID: `dotnet-ai-workbench`
Version: `0.1.0`
Provenance: YADG-authored pilot extension, not a provider-issued release. Tool and embedded skill contracts derived from carlrabbit/dotnet-ai-code-hygiene commit f2c7991f9b186f2ae644c706e9f6f613b7e77424 (0.13.0-preview.0). No upstream extension existed at preparation. Review before reusing or upstreaming.

## Applicability

Applicable to implementation and correction planning in a consuming project that explicitly adopts Autoformat and/or AgentTrace. Autoformat applies to authorized C# changes only; AgentTrace applies to each applicable implementation/correction session, including documentation-only sessions if the project selects that scope. No retroactive changes to ready milestones. No Hygiene integration. Planning/review alone does not require execution tools on the planner's host.

## Workflow instructions

- Setup/adoption: resolve an approved tool revision, deployment identity, executor access, skill roots, storage/privacy, formatting policy and source scope. Use provider-owned skill bytes; do not overwrite local edits automatically. Distinguish tool runtime SDK from consumer SDK.
- Milestone planning: derive concrete command paths, scope, clean-checkpoint procedure and permitted mutations from project authority; specify trace key, actor, command/operation coverage, and failure policy. Preserve instructions in milestone or referenced engineering authority, not chat alone. Do not require the implementer to discover this extension.
- Prompt generation: include actual session-entry instructions before normal edits, including process-local deployment selection and trace start/resume. Include skill locations and completion/exit reminders. Correction prompts carry the same accepted requirements.
- Autoformat completion: checkpoint only authorized agent changes; normalize explicit eligible paths under the chosen policy before final affected-code validation. Inspect all edits, report actual outcome, never silently widen scope. No check-only/changed mode exists. A dirty worktree or failed mutation requires inspection and safe recovery, not blind rerun. No product-completion formatting on incomplete sessions unless explicitly required.
- AgentTrace: record start or resume, pair material shell commands with exact text and actual outcome, pair material external/MCP operations where observable, and stop on normal, blocked or paused exit; pause/resume annotations describe interrupted work. Trace commands themselves need not be traced. Do not invent missing outcomes after unexpected termination. Use sensitive mode only for permissible commands; never log secrets or confidential content. Report meaningful outcomes after stop; keep raw events local and share only authorized sanitized summaries.
- Review: inspect actual source/config diff, validation and observed trace evidence. Distinguish tool, extension, planner and executor problems; missing events are not evidence of no work. Apply existing amendment rules if changing accepted obligations.
- Release/documentation/guide workflows: apply only relevant authorized scope; no new publication gate or automatic software installation.

## Prerequisites and failure handling

Pin exact approved Workbench source revision and deployment ID; verify build-info from actual consumer directory. Independent shells need the same process environment. Provider CLI help and pinned skills govern command mechanics. Planner resolves unavailable tooling or incompatible policy before adoption; do not silently substitute Hygiene or upgrade SDKs. Required operations that fail are reported and block affected completion unless a specific accepted pilot fallback applies. No new hooks, wrapper, evidence registry or validation host is required.
