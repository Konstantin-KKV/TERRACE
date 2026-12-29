# Phase 9 · Empty away party and the last refundable day

The protected group clock used to skip 19 August. A party paid 90 for the train to Kazan on 21 August before the admission rules changed. On the 18th neither member could enter and the simulator could still return 45. The regression in red70 failed because there was no decision for that date. Rules and the individual ticket already quoted a cancellation. A decision to keep the trip remains available.

The journal now checks actual projected members, original plan, rehearsal lock and the existing cancellation quote. Only an unfulfilled, cancellable away booking with nobody projected and money at risk produces the new deadline. The personal journal remains separate. Protected advance opens the right ticket and focuses the explanation. If a changed admission rule affects this party, a link leads to the existing registration office. The office quotes the full pending roster and decides whether it can be funded. No new ledger writer, cancellation route, migration or saved reminder.

## Scenario

Start on 18 August 2026 in the pilot. Use PaidAccess_empty_away_list_exposes_the_last_recoverable_day and TERRACE_QA_PRIORITIES_OUT in a fresh directory. Phase 9 native route phase9_empty_travel.gd takes an isolated copy of empty.json. Advance to decision, check 19 August, save, reload, repeat. No money or time moves on a second stop. Choose one branch, reload again, reach 21 August and check actual attendees and the complete saved state once more.

| Action | Change to our balance | On matchday |
| --- | ---: | --- |
| First keep, then explicitly confirm cancellation | +45 once | Original purchase and cancellation. No outcome. |
| Review the rule, sponsor the two missing registrations | −16 once | Both attended. |
| Use the explicit one-day step | 0 | Expired refund, paid trip, zero attendees. |

The initial missed-deadline probe compared the entire world's transaction count. The 20th brought one unrelated transaction. The corrected probe keeps the entire existing ledger prefix, counts debits and credits involving this group, verifies net change, compares the full save on reload and follows the exact original trip through settlement.

At 720p it was possible to see the warning but miss the choices. A first scroll correction clipped the warning by 40 logical units at RU 125% and 15 at EN 125%. The final view scrolls once to frame the explanation and both controls. No automatic focus on cancellation. A zero eligible forecast on the ground now explains who can take part today instead of a fraction with a zero denominator.

## Evidence

- step72 successful full build with zero warnings. Same simulation and persistence sources at step71 passed 436 simulation and 147 focused persistence cases, including access changes, attendance, mandates, rehearsals, train pairs, refunds and protected clock checks.
- Local-TERRACE/p9/studio72, six native passes. RU 1280×720 and EN 1920×1080 at 125% for refund and explicit skip, standard scale for registration. Twelve captures. The first shot in each run is taken without test scrolling.
- fleet72, travel_capacity_route.gd with --large-ui. Both languages passed all nine isolated party sizes 3, 8, 10, 11, 21, 25, 30, 50 and 200 through comparison, real booking and reload. The 10-member fleet cost 500. Combined contracts for 11 and 21 members cost 370 and 590. Their three refunds were 250, 185 and 295 each in both runs. The 200-member case exercised an unaffordable fleet with a smaller real purchase. These are pilot terms.
- The [two-ticket rail proof](PHASE_9_CONNECTION.md) and [personal permit](PHASE_9_PASSAGE.md) remain separate. Broader accessibility, changed fixtures, actual travel incidents and geographic coverage still require targeted controls.
