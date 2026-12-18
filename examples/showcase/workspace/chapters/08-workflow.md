# Authoring workflow {#workflow}

The example workspace is ready to inspect once it has been initialized. Start with a strict check and use the listed sources and templates to confirm that the intended inputs are selected.

```powershell
yadg check --list
yadg document inspect
yadg build
```

Build writes authored DOCX files to YadgPreWords and editable presentations to YadgPresentations. The sets are independently committed. A later deck failure does not imply that a previously committed document set was rolled back.

## Finalize and deliver

```powershell
yadg document render --renderer word --all
yadg document render --renderer libreoffice --all
```

These are alternative DOCX finalization operations, not a required sequence. The default is LibreOffice. Both produce finalized DOCX in YadgWords; LibreOffice also produces PDF in YadgPdfs. A successful renderer run replaces its generated result set. Save comparison copies elsewhere before running another renderer.

When the finalized document is satisfactory, publish it only to an intentionally selected destination.

```powershell
yadg document publish --publish-path ../YADG-Example-Published
```

The path is a sibling directory, not one of the source folders or generated result sets. This command replaces matching declared DOCX/PDF filenames; check the destination before invoking it. Use `yadg presentation publish` for the declared PPTX. Publishing does not implicitly build or render.

## Select a deck or direct inputs

The named overview deck can be checked or rebuilt independently:

```powershell
yadg presentation check --id overview
yadg presentation build --id overview
```

Direct authoring instead accepts explicit template and ordered source paths, and an optional standalone JSON v2 config. Direct mode does not read ambient YADG.md. For example, from a workspace root the minimal direct syntax is:

```powershell
yadg document check --template <template> --source <source>
yadg document build --template <template> --source <source> --output <docx>
yadg presentation build --template <template> --source <source> --output <pptx>
```

These are usage forms with placeholders, not commands to run unchanged against this multi-chapter example. A full direct run needs every required source and a standalone config declaring the same values and policies; do not combine direct options with a selected deck ID.

## Review checklist

- [x] Prepare the example workspace and local source resources.
- [ ] Check the actual discovered sources and template capabilities.
- [ ] Review authored documents and the editable presentation.
- [ ] Review finalized numbering, indexes and page layout.
- [ ] Choose a safe publication destination.

> Review the artifact in the application that will consume it.
>
> > A successful build establishes authoring success, not automatic visual approval.

For troubleshooting, inspect the reported source, object ID and template location. The [command-line contract guide](https://github.com/carlrabbit/yadg/blob/main/docs/user/COMMAND-LINE.md) describes the exit codes and stream boundaries.
