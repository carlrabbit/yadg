# Design and ownership {#design}

YADG treats source content, configuration and presentation as three cooperating inputs. These are not interchangeable. The author decides what a table means and what values it contains. The template designer decides how the table should look. Workspace configuration supplies shared policy and explicitly named resources.

| Input | Responsibility |
|---|---|
| Markdown | Semantic content, logical order and stable IDs |
| YADG.md | Values, policies, diagram theme and named decks |
| Native templates | Placement, typography, fields and slide geometry |
| Local images | Source illustrations, with authored meaning |
{#input-ownership caption="Ownership of authoring inputs"}

The separation in [@input-ownership] also identifies where to repair a problem. Incorrect facts belong in the source. Incorrect body presentation belongs in the template. An unexpected theme may come from the workspace setting or an explicit native source override.

## A deliberate division of responsibility

1. Author the semantic content.
   - Write paragraphs and headings.
   - Identify tables and figures where references are needed.
2. Prepare native presentation resources.
   - Choose readable typography and spacing.
   - Establish genuine numbering, fields and editable slide regions.
3. Validate the combination before authoring outputs.

**Strict validation** is the normal path. It makes missing capabilities explicit instead of guessing at presentation or reference structure. Explicit YOLO mode can preserve content through documented degradations when a supported recovery exists. It does not convert invalid input into valid source.

A document template can place semantic sections in a deliberate order. This example does not depend on the filesystem's discovery order to arrange chapters. Stable identifiers are more than labels: they are the contract between source and placement. Read the [template chapter](#templates) for the concrete mapping.

The workspace's declared edition is **{{value:edition}}**. This is literal data supplied by configuration, not a version claim or Markdown macro.
