# Design and ownership {#slice-design}

The author maintains semantic content; the native template maintains presentation. See Section [@slice-roles] and the [native roles](#slice-roles). See [@slice-ownership], [@slice-figure] and [@slice-prepared].

| Input | Responsibility |
|---|---|
| Markdown | Semantic content |
| Template | Native presentation |
{#slice-ownership caption="Ownership of authoring inputs"}

1. Author the source.
   - Keep stable IDs.
2. Build the publication.

- Inspect the authored result.

## Native roles {#slice-roles}

An ordinary paragraph can contain **emphasis**, `yadg check` and an [external link](https://github.com/carlrabbit/yadg).

> Native fields are not cached text.

```powershell
yadg check --list
yadg build
```

```diagramforge {#slice-figure caption="Authoring component boundaries"}
architecture-beta
  group yadg(cloud)[YADG]
  service cli(server)[CLI] in yadg
  service core(server)[Core] in yadg
  service word(server)[Word] in yadg
  service ppt(server)[Presentation] in yadg
  service forge(server)[DiagramForge] in yadg
  cli:R -- L:core
  core:T -- B:word
  core:B -- T:ppt
  core:R -- L:forge
```

| Resource | Native role |
|---|---|
| Heading | Numbered outline level |
| Caption | Label and SEQ field |
{#slice-prepared caption="Representative native presentation resources"}
