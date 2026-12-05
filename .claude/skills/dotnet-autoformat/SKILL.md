---
name: dotnet-autoformat
description: Format C# source with the dotnet autoformat tool inside a Git repository. Use when asked to apply, initialize or check the workbench mechanical .NET formatting. Mutating runs rewrite files in place and require a clean Git checkpoint, so only run them on files the user asked you to format.
---

# dotnet autoformat

`dotnet autoformat` (tool package `DotNetAiWorkbench.Autoformat.Tool`) applies the workbench's fixed mechanical C# formatting to a Git repository: a managed `.editorconfig` policy, C# syntax and readability canonicalization, and SDK style and whitespace passes. It is an independent mutator. It does not run semantic review and does not read Hygiene profiles, approvals or review state.

Use `dotnet autoformat --build-info` to identify the executing workbench revision. For local setup, session pinning, deployment and authorized hotfixes, see [Workbench operating instructions](https://github.com/carlrabbit/dotnet-ai-code-hygiene#local-workbench-setup). Follow the workbench revision and hotfix authority specified by your milestone.

Use it when the user asks you to format or normalize C# source, or to establish the formatting policy. Do not use it to review code quality or to inspect a diff; read the repository and its Git diff for that.

## Before you run it

- Run it from inside the target Git repository. Outside one, the command stops and changes nothing.
- Every mutating run requires a clean Git worktree and index and a valid `HEAD`. If the check refuses, stop and report it. Do not stash, reset, commit or discard the user's changes to get past it.
- Mutation is the default. There is no check-only or preview mode, and the `--check` and `--changed` options are rejected. To see what it would change without touching a working repository, run it in a disposable clean checkout and read that checkout's Git diff.
- Running the command grants no permission to change files outside the scope the user gave you.

## Commands

- `dotnet autoformat init` establishes or validates the managed `.editorconfig` policy block. It does not normalize source.
- `dotnet autoformat normalize [paths...]` canonicalizes C# syntax and readability layout, applies the SDK style fixes, and then applies SDK whitespace formatting. Running `dotnet autoformat [paths...]` with no subcommand does the same.
- `dotnet autoformat format [paths...]` applies SDK whitespace formatting only.
- Add `--no-restore` to skip the SDK formatter's implicit dependency restore, and `--output json` for a machine-readable report.
- `dotnet autoformat skill show` writes this skill to stdout. `dotnet autoformat skill sync --target <skills-root>` installs it. Neither formats code.

Paths are repository files or folders. Explicit files must be `.cs` files, and paths outside the repository are rejected. With no paths, every `.cs` file under the repository root is selected.

`normalize` and the default mode need the managed policy. If it is missing or has drifted, the command stops and reports it. Run `dotnet autoformat init` to establish the policy, then review the `.editorconfig` change before formatting source.

## After a run

- Read the report's changed and selected counts and any notices. Inspect the Git diff before you commit or report success.
- If a phase fails, the command reports the failure and leaves edits in the working tree. Do not assume the tree is clean or rerun blindly. List the changed paths and recover them explicitly with the user's agreement.
- To measure a run, pass `--metrics <new-file>` with a path outside the repository. It writes one JSON execution record and a compact stderr summary; stdout and the exit code are unchanged. The file must not already exist.
- A construct that must keep its written form can carry `// autoformat:retain <rule-id> -- <reason>`. Add one only for a real, specific reason, and never to avoid a change you have not examined.
