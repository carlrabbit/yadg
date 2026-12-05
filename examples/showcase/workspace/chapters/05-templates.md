# Native templates {#templates}

A useful template begins as an ordinary finished document. Its design should be judged with realistic text, a table, a figure, a list and a real heading hierarchy. An attractive empty page is not evidence that a complex publication will remain attractive.

For this example, the independent Word proof and PowerPoint proof precede the derived templates. The templates replace selected dynamic content with visible controls while retaining the native presentation resources. The generated publications should then recover the intended content and appearance from the same semantic inputs.

## Word placement and presentation {#word-placement}

A section placement includes the selected heading and its body; a content placement excludes that heading. Placement controls are ordinary visible text, not Word content controls. This enables direct editing in the native application.

```text
{{section:architecture}}
{{content:cover-summary}}
{{figure:authoring-boundary}}
```

These three lines are literal examples, not active template controls in the source document.

A real Word heading uses a numbered outline, not typed chapter numerals. A real caption prototype contains one SEQ field and one caption placeholder. An ordinary reference to Section [@architecture] is therefore a Word field whose result can change when numbering changes. The same applies to the reference to [@input-ownership].

The template provides a separate character style for inline code, such as `yadg check`. Blockquotes and literal source blocks use paragraph presentation resources. Mixed nested lists use real numbering rather than manually typed bullet symbols.

## Prepared table roles

A prepared table owns its header and representative row layout. Markdown supplies the data rows, not their visible column geometry. The following table is rendered through a prepared template row, not the ordinary generated-table path.

| Resource | Native role |
|---|---|
| Heading | Numbered outline level |
| List item | Numbering and indentation |
| Caption | Label and SEQ field |
| Code | Character or paragraph style |
{#template-roles caption="Representative native presentation resources"}

See [@template-roles] for the roles used in this publication. A prepared row does not accept arbitrary merged cells or nested tables; the source must be compatible with the representative native row.

## Template-owned fields

The contents, figure index, table index and page numbers are native Word structures. Markdown does not supply their cached numbers. After build, field results may be stale; renderer finalization is responsible for evaluating the fields that the authoring operation established.

The [Word template authoring guide](https://github.com/carlrabbit/yadg/blob/main/docs/user/DOCX-TEMPLATE-AUTHORING.md) explains the complete control syntax and style resolution.
