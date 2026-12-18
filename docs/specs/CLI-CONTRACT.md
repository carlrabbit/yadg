# CLI contract

> **Current YADG 2.0 command contract:** The [M0029 domain and CLI contract](M0029-DOMAIN-CLI-V2.md) supersedes this document's earlier root inspection, schema-v1, and implicit-discovery rules. Use `document inspect styles/template`; no root inspection alias remains.

## Status and scope

Authoritative cross-cutting command/process contract introduced by M0021 Amendment A1. Applies to the distributed `yadg` .NET tool and development invocations of the same CLI. Command-specific semantics remain in AUTHORING-EXPERIENCE, CROSS-FORMAT-AUTHORING, PRESENTATION-AUTHORING, RENDERING and PUBLISHING and their applicable specializations; the M0021 DiagramForge migration takes precedence over retired Mermaid references. This specification resolves the CLI-tool profile gaps recorded in YADG PR 23; it is not a request for a new command architecture or a structured-output API.

## Invocation

The existing root commands and their supported subcommands/options remain the public surface except for explicit changes elsewhere. M0021 A3 adds the distributed developer diagnostic `debug cancellation` described below; other debug commands are not introduced. Use System.CommandLine; do not replace the parser. Invalid syntax, unknown command/option, missing or excess required command-line arguments and forbidden option combinations are invalid invocations. Validate these before commencing the requested operation or touching normal output. A supplied but unreadable/invalid input or configuration, authoring/renderer/packaging domain failure, dependency/runtime failure or unexpected ordinary application exception is an operation failure rather than a syntax error. Domain validation of a supplied value (e.g. unsupported renderer ID) is an operation failure unless the parser declares it outside the invocation grammar. Do not silently reinterpret invalid options or fall back from an invalid explicit input to defaults.

YADG does not require confirmation or interactive terminal input for ordinary CLI commands. Explicit selection of an existing operation authorizes its documented filesystem effects, not effects outside its scope. The existing interactive logged-on Windows user-session requirements for actual Microsoft Word/PowerPoint automation remain; redirected standard streams do not themselves make Office automation a supported service/headless execution mode.

## Streams and diagnostics

| Content | Stream |
|---|---|
| Successful operation result summaries, requested listings (including check --list), template inspection results | stdout |
| Requested root/subcommand help and product version | stdout |
| Errors, invalid-operation summaries, warnings, YOLO degradation diagnostics | stderr |
| Verbose progress, phase timing, dependency/runtime diagnostics and cancellation notices | stderr |

Keep useful human-readable diagnostic context and existing diagnostic identifiers for their continuing documented meaning. The same code may retain its meaning across different wording; retired Mermaid identifiers need not remain supported. An ordinary failure must not emit a misleading success summary. If a distinct result set was already committed by an earlier valid unit, truthful reports of that unit may remain; report overall failure separately. Diagnostics on stderr must not contaminate the requested stdout listing or successful result stream. Successful YOLO is still success with truthful visible degradation notices; stderr alone does not mean failure. Requested help is success; usage/help accompanying an invalid invocation belongs on stderr. No unsolicited version banner, credentials/secrets, stack trace or raw dependency output in normal results. Unexpected ordinary exceptions at the CLI boundary produce a concise actionable diagnostic and operation failure, preserving useful existing context; do not convert process-fatal conditions into artificial recovery.

Human-readable formatting/order is not a machine-readable API. No JSON, structured result protocol, new logging framework, configurable stream routing or exact text snapshots are introduced.

## Exit codes

| Code | Meaning |
|---:|---|
| 0 | Requested operation succeeds, including permitted YOLO degradations; requested help/version succeed. |
| 1 | Invalid CLI invocation (parser/command grammar, missing required arguments or incompatible option combination). |
| 2 | Valid invocation but requested operation fails (invalid content/config/path, dependency, renderer, application failure). |
| 130 | User interruption cooperatively acknowledged before successful completion. |

Normalize the top-level result rather than leaking arbitrary child-process or parser exit values. Errors cannot return 0; a nonfatal warning or successful YOLO degradation does not require a nonzero exit. If a runtime is forcibly terminated before the CLI can handle the interruption, the OS/shell determines the observed status; this is outside the cooperative 130 guarantee. No extra failure classes. Diagnostics distinguish causes.

## Configuration selection and precedence

Where the same setting is actually offered at more than one layer, use explicit invocation option > applicable configuration > documented default. This is not a universal configuration merge: only settings and overrides already supported by the relevant command are available.

| Mode | Applicable configuration |
|---|---|
| Workspace check/build and other workspace-aware authoring operations | Selected workspace's YADG.md; select workspace using existing explicit --workspace or current-directory/default workspace semantics. |
| presentation check/build --id | Selected workspace's YADG.md; validate global declarations and operate only on the named deck under the existing selected-deck contract. |
| Direct document/presentation check/build | Only explicitly supplied --config file; otherwise documented defaults. Never discover ambient YADG.md. |

`--config` and workspace `YADG.md` are mutually exclusive sources in these modes. Selected-deck --id cannot be mixed with direct --template, --source, --output or --config; --workspace is not a direct-mode option. No implicit user-global config, parent-directory config overlay, or generic environment-variable override. Existing workspace selection/discovery and OS/runtime-specific environment/PATH behavior are not new configuration sources.

Preserve command-specific anchors and filesystem contracts: caller-relative explicit direct paths and config-file selection, source-relative image paths subject to existing effective-root constraints, workspace-relative declared paths, and M0021's explicitly defined config-location-relative native theme path (including direct mode). Do not apply a blanket path anchor to every option. `--yolo` and `--verbose` remain invocation-local; no config writeback. `render --renderer` selects the documented renderer, default libreoffice; --renderer-path is only valid for LibreOffice. Render consumes authored intermediates without authoring or implicit build. For publish, explicit --publish-path overrides publish.path; without either, fail. Relative publication destinations are workspace-relative. Explicit publication must remain independent of malformed/unrelated authoring configuration, and configured publication reads only what it needs. Keep existing downstream and selected-deck isolation. Native DiagramForge source-theme precedence remains the separate library contract, not a CLI override rule.

## Help and version

Use existing System.CommandLine command discovery. Root `yadg --help` and supported subcommand `--help` must succeed without loading workspace/configuration or requiring Office or DiagramForge runtime input, and advertise the supported commands, options and required inputs. Do not expose retired command options or claim unsupported features. `yadg --version` and existing root alias `-v` print the YADG product version on stdout, exit 0, and do not load authoring inputs. Version identifies the actual executing package/version under existing release authority, not a dependency, stale global tool or ambient project. No custom help generator, extra aliases, or promises of exact formatting.

## Explicit template repair (M0026)

`yadg template repair <path> [--output <path>] [--dry-run] [--component <role>] [--layout <id>] [--columns <n>]` accepts exactly one existing local `.docx` or `.pptx` input. It never discovers workspace configuration or changes check/build/YOLO behavior. Explicit paths are caller-relative. Without `--output`, the new sibling destination is `<stem>.repaired.<extension>`; destination parent must exist, extension must match, and an existing destination or input alias is a conflict. Repair never overwrites an output. `--dry-run` performs the same planning and package validation in a private temporary copy and cannot be combined with `--output`.

DOCX defaults to all independent unresolved style roles; `--component` selects one of `heading1`…`heading9`, `unordered`, `ordered`, `caption`, `generatedTable`, `codeInline`, `blockquote`, or `codeBlock`. PPTX defaults to missing formatting samples across recognized prototypes. `--layout` selects one of the standard layouts, including a missing layout; a missing layout requires `--component prototype` to create it. PPTX components are `plain`, `heading`, `unordered`, `ordered`, `codeInline`, `title`, `region`, and `prototype`; `title`, `region`, and `prototype` require `--layout`. `--columns` is 1–8 and applies only when the selected table-bearing layout needs a native table. Detailed role construction and preservation rules are in [template styles](TEMPLATE-STYLES.md) and [template presentation](TEMPLATE-PRESENTATION.md).

The command stages a private package beside the destination, closes and validates it, checks cancellation before commit, then moves it without overwrite. Failed operations clean up their stage and do not publish partial output. A no-change repair still creates a byte-for-byte copy. Successful target, actions and warnings use the existing stdout/stderr split; invalid invocation is exit 1, package or conflict failure is exit 2, cooperative cancellation is exit 130. Repair summaries are human-readable, not a machine-readable API.

## Cooperative interruption (bounded)

Recognized user interruption (Ctrl+C on the supported Windows CLI, where the application receives and can handle it) requests cooperative cancellation. Use a minimal invocation-local cancellation flag/token and existing safe boundaries; no wholesale async conversion or generic cancellation framework. Distinguish a signal request from cancellation acknowledged at a safe checkpoint. Stop further processing as soon as the next safe checkpoint acknowledges the request; return 130 with a concise stderr notice, without a successful overall result or YOLO fallback. At minimum check before beginning each new document/deck or independent publication unit, before beginning renderer fallback, and before admitting each normal artifact/result-set commit. An operation/commit already in progress may finish to a consistent boundary; do not interrupt atomic replacement or delete prior valid artifacts simply because a request was made. Do not start a new commit after acknowledgement. Preserve previous committed outputs when cancellation precedes replacement; retain already committed independent results (e.g. publish siblings) under existing transaction rules. Clean up owned staging resources and renderer processes best-effort through existing disposal/finally mechanisms. Do not kill unrelated Office processes. Avoid changing the signal state for subsequent invocations.

No guarantee of immediate interruption inside synchronous DiagramForge, COM/UNO calls, filesystem copies or an in-progress commit; existing timeout policy remains. Forced termination or process crash cannot guarantee cleanup, rollback, or code 130. Deep propagation into renderer/library internals, cross-platform signal qualification, immediate abort/time-limit UX and extensive cancellation architecture are deferred. The minimum cooperative behavior in this section is required in M0021, not deferred.

## Developer diagnostic: cancellation

`yadg debug cancellation` is a developer/troubleshooting command, independent of any workspace, document, dependency input or Office application. It runs under the same production CLI Ctrl+C handler and cooperative checkpoint implementation as ordinary operations. It writes and flushes the readiness line `READY_FOR_CANCELLATION` on stderr, then waits for up to 60 seconds, checking the `debug-cancellation` boundary periodically without busy-spinning. An acknowledged actual Ctrl+C returns 130 with the normal stderr cancellation notice; timeout returns 2 with a concise stderr failure. Neither outcome produces a successful stdout result or changes files. `debug --help` and `debug cancellation --help` succeed on stdout without waiting. The readiness marker is a stable diagnostic handshake, not a new structured-result protocol. No other debug commands, authoring delay options, or simulated signal behavior are introduced.

## Verification

Exercise real process invocation rather than merely testing handlers. Use disposable fixtures and separate captured streams; assert exit classes and relevant diagnostic IDs/content, not exact formatting. Include successful result/help/version, unknown/malformed invocation, invalid explicit input/config, a successful YOLO recovery with warning/degradation on stderr, a fatal explicit DiagramForge failure in YOLO, conflicting direct/selected mode, and a direct config versus deliberately invalid ambient YADG.md. Verify explicit publish destination overrides configured path without authoring checks (and preserves unrelated files). Cover cancellation at deterministic safe-boundary test seam with sentinel previous bytes, later units not started, 130, no success or fallback, and owned temp cleanup; verify one actual supported Windows Ctrl+C process-boundary check through `yadg debug cancellation` on the installed candidate, waiting for its readiness marker before delivering the signal. An existing interactive console is sufficient; an optional readiness-driven helper must check actual signal API success and the exit/notice. The old timing-dependent authoring-workload test is superseded. Verify timeout failure and help economically. Deterministic existing boundary tests, not the diagnostic command, establish preservation of actual authoring, rendering and publication outputs. Record actual locus and status, never claim a kill or test-probe request as cooperative OS cancellation. Reuse M0021 isolated installed candidate to check help/version and representative exit/stream behavior; full installed CLI matrix belongs to release readiness.

**M0021 acceptance exception (A4):** The owner accepted the remaining unobserved actual Windows console Ctrl+C delivery for milestone completion, based on the implemented production handler, deterministic cancellation-boundary tests and installed diagnostic readiness/help/timeout evidence. The interactive observation above is not required to close M0021; record it as unverified/accepted, not passed. This does not change the required runtime behavior or constitute evidence of actual OS signal delivery. The full-duration diagnostic timeout has already been checked on the installed candidate and need not recur in the automated suite. Other validation and release requirements remain unchanged.

## M0024 native graphics target

M0024 adds standalone native graphics preview under the existing CLI conventions; see [native graphics integration](native-graphics-integration.md) for exact arguments, configuration selection, diagnostics, exit classes and safe output replacement. Existing command semantics are protected.

## Graphics preview specialization (M0024)

The command-specific source selection, configuration isolation, output path/commit boundary, diagnostics and cooperative cancellation rules for `graphics preview` are specified in [native graphics integration](native-graphics-integration.md). The common invocation and stream/exit rules remain in force.

## YADG 2.0 domain migration

M0029 introduces the breaking independent-domain, explicit-artifact and schema-v2 JSON contract. This contract supersedes earlier version-1 YAML, implicit source-discovery, root inspection, and downstream DOCX-only statements in this document. See [M0029 domain and CLI contract](M0029-DOMAIN-CLI-V2.md) and [the manual migration guide](../user/MIGRATING-TO-2.0.md).
