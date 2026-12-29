# Native margins and reading order

The [design scale](../production/PHASE_9_ART_DIRECTION.md) now drives the campaign shell and frame. The root has a 24-unit inset each side, 4 above and 8 below. The clock joins its date and label at zero, keeps controls grouped, then separates distinct fields by 12. Default horizontal boxes resolve to 8, vertical boxes to 12. Shared page columns use 12 by default and the printed stock has a 16 by 12 default inset with 4 between lines. Specific print cuts, overlaps, custom margins and tight art alignments keep their own dimensions. Both the native theme and the individual controls are exercised.

## Before and after

Run phase9_spacing.gd in place of phase9_lab.gd using the [component procedure](PHASE_9_COMPONENTS.md) for both binaries. The same external driver runs on 103568e9 and the updated client. Compare with `python3 -B tools/qa/phase9_spacing.py "$OUT/fit318" "$OUT/fit320" result.csv` in a fresh destination. [Profile table](PHASE_9_SPACING.csv) retains independent hashes of bounds, frames and spacing samples. Profiles cover RU and EN, 1280×720, 1920×1080 and 2560×1440 at 100 and 125 percent. Each also resizes live. The first two states use the separate typesetting tab. Each of the remaining eleven uses the campaign scene.

Each pair measures 502 appearances of visible-in-tree boxes with two or more children, including below the fold and repeated controls on consecutive pages. Local separation overrides went from 373 to 113 and off-scale values from 266 to 84. Each run has 119 flush joins. There are 262 explicit spacing variations after migration. Local overrides receive no theme credit. This sample measures layout choices, not a count of unique controls or a global aesthetic score.

Compare the following unedited private captures in fit318 and fit320, in ru-1280x720-125.

- 03-council.png retains the two named portraits, the first keyboard selection and the adjacent motions. The table width changes from 847 to 845 logical units.
- 04-map.png retains the 402 by 48 two-line legend. The symbols and captions must fit inside the key.
- 07-chart.png keeps all 31 dates on a single row. The chart begins at y=626 instead of 638 in logical coordinates, exposing more of the next heading. The English 1080p control changes from 611 to 599. The Russian spend action retains 112 by 42.
- 09-confirm.png through 12-none.png exercise the cancel key, return to the same selection, a single posting and the empty search. The complete input checks remain in the base driver.

The 319 solution build was clean. The spacing verifier rejects missing states, unresolved theme values, wrong directions and stale native controls. There are still optical exceptions to review. A control on the current client separately exposed that Enter could re-enable an invalid cash amount. Keep that correction and the old ObjectDB diagnostic independent of spacing acceptance.
