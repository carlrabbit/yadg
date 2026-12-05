# Milestone — <Title>

**ID:** <M00XX>
**State:** draft | ready | implementing | done
**Type:** feature | migration | investigation | documentation | release

## Goal and target capability

<Describe the coherent observable outcome. Agent-sized scope is encouraged; do not split solely because it is large for human implementation.>

## Architecture and invariants

<Document the results of rigorous change-impact analysis where material: intended behavioral changes, explicitly permitted secondary consequences or incompatibilities, protected existing contracts/invariants, and interactions among affected subsystems or operating modes. Make consequential boundaries precise; permission for a broad rewrite is not permission for unrelated changes. For consequential external or persistent mutations, identify authorized targets/actions and proportionate recovery/isolation precautions; implementation alone never implies execution authority. Bounded reversible architectural alternatives may be delegated with evaluation criteria and invariants. Resolve quality-critical internal design choices when material and specify the required approach, criteria or reviewed seed; distinguish binding design from adaptable details. Translate applicable rules into concrete obligations or precise accessible authority. Do not prescribe speculative implementation mechanics or invent extra sections merely to record analysis.>

## Scope and exclusions

**In scope:** <capabilities and relevant subsystem boundaries>

**Not in scope:** <real exclusions, not a file allowlist>

## Acceptance and material obligations

- **AC-01:** <Independently deliverable observable outcome A>
- **AC-02:** <Independently deliverable observable outcome B>
- **DOC-01:** <Direct documentation/migration deliverable, only if required>

<Preserve each material obligation, including separately required non-code deliverables. For substantive implementation milestones, seed exactly these applicable IDs in `.execution/<milestone-id>.md` before `ready`. For a genuinely trivial indivisible task, explicitly record why no ledger is needed. The IDs are a completeness inventory, not a one-test-per-criterion matrix.>

## Execution obligation ledger

**Ledger:** `.execution/<milestone-id>.md` <planner-seeded for substantive implementation milestones; or briefly justify omission for a genuinely trivial indivisible task>.

<Ensure all independently deliverable acceptance obligations are represented with the same stable IDs before `ready`. Implementers may choose implementation steps; they cannot silently discard seeded obligations.>

## Validation

**Milestone:** <Discriminating focused checks chosen from plausible consequential failures; when relevant, contrast allowed/disallowed cases and check cross-mode consistency or protected properties, with representative real integration fixtures. Choose checks across obligations by diagnostic value and against the authorized invariants. Name real targets/loci where material. For nontrivial verification specify distinguishing inputs/state, action, test boundary/doubles, independent oracle and relevant side effects where needed; retain material prior test guarantees and comparable measurement conditions when applicable.>

**Execution and verification feasibility:** <For substantive work: the configured executor and locus; material tool, access and permission prerequisites; implementation capability and verification route, including any design guidance or references needed for the executor to realize and assess the intended quality. Distinguish checked, documented and assumed capabilities; state authorized setup or alternative loci and routine preflights with fallbacks where needed. Resolve material gaps before `ready`. Record only material conclusions; no separate capability inventory.>

**Important risks:** <Plausible incorrect behaviors and protected-boundary violations that the chosen checks should expose; include focused mitigation where material.>

**Deferred to release:** <Packaged/installed consumer, real-repository, compatibility or platform qualification when applicable; otherwise none.>

<Only add specific release-stage or formal human gates at this milestone if explicitly justified by product behavior, project authority, or consequence risk. Expensive resumability is optional.>

## Operational instructions (if material)

<Specify or reference accepted session-entry operations, ordered post-change operations and session-exit operations, including applicable resume/correction behavior, parameters, ordering relative to validation and reporting, and failure handling. Include only operations that apply; routine execution operations need not have independent acceptance IDs. Omit this section when none apply.>

## Documentation and other obligations (if material)

<Direct project-truth updates, optional sync hints, necessary migration/review authorization. Omit this section if empty.>

## Completion note (filled after implementation)

<Write a concise durable record here, or link to the project-defined completion record: delivered outcome, focused checks/results, known limitations, and deferred release checks. No evidence-case ledger, proof register, or fingerprinted receipts by default.>
