# Editable presentations {#presentations}

A PowerPoint template contains tagged prototype slides. The Markdown source chooses a logical layout and supplies the title and region content. The native prototype owns positions, fonts, static artwork and formatting examples.

The sixteen standard layouts combine text regions, image regions and native editable table regions. All sixteen selectors are used across seventeen slides; the reusable image layout appears twice. A section slide contains only a title. A title slide and a content slide have one text region. Multi-region layouts use explicit region selectors. These selectors may repeat on different slides; they are not document reference IDs.

![Illustrative anatomy of a local example workspace](../images/workspace-anatomy.png){#workspace-illustration}

The illustration in [@workspace-illustration] is a local PNG depicting the workspace's inputs and result sets. It is not a screenshot of a YADG graphical interface.

## Typed regions

An image region holds one image or supported identified diagram. Text and tables cannot be mixed into it. Images are contained within the configured region without distortion. Native editable table regions retain representative cell formatting and the template's column proportions; the source must match the column count.

An ordinary text region can contain short paragraphs, headings and supported lists. A diagram is an SVG picture, not an editable collection of graph nodes. An authored PowerPoint hyperlink to an external URL can remain clickable; Word-style internal numbered references are not slide navigation.

The accompanying overview deck uses every standard layout at least once. Its text is shorter than this report because the meaning and geometry of a presentation differ from those of a flowing document.

For the supported presentation contract consult the [presentation guide](https://github.com/carlrabbit/yadg/blob/main/docs/user/PRESENTATIONS.md).
