
# V218 · Choose when to make the print

A real home date is now selectable under the projection. The original home and away rehearsal controls moved alongside it. The editing surface, material tools, live quote and saved-revision review remain in place. The selected fixture feeds the existing roster forecast, timing, order review and actual debit. Deadline is the fixture date minus preparation time. If today is later, move to a later fixture. A crew warning is a partial deployment forecast, not an automatic refusal. A booked or withdrawn order takes precedence over a fresh forecast. No new save field. The local selection is a planning choice until a confirmed order records the actual match.

## Checks

Compare the earlier reference and native frames from [V214](PHASE_8_LAYER_SPECIMEN.md) with Local-TERRACE/p8/studio414/print_dates-ru/01-first.png. At 1280×720 the full centre canvas, match, preparation warning and both rehearsal buttons fit together without scrolling. The estimate tab continues to hold the detailed roll, ledger and joint-payment terms. The warning uses brighter ink against graphite. At 1920×1080 the same region and actions remain accessible.

- Debug build clean. 46 simulation tests for workshop runs, choreography and stand designs.
- Run phase8_print_dates_route.gd normally and with --late, in RU 1280×720 and EN 1920×1080. The station drawing needs three holders and six days. On 1 July the first match leaves three days spare and one missing holder. Four days later the same print is one day late. Choose the second home date by keyboard, compare the draft, time and cash, and book the saved revision. Its receipt must identify that second fixture. Reopen, select the same date and verify that another order is unavailable. The test checks control bounds inside the campaign scroll viewport at zero scroll.
- Run phase8_run_route.gd and phase8_away_run_route.gd in both languages. The two-holder rehearsal can reduce the three-hand estimate of 60 to 40 without modifying a pin. Travel rehearsal preserves the physical format and revision chain. Eight passing journeys in studio414 and studio415.
- This is a forecast and an actual booking path. Facility-specific manufacturing progress and non-home production constraints remain separate.
