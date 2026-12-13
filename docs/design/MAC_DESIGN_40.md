# TERRACE on Mac · campaign design review 25–40

This work continues [the previous review](MAC_DESIGN_24.md) from commit `10ec85c` on `mac/phase-6`. Run `tools/qa/mac_workspace.sh` to print the physical project path, repository, branch and revision. It checks for the Mac baseline without moving the checkout or changing the directory that opens in Codex.

## What to inspect

| Wave | In-game check |
| --- | --- |
| 25 | Compare the club room with its source environment. Inspect a compact 720p display before looking at large captures. |
| 26 | Check the Oswald heading, IBM Plex Sans label, IBM Plex Mono figure and PT Serif copy. The staged kit supplies the display face. Packaged fallbacks remain available. |
| 27 | Tab through settings, paper forms, lists, menus, focus marks, tooltips and scrollbars. Check selected and disabled controls separately. |
| 28 | Inspect the paper and graphite surfaces, rule weights and mounted photographs. Private textures stay in the local library. |
| 29 | Rent a room, publish an issue and make a banner. Check the accession against the wall, then switch between morning, day and evening. This previews lighting. The simulation clock and match date stay fixed. |
| 30 | Select a speaker at the council. Check the highlighted seat and declared positions. The small paper slip appears when the layout has room. No uncast vote contributes to the tally. |
| 31 | Open a member's record. Age comes from the campaign date. Admission, appearances, banner work and changes of office link to available records. A portrait does not change just because time passes. |
| 32 | Select another group in the iceberg. Review the visible tier, confidence, confirmed contacts, open reports and known grievances. The unknown count remains a question mark. There is no reconstruction of past hidden tiers. |
| 33 | Compare home, visiting, planned, cancelled and resolved tickets. League rounds use the stored fixture schedule. Same-city clubs and international friendlies have separate captions. The current fixture model has no cup tie or title-decider designation. |
| 34 | Compare partial deployment with the full rehearsal. Scarves rise in occupied rows. People holding the hem are excluded. Reduced motion stops rehearsal movement. The rehearsal density is illustrative. |
| 35 | Mark a pair of layers, pin one, try to move it, release the pin, reflect, duplicate and undo. Compare the material, cost, deadline and holder figures. The picket and rake cuts reuse validated stencil types. |
| 36 | Select a city with recorded group away visits. The year selector groups stamps by fixture and links each ground to its match. One trip with several visitors produces one line. Private trips are excluded. |
| 37 | Check the acquisition year selector when the current museum shelf spans multiple years. Follow a source back to its object. Toggle a long signed issue between columns and reading copy. Printing and reading use the same stored text. |
| 38 | Check the short heading tint when switching workspaces. The reduced-motion setting disables it. Page turns use the existing effects channel. |
| 39 | Resume a large campaign. Its file reads, parsing and validation start while Godot constructs the interface. Scene and resource changes stay on the main thread. The existing overlay blocks input until the result is bound or an error is shown. |
| 40 | Run the screen matrix, targeted routes below, persistence tests and the two-language payment and restart journey. Check the PNGs visually as well as reading the logs. |

## Save compatibility

The group selection and pins belong to a draft. They reset when loading a different design. Each batch action is one undo step. Pins protect the contents of the layer, including against undo that would overwrite or remove it. Copies have new identities. The group ink uses the existing palette so that the quote and printed cells share one set of colours.

A reflection reverses the order of cells along the horizontal axis after rotation. The letters themselves remain readable glyphs. Both the text renderer and the material mask use the same coordinate transformation. An existing save with no mirrored layers retains its previous format selection. Once a **saved revision** contains reflected geometry, its campaign requires format 30, including when a later revision removes that reflection. Use a separate slot if a campaign also needs to open on an earlier installation. The loader rejects reflected data relabelled as format 29.

## Reproduction

Use the Mac Godot .NET desktop runner and the staged library. Run the [matrix and baseline checks](MAC_DESIGN_24.md#reproduce-the-review) in a new output directory. Commands below exercise the additional routes. The document capture uses the library to test the rented room.

```sh
export GODOT_BIN=/Applications/Godot.app/Contents/MacOS/Godot
export TERRACE_DEV_LIBRARY="$(cd ../package/dev-library && pwd -P)"
for lang in ru en; do
    TERRACE_CAPTURE_DIR="$(mktemp -d)" "$GODOT_BIN" --path src/Terrace.Client \
        --windowed --resolution 1280x720 --rendering-method gl_compatibility \
        --script "$PWD/tools/qa/document_reading_route.gd" -- \
        "--language=$lang" --room-proof --large-ui --qa-draw
    TERRACE_CAPTURE_DIR="$(mktemp -d)" "$GODOT_BIN" --path src/Terrace.Client \
        --windowed --resolution 1280x720 --rendering-method gl_compatibility \
        --script "$PWD/tools/qa/terrace_display_chain_route.gd" -- \
        "--language=$lang" --club-print --linked --qa-draw
done
```

The room test follows the same object from the museum to the wall, verifies all three light selections and checks that no visible object button overlaps the banner. The document test compares both restored columns to the original pair and the single column to the saved article. The linked-cut test checks locking, scope, copy and undo before paying for the unmodified print. The native captures use dummy audio. They do not measure perceived sound quality.

## Verification on the Mac

The initial extended matrix contained 720 PNGs in 40 configurations. After the rented-room overlap and the wrapping at 125 percent were corrected, the 14 UI views were recaptured in all 40 configurations. Four additional room journeys covered RU and EN at both scales. The full headless pass covered 87 scenarios. Eight relevant scenarios ran again after the room fix. The visual check was a sample. Image dimensions, hashes and nonblank frames were checked across the sets.

The historical format 16 fixture took 3,733 and 3,833 ms from Continue to a ready frame on two final runs, compared with 5,115 ms in the prior review. Personal career took 213 and 208 ms. First opening of the workshop took 195 and 177 ms, with subsequent visits around 80–88 ms. The 3,500, 200 and 150 ms targets respectively are still open. These are local observations from a debug client at 1280 × 720. They are not release-build guarantees.
