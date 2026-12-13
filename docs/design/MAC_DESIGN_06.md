# Mac design review through wave 6

The source references are the Phase 5 production handoff, the workshop prototype and the four live prototype views. Compare the composition and reading order with the same window and language. The reference club, fixture, treasury, head count and result are examples. The native screens use the selected campaign.

## Local review

On the transferred Mac installation, launch `../Play.command` or `../Editor.command` from the directory above this repository. For a fresh restore of that installation, run the following from the Git root with the original private library available.

```sh
export GODOT_BIN=/Applications/Godot.app/Contents/MacOS/Godot
export TERRACE_DEV_LIBRARY="$(cd ../package/dev-library && pwd -P)"
python3 tools/qa/stage_workshop_fonts.py ../package/references/TERRACE_Workshop_Prototype.zip "$TERRACE_DEV_LIBRARY"
dotnet build Terrace.sln
dotnet test Terrace.sln --no-build
bash tools/qa/verify_phase6_journey.sh
```

The staging tool writes six original WOFF subsets into the external library and rejects conflicting files. Godot checks the hashes of both scripts before switching each family. Oswald SemiBold carries headings, IBM Plex Sans Semibold labels and IBM Plex Mono Medium figures. Regular text uses the packaged IBM Plex Sans. Missing faces fall back to the packaged fonts. The release asset allowlist is unchanged. The source bundle alone cannot reproduce private artwork.

## What to inspect

| Wave | In-game check | Source of truth |
| --- | --- | --- |
| 0 | Match the four reference views in RU and EN. Distinguish a checksum match, a decode and visible use. | Phase 6 asset register, Godot trace and screenshots |
| 1 | Change group and resize the window. Keep all destinations reachable. | Club palette, font subsets, kit icons |
| 2 | Change meeting place, use the room objects and open the journal. | Four room plates and the actual tenancy, agenda and ledger |
| 3 | Open a dispute, inspect declared positions, vote and check the minutes. | Meeting room plate, portraits and eligible voters |
| 4 | Start with an empty workshop draft. Choose RU or EN for the stencil, insert One City, undo, redo, edit and save. Review the quote before ordering. | Two fabric cuts and two text layers. Cost and staffing follow the actual lettering and geometry. |
| 5 | Try the six venue backgrounds and switch between the block and the wide view. | Five original supporter poses with six garment variants. Flags move in the illustrative preview when motion is enabled. |
| 6 | Order a revision, play, inspect the paid artwork and the actual display, then reload. | The fixture and its recorded payment, holders and outcome. The preview crowd never supplies actual attendance. |

## Repeat the additional checks

Run on a desktop with the environment above. Set `TERRACE_QA_TRACE_ART=yes` to print decoded art and face names. Each invocation needs its own capture directory.

```sh
for lang in ru en; do
  for mode in club-print seat-geometry; do
    route=terrace_display_chain_route
    if [ "$mode" = seat-geometry ]; then route=assembly_table_route; fi
    export TERRACE_CAPTURE_DIR="$(mktemp -d)"
    echo "$TERRACE_CAPTURE_DIR"
    "$GODOT_BIN" --path src/Terrace.Client --windowed --resolution 1280x720 \
      --rendering-method gl_compatibility --audio-driver Dummy --max-fps 100 \
      --script "$PWD/tools/qa/$route.gd" --quit-after 6000 -- "--language=$lang" "--$mode"
  done
done
```

The seating check uses copies of the visual controls for 2, 4, 6, 8, 12 and 16 seats. It creates no campaign members. Add `--large-ui` for the larger presentation. The stencil check exercises pointer and keyboard input, quote and payment, camera changes, the paid revision and the position of the recorded holders.

## Limits

The room and council show portraits and annotations over fixed artwork. Club colours change in the interface and the stencil. The room photography keeps its original colours. Fabric folds and holder positions are illustrative projections. Sparse groups place up to 16 recorded holders along the visible hem. A replay has no invented attendance, weather or minute-by-minute events. Lower controls may require scrolling on short windows or with enlarged text. The stencil is an editable starting point for the existing tools. No campaign schema or simulation rules change here.
