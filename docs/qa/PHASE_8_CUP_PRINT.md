# V433 · One game, two dates in the newspaper

P8-038. The existing [rail amendment](PHASE_8_CUP_RAIL.md) and fanzine systems now meet on the cup page. After the first result and a paid return train, the assembly can spend 30 for a signed collective print run of 20 through the existing press. The next issue has to wait seven days. The report uses the actual first result and the date and kickoff known at press time. The payment, text and original notice remain fixed. The fixture ID resolves the current handout in the workshop and cup desk, using the same kickoff as the stand.

| Seed 15 | Fixture | Rail paid | Refund on 15 September if cancelled | Readers travelling / cancelled |
| --- | --- | ---: | ---: | ---: |
| Keep Wednesday | 16 September 2026, 20:00 | 90 | 0 | 2 / 0 |
| Transfer to Saturday | 19 September 2026, 14:00 | 90 | 45 | 2 / 0 |

One payment for printing in all four cases. No Wednesday distribution after transfer, exactly one dated circulation receipt even when nobody read a copy, and a single fixture and imprint two years later. A stale proof, modified price and cancelled train cannot incur another charge. A new proof after the change prints the new date. Older issues use their existing fixture links and no migration.

427 simulation and 114 selected persistence tests passed including five CupPrint checks. Export cup-press.json with TERRACE_QA_PRIORITIES_OUT and the CupPrint filter. Run phase8_cup_print.gd --capacity with --wednesday and --saturday, then phase8_cup_rail.gd --capacity --saturday without buying an issue. Six final Godot runs in studio1099 (RU 1280×720 and EN 1920×1080) exercised the current workshop text, dated handout, save and reload, both dates, readers and match link. The initial four passed but visual review found the collective copy mentioned a nonexistent editor. The corrected routes also assert the collective wording. The existing home display restrictions remain in force.
