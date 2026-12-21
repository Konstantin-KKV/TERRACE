
# V202 · One carrier, one cloth

The old resolver counted the entire gate list once per booking. It would also render only the first of two raised banners. Both defects were observable independently. A booking now takes one person for every started three metres of fabric, in receipt order. Inadequate crews leave the roll unused and release the available hands for the next order. The preview uses projected places. Settlement uses the actual gate list. A suggested move checks earlier claims on the new day before releasing the old one.

A lifted banner keeps its crew on the appearance and its new history references, linked to the booking. Only those people remember carrying it. Museum entries name them. V167 validates against ordered receipts, participants, memories and wear records. Older entries with four public keys retain their original aggregate count. There is no backfill of unknown names.

## Verification

- Banner369 passed 40 focused persistence cases. A v20 assertion initially caught the new format. The test now checks the new v167 record as well as a reconstructed legacy v20 entry, including v20 re-save, paid repair and rejected forged costs. New cases cover a reserved move becoming unavailable, occupied hands, duplicate holders and reusing a rolled 6 m banner away without paying twice. Rail368 passed 14 simulation checks. 19 observer tests passed.
- Native run-2doksr85 exposed a visual omission on manual review even though four scripted journeys passed. On the final step368 build, run-ahzk8adl passed eight journeys with 48 captures. Two 6 m pieces and two attendees raised only the first, which ended at 92. The second stayed at 100. Two 3 m pieces used one attendee each, each ended at 92 and both were visibly present. Validate painted count and serial order in preview, result and after reload. Stand cover and rest routes also passed in RU and EN. Folds reflect fabric type. Loose hand flags remain outside the reuse evidence.
- The independent clone of 055a09a verified every Git object and restored 423 simulation and 1,491 persistence tests. All 1,914 passed. Its internal app passed two isolated save/reload pairs on Intel. The recovery directory includes 19 preview images, a cumulative 1,261-image archive and six byte-checked recordings. These are historical examples across builds. The executable and source bundle predate V201 and V202.
