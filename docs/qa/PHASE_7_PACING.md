# Phase 7 · What a player has to press

## Five-minute recording at c88d8bf

I counted each completed `CUE <frame> click` in the four local Godot logs under `Local-TERRACE/gameplay-c88d8bf`. The match and travel drivers could fall back to Space. Neither logged a `KEYBOARD` fallback. The two personal routes used pointer input. The table excludes direct signal emissions, programmatic selections, text entry, camera movement, keyboard strokes and scrolling. In particular, the first New Campaign action in the match route used a signal. These are counts of recorded pointer actions. A human can take a different route.

| Route | Log clicks | First included frame | Clicks in edit | Campaign save/load in edit |
|---|---:|---:|---:|---:|
| Match and workshop | 38 | 0 | 38 | 8 |
| Away day | 21 | 42 | 20 | 1 |
| Household | 20 | 58 | 18 | 4 |
| Veteran | 11 | 82 | 10 | 3 |
| Total | 90 | | 86 | 16 |

Two workshop revision saves count as creative actions. The 16 campaign file operations include deliberate persistence checks. The remaining 70 clicks include exploration and optional comparisons. They do not measure a minimum playthrough.

## What changed on the route to 24 July

From the open fare sheet, compare a coach with rail, pay for rail, prepare the same two-person response and return to the ticket. The recorded segment runs from away frames 525 to 1176, inclusive. Changing the motif is a scripted selector operation in both runs. The recording switched the workshop tab programmatically too. The new route uses the ticket's exact fixture ID.

| Part of route | Recorded clicks | Current clicks | Other scripted selections, before → after |
|---|---:|---:|---|
| Compare coach and rail, review, buy | 4 | 3 | 0 → 0 |
| Reach rehearsal, choose motif, set pairs and pay | 3 | 3 | 2 → 1 |
| Return to the ticket | 2 | 1 | 0 → 0 |
| Total | 9 | 7 | 2 → 1 |

The old route explicitly selected the same fixture again. Global matchday navigation can retain that date, so one of those two measured clicks was sometimes already optional. The comparison excludes QA snapshots. It also excludes the map, which already links directly to the fixture. The new test starts on 1 July with the 10 July home match still pending, so defaulting to the first game would fail.

Selection alone spends nothing. The dated payment appears only after a deliberate choice of an available fare. The long review remains available. Booking a rehearsal closes the existing cancellation window. The preview now states the lock and the actual refund available before accepting the charge. The user can return to the ticket without paying.

## Native checks

Run from the root after building the .NET client. Each test uses a new isolated profile. Set `TERRACE_CAPTURE_DIR` to an existing empty directory for optional screenshots.

```sh
./Play.command --windowed --resolution 1600x900 --audio-driver Dummy --script "$PWD/tools/qa/phase7_pacing_route.gd" -- --language=ru --qa-draw
./Play.command --windowed --resolution 1280x720 --audio-driver Dummy --script "$PWD/tools/qa/phase7_pacing_route.gd" -- --language=en --large-ui --qa-draw
./Play.command --windowed --resolution 1600x900 --audio-driver Dummy --script "$PWD/tools/qa/matchday_pointer_route.gd" -- --language=ru --match-journey --fare-sheet --inspect-ends --qa-draw
```

The two direct runs reached `GODOT PHASE7 PACING PASS`. The older route reached `GODOT MATCH JOURNEY PASS`. Comparing fares left both ledgers alone. Paying 90 opened a cancellable booking. The paired rehearsal named the 45 refund at stake. Its 60 debit closed cancellation, brought the total to 150 and remained linked to the paid trip across reload. Advancing through the home match then produced two voices on 24 July. Check the PASS line as well as process exit.

The household sequence still contains nine seven-day advances. Collapsing them into one jump risks skipping actual bills, match choices and council deadlines. Any future advance-to-decision shortcut needs interruption tests for those deadlines.
