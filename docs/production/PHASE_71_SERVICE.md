# Phase 7.1 · Years on the terrace

An established group can now decide what survives a long run of work. The [event rule](../../src/Terrace.Core/GroupService.cs) counts calendar years with actual evidence. A group that attends home fixtures in nine years, misses a year and returns in the eleventh year earns its first invitation on that return.

## Eligibility

| Activity | Required evidence in each credited year | Handover skill |
|---|---|---|
| Away travel | Paid, uncancelled visit with at least one attendee | Logistics |
| Home support | Paid, uncancelled home plan with at least one attendee | Cultural work |
| Community gatherings | Completed event with a recorded outcome | Community work |
| Fanzines | Paid publication | Cultural work |

Each specialty counts separately. Multiple visits or editions in the same year contribute one record to their specialty. The first specialty to reach **10, 25, 40 or 50** distinct years earns that threshold for the entire organization. Same-day ties follow the enum order in the table. The decision opens on the qualifying activity, with a 35-day response window. Unplayed years add nothing. Loading a long history preserves past work without issuing missed invitations retroactively.

## Consequences

* **Print the booklet** spends 45 from ordinary group cash. The ledger debit and numbered anniversary booklet remain linked in the private archive. Leadership confidence rises by up to five points, capped at 100. At full confidence the permanent booklet is the only benefit. It has no resale value or reader circulation and cannot count toward another milestone.
* **Hand over the work** teaches one skill at no cash cost. The council proposes the youngest eligible supporter, using character ID to break birthday ties. The member must be aged 18–35, support the club, hold new, regular or active membership and lack the skill. Leaders, people who have stepped back and the career character are excluded. [Eligibility](../../src/Terrace.Simulation/GroupServiceDecisions.cs) is checked again on acceptance. A departure or a new skill can close this option.
* **Keep the record** or let the invitation lapse. Neither creates a charge, a skill or a confidence penalty.

Only the selected organization under group control can receive or answer this invitation. Personal mode and other councils cannot spend through it. Switching away leaves the original deadline intact. Unanswered offers close at the end of the window without an automatic purchase. Existing NPC activities continue under their own rules.

[Save validation](../../src/Terrace.Persistence/JsonCampaignStore.GroupService.cs) reconstructs the milestone from annual records. It verifies private cause and decision links, unique thresholds, timing, attributed charges and earned skills. Old saves need no counter or format migration. Current membership can change after the decision. Historical membership rank is not independently reconstructed.

## Verification

Run the [service tests](../../tests/Terrace.Persistence.Tests/GroupServiceTests.cs) and the existing paired-return checks together.

```bash
dotnet test tests/Terrace.Persistence.Tests/Terrace.Persistence.Tests.csproj --filter 'FullyQualifiedName~GroupServiceTests|FullyQualifiedName~StandReturnTests'
```

All 11 focused cases passed, with zero skipped. The six service tests cover a 50-year trip history reloaded at year 25 with exactly four invitations, a gap in home attendance and competing press activity, mutually exclusive print and teaching outcomes, altered charges and evidence, loss of authority, the career safeguard and expiry. Nine successful years followed by a cancelled trip and understaffed gathering produced no award even after advancing to July 2040.

These controlled cases demonstrate reachability and persistence. Quiet groups can remain quiet. The cases do not establish that the overall frequency of late decisions sustains a long campaign. The [event report](PHASE_71_EVENTS.md) describes the broader measurement approach.

## Two live answers to the same invitation

The [native route](../../tools/qa/phase71_service_route.gd) used a seed 99 expansion checkpoint at year five. The [slot generator](../../tools/Terrace.SimulationHarness/ServiceSlot.cs) bought a home booking in each of the next five seasons. It left the other work and the roster intact. On 24 July 2035 the council had home receipts for ten years. English chose printing, paid 45 and kept confidence at its existing ceiling. Russian handed the work to Matvei Yegorov, who acquired cultural work with no group charge. Both saved, loaded, checked exactly one outcome, searched for the receipt and verified the source file remained unchanged.

## Repeated policy forks

The primary [campaign comparison](PHASE_71_BALANCE.md) deliberately takes the first available answer. Printing won all 46 opportunities under that rule. To isolate the effect of this bias, eight further complete campaigns used the same two seeds and identical pre-decision state, changing only how this question was answered. Teach chooses a handover whenever qualified, otherwise declines. Both seeds gave the following year-50 endpoints. [The CSV](PHASE_71_FORKS.csv) retains all 60 checkpoints including the four original control campaigns.

| Policy | Response | Cash | Paid plans completed | Individual visits | Prints | Skills taught | Declined |
|---|---|---:|---:|---:|---:|---:|---:|
| Expansion | Print | 8,740 | 292 | 9,449 | 4 | 0 | 0 |
| Expansion | Teach | 9,090 | 294 | 9,489 | 0 | 4 | 0 |
| Expansion | Decline | 9,090 | 294 | 9,489 | 0 | 0 | 4 |
| Rebuild | Print | 1,015 | 246 | 1,974 | 3 | 0 | 0 |
| Rebuild | Teach | 1,060 | 247 | 1,989 | 0 | 1 | 2 |
| Rebuild | Decline | 1,060 | 247 | 1,989 | 0 | 0 | 3 |

The difference in closing cash includes later collection and booking decisions. The expansion group taught logistics three times and cultural work once across four cohorts. The rebuilding group had an eligible successor only for its first handover. Teaching dominates declining on measured skills at the same attendance and cash. Printing at maximum confidence offers an archive record without a further confidence gain. A collector may value that record. These runs give no evidence of equal subjective value.

To reproduce, use the built harness DLL in H and the evidence directory in OUT. Run the primary series into a fresh final directory first. The comparison verifies branch identity at year five, full reloads, printed charges and counts of actual lessons.

```bash
mkdir "$OUT/branches"
for seed in 99 2026; do
  for policy in expansion rebuild; do
    for response in teach decline; do
      target="$OUT/branches/$seed-$policy-$response"
      dotnet "$H" --group-horizon "$seed" "$target" "$policy" "$response" > "$target.log"
    done
  done
done
python3 -B tools/qa/phase71_forks.py "$OUT"
dotnet "$H" --service-slot "$OUT/final/seed99/expansion/expansion-5.json" "$OUT/service.json"
```

Set TERRACE_QA_CAREER_SLOT to the resulting absolute path for the native route. Pass --print-booklet for printing. The default route tests handover.
