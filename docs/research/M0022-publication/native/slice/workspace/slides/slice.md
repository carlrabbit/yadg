# Start with a prepared workspace {#content}

### Inspect and build

- Run `yadg check --list`.
  - Review the selected inputs.
- Run `yadg build`.
  - Inspect the native outputs.

See the [authoring guide](https://github.com/carlrabbit/yadg/blob/main/docs/user/AUTHORING.md). **{{value:edition}}**.

# Authoring components {#text-image}

## Explanation {#text}

### Shared semantics

Core owns shared content semantics and the DiagramForge adapter.

## Diagram {#image}

```diagramforge {#slice-slide-figure caption="Authoring component boundaries"}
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

# Which format owns which capability? {#table}

| Capability | Ownership |
|---|---|
| Semantic text | Both formats |
| Native fields | DOCX |
| Typed slide regions | PPTX |
| Diagram pictures | Both formats |
