# P8-253 · Stand lettering

Under Workshop → Stand designs, insert the club stencil and select one text layer. The font control compares that layer's actual text in the club standard and four bundled faces. Back or Escape leaves the artwork alone. A choice is a normal layer edit, subject to locking, undo, redo, draft recovery and revision history. Different lines can use different faces. Lettering alone changes neither cost nor crew.

The paid design number and revision select the lettering on the stand, including partial deployments. The sketch, workbench, project and revision grids, quote, print proofs, match previews and recorded editions all follow the top visible layer. A font change counts as a visible revision difference, even with an unchanged colour pattern.

## Compatibility and scope

- Existing designs retain their former default. The default field is omitted. An explicit typeface anywhere in a retained stand revision requires format 82, including after reverting the latest revision to the club standard. The reader rejects unknown IDs, styles outside text layers, older formats containing a selected face and v82 without any selection.
- The font menu maps stable IDs to Roboto Condensed, IBM Plex Sans, PT Serif and PT Sans already listed with their OFL notices in the export allowlist. It accepts no external font file or path. The default follows the existing campaign theme. The private development kit is optional. Packaging checks verify the repository inventory only. Commercial clearance remains separate.
- Per-cell rendering consults actual font coverage and tries the other bundled faces. An asterisk identifies substitutions. An unavailable character prints as “?” and the original remains editable. This retains the existing grid of one UTF-16 code unit per cell. Complex shaping, combining sequences and supplementary-plane characters are outside this grid's supported repertoire. P8-254 and P8-255 retain their broader scope.

## Reproduction

Use a prepared .NET 8 / Godot 4.7.2 .NET worktree. Set GODOT_BIN to the editor executable. Set TERRACE_DEV_LIBRARY to the existing approved local development library for the first two runs. Each run creates a fresh isolated campaign.

```sh
dotnet build Terrace.sln --no-restore
dotnet test Terrace.sln --no-build
python3 tools/qa/check_release_assets.py src/Terrace.Client docs/assets/RUNTIME_EXPORT_ALLOWLIST.json
export TERRACE_QA_DRAIN_MANAGED_SCENES=1
run_typeface_route() {
    locale="$1"
    size="$2"
    shift 2
    export TERRACE_CAPTURE_DIR="$PWD/Local-TERRACE/font-$locale-$size"
    mkdir -p "$TERRACE_CAPTURE_DIR"
    "$GODOT_BIN" --path src/Terrace.Client --windowed --max-fps 75 --resolution "$size" \
      --rendering-method gl_compatibility --audio-driver Dummy --quit-after 6200 \
      --script "$PWD/tools/qa/phase8_font_route.gd" -- --language="$locale" --qa-draw --window-size="$size" "$@"
}
run_typeface_route ru 1280x720 --keyboard
run_typeface_route en 1920x1080
run_typeface_route en 1366x768 --without-local-kit
```

All three routes must emit `GODOT FONT PASS` with the requested size and locale and `samples=4 v82 draft=PTSerif paid=r1 archive=PTSerif`. Check the marker even if the engine exits successfully. Captures are `01-missing`, `02-faces`, `03-proof`, `04-deployed`, `05-edition`. The rehearsal checks the mixed sample ЯaǿΩ漢, verifies a real bundled substitute for ǿ in PT Serif, shows the replacement for 漢 and cancels without losing text. It then undoes and redoes a selection, pays for the chosen edition, inspects both faces on the deployed cloth, reloads the campaign and verifies actual archived label fonts and lettering.

Observed on the isolated Intel Mac worktree based on 417c31f: 416 simulation and 758 persistence tests passed. The allowlist passed. The existing RU lettering diagnostics route also passed at 1280×720. The new route verified keyboard selection at 1280×720 RU and pointer selection at 1920×1080 EN and 1366×768 EN without the private kit.
