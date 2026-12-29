# A stable chapter row for the personal journal

[Day and match](PHASE_9_DAY_SPREAD.md) · [Earlier archive navigation](PHASE_9_REOPEN.md) · [Restored checkpoints](../production/PHASE_9_RECOVERY_POINTS.md)

The day spread comparison revealed a single Profile button wrapping to the next line. A loan or paid visit can also unlock Ticket auction and Shirts. Four real combinations now use the same fitting rule. Measure the actual buttons, reserve the Back button on the cover, reduce only side padding within 5–16 logical units and, when needed, reduce the gap from three to two. Still allow natural flow if a future title needs more than the whole row. Other desks keep their existing spacing. The same font at size 20, localized chapter names, action targets, enabled states and selection remain.

Run `tools/qa/phase9_journal_index.gd` from the isolated career slot. The four examples are the carer (12 buttons), away traveller (13), nonmember with a held ticket (14, use --capacity to enter the personal journal from group mode), and a member after a paid visit in Serbia (15). Select --member and --collection according to the roll and ticket. Use --observe to record the earlier client.

| Probe | Before | After |
|---|---|---|
| studio212 and studio214 at 125%, RU and EN | 6 of 8 cases wrapped | 0 of 8 wrapped |
| RU, 15 buttons, 1492 available | 1833 needed | 1489 needed |
| RU work area at 1280×720 and 125% with duties | 666 logical units high | 712 |
| EN work area at 1920×1080 and 125% with duties | 668 | 714 |

An early diagnostic asked Godot for the wrong font size property and waited for personal controls in a group save. Corrected both before measuring studio212. With studio214, all eight native cases passed. Live resizing for the full set ran through 1280×720, 1366×768, 1920×1080 and back with 100% and 125% at each stop. The other sets used both zooms at the starting size. 396 button observations checked visible bounds, minimum width, font size and separation. Profile opened with Enter, Escape returned to the cover, the pointer reopened the day and returned. The round trip left each personal save unchanged. Six additional native day checks repeated the 240 page samples and 96 focus requests with no gap or missed focus. The client built without errors or warnings. The dense row still merits human readability review.

The independent full branch restore at a83bd79b passed 447 simulation and 2,967 persistence cases in 778.82 seconds without skips. It predates the two journal changes.
