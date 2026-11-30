# DiagramForge Submodule Workflow

YADG embeds DiagramForge from the pinned source submodule at `third-party/DiagramForge`. The authority for the dependency contract is [DIAGRAMFORGE.md](../specs/DIAGRAMFORGE.md). This note covers daily work.

## Clone and initialize

```powershell
git clone --recurse-submodules https://github.com/carlrabbit/yadg
```

For an existing checkout:

```powershell
git submodule update --init --recursive
```

A GitHub ZIP of the parent repository does not contain submodule contents. Use Git to obtain them, or the build fails with the checkout instruction above.

## Verify the pin

`eng/check-diagramforge.ps1` checks that the parent gitlink, `eng/diagramforge-pin.json` and the submodule `HEAD` name the same full commit. It never moves the submodule.

```powershell
./eng/check-diagramforge.ps1
```

`./eng/validate.ps1` runs this check. Developer validation accepts local changes inside the submodule so DiagramForge can be modified while you work. Release candidates require a clean submodule:

```powershell
./eng/check-diagramforge.ps1 -Strict
```

## Work on DiagramForge

1. Enter the submodule and create a branch from the pinned revision on the fork's integration branch:

   ```powershell
   git -C third-party/DiagramForge fetch origin yadg
   git -C third-party/DiagramForge checkout -B my-fix origin/yadg
   ```

2. Make the change. YADG builds and tests against the same working tree, so run `./eng/validate.ps1` as usual.
3. Commit and push the submodule commit to the fork first:

   ```powershell
   git -C third-party/DiagramForge commit -am "fix: describe the change"
   git -C third-party/DiagramForge push origin HEAD:yadg
   ```

4. Record the parent change: update `eng/diagramforge-pin.json` and the gitlink in one commit. Push with submodule checking:

   ```powershell
   git push --recurse-submodules=check origin <branch>
   ```

Do not rebase or force-push the fork's `yadg` branch. Keep earlier pinned revisions reachable. To take a newer upstream revision, fetch `jongalloway/DiagramForge` into the fork, merge the chosen revision into `yadg`, and then record the new pin as above.

## Release candidates

`./eng/pack.ps1` runs the strict check before restore and inspects the produced `.nupkg`. It fails when the submodule is missing, mismatched, dirty or untracked, and when the package does not bundle `DiagramForge.dll` and its MIT notice or depends on a separate DiagramForge package.

```powershell
./eng/pack.ps1
```

## Disconnected pickup

To build without network access after the repository is available, stage the exact submodule contents and the ordinary SDK restore cache ahead of time (for example, by running the normal restore once while connected). The build does not fetch DiagramForge at build time.
