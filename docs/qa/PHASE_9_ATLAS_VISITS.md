# Group atlas · ten seasons at the same four places

The control is the saved expansion review in [the rota study](PHASE_9_DELEGATION.md), seed 99, year 10, 1 July 2036. Keep the 2036 review save with its original stamped venues. In the native client at 1e0e4757 the visit layer formatted the month and day and discarded repeated display strings. It also checked the current fixture geography before accepting a historical stamp.

| Stamped city | Different fixtures | Rows before | Rows now |
|---|---:|---:|---:|
| Moscow | 28 | 6 | 28 |
| Saint Petersburg | 10 | 6 | 10 |
| Kazan | 9 | 5 | 9 |
| Yekaterinburg | 10 | 6 | 10 |
| Total | 57 | 23 | 57 |

The selected group's register counts one visit per stamped fixture, keeps its date, people, city, ground and attendance event and orders by date then fixture ID. No new save fields. A charge needs the group's completed plan for that fixture, matching attendance, date, debtor and cost. An unsupported amount stays absent. A personal career keeps its [own journal](PHASE_9_STAMP_LEDGER.md). An unmapped city does not acquire invented coordinates. The key follows the layer and wraps using the same marker colours. Displaced labels have leader lines and stay outside the larger pin clearance.

## Reproduction and limits

- Build the solution. Run the persistence filter for Atlas, grounds, passports, personal journeys, travel, itinerary, home books, geography and plans. The 316 build passed 453 simulation and 257 focused persistence tests. The 317 presentation build succeeded. The added test checks the two stamped people, separate private payment, owner isolation, no entry from a reservation and identity sequence after reopen.
- Supply a private copy of tw255/99-expansion-10-review.json as slot 1 to phase9_atlas_register.gd with --capacity --large-ui in RU 1280×720 and EN 1920×1080. The control client needs --prior. See studio314/atlas-ru and studio315/atlas-en. For the new client run once with --bill and once without. Each studio317 run independently selects all 57 fixtures by keyboard, checks marker extents and pairwise collisions in each selected city, opens the exact old report or receipt, saves, compares stamps, history, money and date, then reloads. See 00-key.png through 03-source.png. The September 2026 Yekaterinburg trip still opens the 90 booking from the day before the match.
- fit317 adds four world_atlas_route.gd runs and two phase8_atlas_town_route.gd runs through 1440p. Six route assertions passed. The RU 1440 and EN 720 legacy routes printed a six-instance ObjectDB shutdown warning. Keep that diagnostic separate from functional results. The native component route also checks the contents and bounds of the new legend.
- This covers the plotted pilot and the dated register. Other country contexts, graph-to-map handoff, incomplete historical accounts and clearance of any further geography remain subject to separate review.
