# Motivation {#motivation}

Technical publications often combine two kinds of work. Authors maintain requirements, decisions, architecture descriptions and explanations. Editors and template designers maintain the presentation that makes those ideas readable and useful in an organization. When both are embedded in the same manually maintained file, routine content edits can also disturb layout, numbering and consistency.

YADG separates these responsibilities without giving up native Office documents. Markdown is a practical representation of headings, paragraphs, tables, lists and references. Prepared Word and PowerPoint documents carry the typography, layout, numbering, fields and editable presentation structures that matter to the receiving application.

---

The objective is not to reproduce every feature of every document editor in Markdown. It is to preserve a useful semantic vocabulary and make presentation an explicit, reusable asset.

> **Content is not layout.** A stable source describes what the publication says; a native template describes how it is presented.

This separation also helps teams review changes. A content change can be discussed in a text diff, while a template change can be evaluated by inspecting the resulting native document. Both remain intentional changes to the publication.

For the architectural boundary see Section [@architecture] and the [authoring components](#authoring-boundary). For the exact role of templates, see Section [@templates] and the placement rules in Section [@word-placement].

## A realistic example

This report and its companion briefing are two distinct publications about the same product. They share a visual identity but do not assume that a document chapter is a slide. A technical report benefits from complete sentences, references and detailed explanations; a briefing needs concise text, deliberate regions and a limited amount of information on each slide.

The example uses a small amount of real product narrative and a separate diagram atlas. The atlas is a reference for syntax and layout families, not a benchmark or a claim that every possible diagram fits every page.
