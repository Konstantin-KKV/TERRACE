
# V212 · Moving a linked design

The active set uses marks already stored with the draft. The editor draws the union of the selected boxes. Pull the body of a marked cut or use arrows and all cuts translate by the same amount. One frame snaps to guides and stays inside the sector. A handle still resizes one cut. One quarter turn rotates the entire set within its bounding box, bringing the frame back inside the sector if necessary. A wide set that would not fit after rotation is refused. No migration or paid order mutation.

Escape abandons the current drag. A completed drag is one undo step. Pinning a layer also protects its relative stacking order when undo or redo would cross the pin. Hidden or pinned members block the whole operation. Clearing the set restores the individual tools.

## Native checks

Run tools/qa/phase8_{selection,set_turn,spacing,layers,draft}_route.gd with --qa-draw in RU 1280×720 and EN 1920×1080. Separately run workshop_transforms_route.gd with --compare-revisions and --lettering, in each language. Each route uses its own profile.

- Check the group frame and both layer positions across keyboard, blocked input, mouse drag, cancellation, undo and redo. Rotate unequal cuts, undo, redo, finish a full revolution and compare persisted layer arrays and the ledger.
- Check actual overlap pixels after mouse reorder, observe a newly pinned barrier to undo and its removal. Restore the draft and reopen the saved names.
- Undo and redo after payment, comparing campaign snapshots. Saving the recovered second revision preserves the first, the paid choreography and the exact transactions.
- Check zoom, pan, fit, resize, alignment, duplication, deletion, visibility, coverage, selection after changing views and the full window. The separate lettering test first reproduced a regression in both languages. The preview now exposes the actual inscription to accessibility clients instead of formatted record values. Compare ДОМ and END with the saved text.

Evidence under Local-TERRACE/p8 in studio397 (linked editing and spacing), studio399 (pin), studio400 (transform and corrected lettering), studio401 (settled draft). Debug build clean. The preview tests here do not certify every combination of material, letter and matchday deployment.
