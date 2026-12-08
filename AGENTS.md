# Agent Instructions

## Default implementation path

For implementation work:

1. Read the active milestone in `docs/milestones/`, including its implementation responsibility and planning context.
2. Read `docs/ENGINEERING.md`.
3. Read only the project-authority documents explicitly listed by that milestone.
4. Inspect relevant source and test files.
5. For a substantive milestone, use its planner-seeded obligation ledger `.execution/<milestone-id>.md`: preserve every seeded obligation ID, update statuses as work proceeds, and reconcile every obligation before declaring completion. Work-package decomposition is yours.

Ordinary implementation does not read `.guide/system/` or the external guide repository.

## Planning and other non-implementation work

For milestone planning, implementation review, guide updates, documentation synchronization, release-readiness planning, or research curation, start at `.guide/system/README.md`. It routes to the applicable workflow of the pinned shared planning methodology. Do not modify files under `.guide/system/`; upgrade the whole snapshot together with `.guide-profile.json`.

## Coordination metadata

During ordinary implementation, ignore unless explicitly in scope:

- `.guide/system/`;
- `.guide-profile.json`;
- `.guide-sync/`.

These files support planning and documentation synchronization. They are not ordinary implementation authority.

## Scope discipline

Do not:

- invent project semantics that are absent from the milestone or project authority;
- treat generated DOCX/PDF artifacts as source authority;
- move Microsoft Word/Office Interop dependencies into the Office-independent authoring core;
- replace visible text template tags with Word content controls unless project authority is explicitly changed;
- introduce a generic test pyramid requirement; YADG uses integration-first validation where boundary behavior materially determines correctness;
- perform broad documentation synchronization unless explicitly requested.

Own technical delivery and reason independently. Adapt technical recommendations, architecture and verification when live evidence warrants it, preserving actual product requirements, compatibility commitments and authorization. Explain consequential deviations and evidence. Seek owner clarification only for a specific unresolved product-intent or authorization issue; continue independent work. Preserve current ledger progress across resumed or detached handoffs.
