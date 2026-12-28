# V383 · Find a pair before paying

Workshop → Events and collection can check a request against attendance, current leadership, the selected account and the existing [shift rules](PHASE_8_EVENT_TEAM.md). It tries the chosen day first, offering a smaller room that day when necessary, then later dates in the same 30-day window. Each offer names two different adults and shows hours, date, format and costs before a separate confirmation. A changed offer is rejected before the first debit. The original unstaffed route and individual invitations remain available. No save format change.

| Starting position | Decision | Paid result after reload |
| --- | --- | --- |
| North Stand with two members, open reading requires four | Keep 5 July 2026 but use a local room | 35 + 9 ordinary, 956 left, eight stories. Unchanged open booking misses turnout. |
| Four people already on shifts on 4 and 5 July | Wait until 11 July for the tournament | 815 left, six credits across three events, ten units of tournament impact. Earlier bookings retained. |
| Tidegate with 300 restricted for food | Keep the restricted account selected | 60 from the appeal and 9 ordinary. Balances 240 and 751, 96 parcels. |

Three workers were insufficient to isolate the refusal in the first test design. The two shorter shifts could legally fit one person's four-hour allowance. The test now fills both pairs and proves that a later date works. A quote cannot double-book, sidestep a purpose restriction or survive a material change to availability. No one is guaranteed to turn up after booking.

## How to reproduce

- Build the solution. Run PreparedMeeting tests with TERRACE_QA_ENDS_OUT set to a fresh directory. Use phase8_prepared_meeting.gd in isolated slots with --capacity and each of smaller.json, donors.json (--donors), later.json (--later).
- 427 simulation and 46 related persistence checks passed. Native RU 1280×720 and EN 1920×1080 passed all three routes with real save, reload, advance and reload, plus both original food appeal routes. Evidence in studio928 and studio929.
- Scope combines this new route with the [earlier matched capacity runs](../production/PHASE_8_STRATEGY_BALANCE.md), [50-season paid shortfall cases](../production/PHASE_8_RETENTION.md) with 17 exits across ten expansion runs versus zero across two controlled growth runs, [idle collections](PHASE_8_HANDOVER_RESERVES.md), and [negotiated reconciliation](PHASE_8_BRANCH_PEACE.md). The cases demonstrate alternatives, not immunity from losses or a general balance guarantee.
