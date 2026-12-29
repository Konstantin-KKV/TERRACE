# Phase 9 · A signed passenger without a booking

The [personal week](PHASE_9_PLANNER.md) and [refund](PHASE_9_EMPTY_TRAVEL.md) checks left a different gap. A personal sign-up set aside the day, then the calendar skipped the last chance for an authorized volunteer to pay for the group. The pilot also hid the no-funds warning on away games without a regional timetable.

The sign-up now distinguishes a paid trip, the council's current travel budget falling short and an ordinary pending booking. The warning remains on the receipt. An active trained member who still has time can review the actual group fares. The calendar checks again after council planning. When a real fare is actionable on its last day, the protected stop opens the right group and match and focuses the date selector. The user must still select a fare. The command rechecks the offer, balance, hours and seat forecast. A changed quote, unqualified member, cancelled journey, no free time, unavailable seats or a second charge cannot be treated as a valid purchase. Existing duty, payment and match records suffice.

## Controlled pilot

With the same 22 July choice for the 24 July away game, vary only the group balance in a test world. A rail booking costs 90. The council keeps 20 in reserve. The volunteer is allowed to use the ordinary travel duty under existing rules.

| Cash | Council forecast | Last day 23 July | Group outcome |
|---:|---|---|---|
| 89 | short | No affordable fare, no stop | No transport |
| 90 | short | Trained volunteer may pay | 0 left, arrives if paid |
| 100 | short | Rail viable, coach short 180 | 10 left, arrives if paid |
| 110 | funded | Council already paid, no stop | Arrives |

An untrained member at 100 gets no authority. The ordinary day command can pass the last day with no payment. Both choices survive a restart and agree with actual stamps. Six specific tests are included in 85 selected persistence passes. All 436 simulation tests passed. Eight native routes in studio125 exercise Russian 1280×720 and English 1920×1080 with keyboard at 125% on review and insufficient-funds arms and pointer on early payment and deliberate pass. See phase9_crew.gd with crew-wait.json, crew-sign.json --sign, crew-wait.json --pass and crew-gap.json --gap. Generate inputs with TERRACE_QA_PRIORITIES_OUT and the CrewBooking filter.

## Unmodified career starts

Run Terrace.SimulationHarness --career-horizon 10 SEED PREFIX-SEED-ROUTE ROUTE with 99 and 2026 for crew, crew-watch and crew-cover. Use python3 -B tools/qa/phase9_crew.py PREFIX NEW.csv. The [18 snapshots](PHASE_9_CREW.csv) include SHA-256, staff time, group and private balances and attendance. The two observation arms retain the fortnightly priorities. They advance daily so they can react on the last day of an unresolved trip. Only crew-cover spends additional duty time if a quote is genuinely available. No reserve or roster was edited for these careers.

The original and watch saves were byte-identical through ten years. All three arms matched through year five. In both seeds the additional decision arose on 3 September 2035. The experienced organizer spent one hour and 90 group units. Both actual passengers arrived on 4 September. In ten years the number of signed group trips stayed 26, completed trips rose from 21 to 22, and no-transport outcomes fell from five to four. Group cash at year ten changed from 40 to 30. Personal cash changed from 220 to 213. The booking itself did not debit the personal account. The four remaining failures must not be interpreted as a missed opportunity to debit an unaffordable fare. Broader regional logistics and long-run household trade-offs remain open.
