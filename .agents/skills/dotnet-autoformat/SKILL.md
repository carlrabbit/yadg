---
name: dotnet-autoformat
description: Format C# source with the dotnet autoformat tool inside a Git repository. Use when asked to apply, initialize or check the workbench mechanical .NET formatting. Mutating runs rewrite files in place and require a clean Git checkpoint, so only run them on files the user asked you to format.
---

# dotnet autoformat

`dotnet autoformat` (tool package `DotNetAiWorkbench.Autoformat.Tool`) applies the workbench's fixed mechanical C# formatting to a Git repository: a managed `.editorconfig` policy, C# syntax and readability canonicalization, and one combined SDK pass (whitespace plus the approved style fixes) for normalize, or whitespace only for format. A repository can also opt in to a fixed Biome policy for JS/TS, JSON, CSS/SCSS, HTML, Markdown and YAML sources (see below). It is an independent mutator. It does not run semantic review and does not read Hygiene profiles, approvals or review state.

Use `dotnet autoformat --build-info` to diagnose the executing workbench build. Ordinary work uses the installed default; no version selection is required. For setup or explicitly authorized workbench development, see [Workbench operating instructions](https://github.com/carlrabbit/dotnet-ai-code-hygiene#local-workbench-setup).

Use it when the user asks you to format or normalize C# source, or to establish the formatting policy. Do not use it to review code quality or to inspect a diff; read the repository and its Git diff for that.

## Before you run it

- Run it from inside the target Git repository. Outside one, the command stops and changes nothing.
- Every mutating run requires a clean Git worktree and index and a valid `HEAD`. If the check refuses, stop and report it. Do not stash, reset, commit or discard the user's changes to get past it.
- Mutation is the default. There is no check-only or preview mode, and the `--check` and `--changed` options are rejected. To see what it would change without touching a working repository, run it in a disposable clean checkout and read that checkout's Git diff.
- Running the command grants no permission to change files outside the scope the user gave you.

## Commands

- `dotnet autoformat init` establishes or validates the managed `.editorconfig` policy block. It does not normalize source.
- `dotnet autoformat init --biome` opts the repository root in to the fixed Biome policy by creating only `biome.json`. It never merges, migrates or overwrites an existing configuration: a different `biome.json`, a `biome.jsonc`, or both is refused with reconciliation instructions and no changes.
- Biome-supported sources need the exact project-local dependency: `bun add --dev --exact --linker hoisted @biomejs/biome@2.6.10`. Autoformat never downloads or uses a PATH, shim or Bun-provided Biome.
- Explicit paths are relative to the repository root, whatever the invocation directory. Mixed C#/Biome selections run C# first and Biome second in one checkpoint. Standalone folder discovery skips `node_modules`.
- `dotnet autoformat normalize [paths...]` canonicalizes C# syntax, applies SDK whitespace formatting together with the approved SDK style fixes in one combined SDK invocation, and then applies the readability layout. Running `dotnet autoformat [paths...]` with no subcommand does the same.
- `dotnet autoformat format [paths...]` applies SDK whitespace formatting only.
- Add `--no-restore` to skip the SDK formatter's implicit dependency restore, and `--output json` for a machine-readable report.
- `dotnet autoformat skill show` writes this skill to stdout. `dotnet autoformat skill sync --target <skills-root>` installs it. Neither formats code.

Paths are repository files or folders, and paths outside the repository are rejected. Explicit `.cs` files go to the C# pipeline. Explicit files with a Biome extension (`.ts .tsx .js .jsx .mjs .cjs .mts .cts .json .jsonc .css .scss .html .md .yaml .yml`, case-insensitive) go to Biome only when the root is adopted. Any other explicit file is skipped with a notice. With no paths, every `.cs` file is selected and, in an adopted repository, every tracked Biome source is selected too; an unadopted repository skips its Biome candidates with a notice.

`normalize` and the default mode need the managed policy when `.cs` sources are selected. If it is missing or has drifted, the command stops and reports it. Run `dotnet autoformat init` to establish the policy, then review the `.editorconfig` change before formatting source.

Biome requires an exact project-local install in the repository root: `bun add --dev --exact --linker hoisted @biomejs/biome@2.6.10`. Autoformat runs only that repository-local native executable. It never installs or downloads Biome, never invokes Bun for formatting, never falls back to PATH, and stops before any change when the install is absent or mismatched. Commit the policy and the installed dependency state before a mutating run. Biome `format` applies formatting only. Biome `normalize` also applies the curated, fixed JS/TS rules (`biome.style.*`, `biome.complexity.useOptionalChain`, `biome.suspicious.noVar`) and import organization, including fixes that Biome classifies as unsafe. Those rewrites can change runtime or type behavior, so review them and fix any regression by hand. Use a native `biome-ignore` suppression for a local exception.

## After a run

- Read the report's changed and selected counts and any notices. Inspect the Git diff before you commit or report success.
- If a phase fails, the command reports the failure and leaves edits in the working tree. Do not assume the tree is clean or rerun blindly. List the changed paths and recover them explicitly with the user's agreement.
- To measure a run, pass `--metrics <new-file>` with a path outside the repository. It writes one JSON execution record and a compact stderr summary; stdout and the exit code are unchanged. The file must not already exist.
- A construct that must keep its written form can carry `// autoformat:retain <rule-id> -- <reason>`. Add one only for a real, specific reason, and never to avoid a change you have not examined.
