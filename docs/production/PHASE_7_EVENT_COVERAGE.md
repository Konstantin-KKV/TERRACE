# Phase 7 event coverage

## Scope and reproduction

Run `python3 -B tools/qa/phase7_event_counts.py Local-TERRACE/phase7-verified` from the repository root. Add `--prior-only` for the frozen reference or `--refresh` to replace the calculated section after all 32 endpoints pass. A missing endpoint or failed invariant stops the refresh. Inputs are local campaign saves, excluded from source control.

Each career goes from 1 July 2026 to 1 July 2076. Count only `<policy>/<policy>-50.json`, once per seed and policy. The matched policies are passive, travel, council, handover, defer, crew and household. Prior uses `phase7-play/civic` for seed 2026 and `phase7-play/civic99` for seed 99. Current uses `phase7-verified/seed2026` and `phase7-verified/seed99`. Press and Recovery have two careers each, with trainee and carer openings respectively, and no prior comparison. Policy identity comes from the directory. The audit checks seed, dates, actor, opening and mode against the save.

## Interpretation

- `CareerHorizon` samples personal actions every 14 days. The two organizations handle their own triggered choices. These totals cannot measure player clicks, the value of a decision to a human, or the causal effect of a single change across builds.
- A repeat means consecutive reviews of the same kind for one organization with the same ordered participants and answer. Repeats include allowed meetings. From day 31 onward the live pilot excludes rosters below two, then requires 90 days since the previous answer for dues or 42 for a fixture if participants match. Prior counts identify adjacent pairs under today's rule. Dropping one meeting changes the next comparison, so the prior counts cannot predict the total removed.
- The audit checks trigger identity, dated causes and registered choices. A paid tradition project must link its invitation, volunteer, organization, payment, scheduled date and result when due. Food parcels and team performance use different units. Holding the reserve creates no booking. The separate automatic totals include all resolved gatherings, including projects, and history records such as succession. Do not add these to the trigger count.
- Native pointer checks in `tools/qa/tradition_project_route.gd` covered both paid options separately from these careers. Local logs `Local-TERRACE/events-master/ru3.log` and `en3.log` recorded the Russian cup route (65 paid, performance 6) and English depot drive (60 paid, 20 parcels). These fixtures exercise branches that may be rare in autonomous play.

## Matched interventions

The 2026 and 99 passive, council and press controls all reached the first invitation on 20 September 2027 with Aida as the only qualified proposer. These are shared initial conditions. In a separate controlled test the same four participants and the same money produced two different autonomous bookings. With prior room repairs the NPC chose the depot drive. With an earlier successful drive at equal cost it chose the tournament. Both completed and each kept a single debit across reload. With 70 available in the existing low-budget control the group kept the reserve. These interventions establish reachability. They cannot establish that the wider pilot will generate diverse starting circumstances.

At the first integration, before closing exhausted conversations, the matched set produced 8,906 triggers and 7,537 repeats. Rechecking both directions of the bond and inviting a first-time witness after a paid visit reduced both figures again. The baseline comparisons below measure combined changes, including the earlier cooldowns. Separately, a skilled incoming organizer in the 2031 succession fixture proposed charity after five annual evenings, then the group returned to culture. Four years, insufficient money, no relevant skill, a manual appointment and legacy simulation each retained the established programme.

## Calculated results

<!-- generated event counts -->

Across 14 matched careers the number of triggers changed from 25,268 to 3,901 (-84.6%). Same-roster routine repeats changed from 23,933 to 2,788.
Of 3,818 current routine meetings, 73.0% repeated the previous participants and answer. Outside leadership, 0 of 14 careers introduced another trigger type after year 25.
Every matched invitation led to a depot drive. The autonomous sample leaves the cup and reserve branches of this decision untested.

### Triggered decisions

| Measure | Prior | Current | Press | Recovery |
|---|---:|---:|---:|---:|
| Careers | 14 | 14 | 2 | 2 |
| All triggers | 25,268 | 3,901 | 775 | 460 |
| Dues reviews | 16,800 | 2,190 | 420 | 254 |
| Fixture reflections | 8,400 | 1,628 | 341 | 196 |
| Leadership crises | 68 | 69 | 12 | 8 |
| Tradition invitations | 0 | 14 | 2 | 2 |
| Closed without choice | 0 | 0 | 0 | 0 |
| Pending | 0 | 0 | 0 | 0 |
| Careers with first leadership crisis after year 25 | 14 | 14 | 2 | 2 |
| Careers with another new trigger type after year 25 | 0 | 0 | 0 | 0 |
| Routine repeats with same people and answer | 23,933 | 2,788 | 559 | 326 |
| After grace period, fewer than two people | 359 | 0 | 0 | 0 |
| After grace period, too soon | 22,279 | 0 | 0 | 0 |

### Answers and delayed consequences

| Measure | Prior | Current | Press | Recovery |
|---|---:|---:|---:|---:|
| Transparent accounts | 16,800 | 2,190 | 420 | 254 |
| Record only | 0 | 0 | 0 | 0 |
| Shared support | 8,400 | 1,628 | 341 | 196 |
| Keep distance | 0 | 0 | 0 | 0 |
| Succession | 62 | 63 | 10 | 8 |
| Renewed confidence | 6 | 6 | 2 | 0 |
| Kept reserve | 0 | 0 | 0 | 0 |
| Drive bookings | 0 | 14 | 2 | 2 |
| Cup bookings | 0 | 0 | 0 | 0 |
| Project charges in cash units | 0 | 840 | 120 | 120 |
| Completed projects | 0 | 14 | 2 | 2 |
| Understaffed projects | 0 | 0 | 0 | 0 |
| Project food parcels | 0 | 196 | 28 | 28 |
| Project team performance total | 0 | 0 | 0 | 0 |

### World records and automatic outcomes

| Measure | Prior | Current | Press | Recovery |
|---|---:|---:|---:|---:|
| Dues receipts | 16,800 | 16,800 | 2,400 | 2,400 |
| Fixture results | 8,400 | 8,400 | 1,200 | 1,200 |
| New traditions | 14 | 14 | 2 | 2 |
| Completed story evenings | 448 | 495 | 84 | 66 |
| Completed food drives | 8 | 32 | 4 | 2 |
| Completed cups | 25 | 24 | 6 | 4 |
| Understaffed gatherings | 0 | 0 | 0 | 0 |
| Leadership successions | 74 | 75 | 10 | 12 |
| Away departures | 49 | 56 | 8 | 8 |
| Seat given | 0 | 34 | 8 | 4 |
| Seat kept | 0 | 0 | 0 | 0 |
| Contacts faded | 0 | 0 | 2 | 0 |
