# Phase 7.1 · When two supporters meet again

## What had been repeating

The [earlier series](PHASE_7_MANDATES.md) counted 701 identical responses with the same eligible list in 2,020 routine meetings across 18 careers. In its seed 99 passive run, 55 of 109 dues questions repeated an answer with unchanged participants. Each membership change reopened the original quarterly follow-up, even when the new group had already answered and the ledger had not changed since that answer.

[RoutineMeetings](../../src/Terrace.Simulation/RoutineMeetings.cs) keeps the first quarterly follow-up. Later reviews still react to a different roster, a changed dues receipt or a new dispute. Existing saturation, pending-item and timing checks remain. Every actual payment still goes through the accounts.

## What a decision can change

A pair from a resolved fixture discussion must both appear in a later paid visit for the same group. Both visits need to be club games on opposite sides of the home and away schedule. The club must experience a different result, such as a win following a defeat. This can happen in either of the next two calendar years. A group can receive at most one invitation per three calendar years. The eligibility check excludes people who have stepped back, players in a personal career and anyone absent from the real attendance record. It does not invent a pair from a large audience.

| Earlier decision | Follow-up | What can happen |
|---|---|---|
| Share the experience | Return away from home | A second paid away visit together within 42 days lets the learner acquire logistics. |
| Share the experience | Come back to a home match | A second paid home visit together within 42 days lets the learner acquire cultural work. |
| Keep to familiar circles | Another chance to talk | A private conversation after 14 days can rebuild trust in both directions. The training choices are absent. |

The first two branches can instead keep the pair together, improving mutual trust and affinity after 14 days. The group may decline any invitation. A seven-day window closes without deciding for a player who ignores it. The decision journal shows the deadline, then the future obligation and result. Booking alone earns nothing. A missing participant, unavailable learner or missed practice leaves an unsuccessful entry in the private archive. The game uses existing ticket costs and never charges a second training fee.

Autonomous groups weigh hostility, whether both supporters can still serve, funds relative to contributions, the result they just witnessed, remaining fixtures and existing skills. They prefer partnership after a defeat. The other group cannot submit an answer. These rules carry no target frequency.

[StandReturn](../../src/Terrace.Core/StandReturn.cs) defines the terms. [StandReturns](../../src/Terrace.Simulation/StandReturns.cs) handles the actual choices. [Validation](../../src/Terrace.Persistence/JsonCampaignStore.StandReturn.cs) cross-checks the historical pair, the funding and dates of both visits, original answer, closing date and delayed consequence. Learning requires a third paid attendance and retained skill. No historical choices are manufactured while loading.

## Playable evidence

The [five focused cases](../../tests/Terrace.Persistence.Tests/StandReturnTests.cs) cover successful and missed practice, an absent booking, a repair conversation after declining the original discussion, private authority, refusal, expiry and malformed evidence. They passed during development. The comparison below is a controlled replay of two decisions in a single deliberately prepared group. It establishes consequences, not the rate of naturally occurring invitations.

* The [slot generator](../../tools/Terrace.SimulationHarness/StandReturnSlot.cs) starts seed 99 with Aida active and Mikhail present. It pays for a home game and a later away visit, resolves the first conversation, and reserves another away trip. Only the return invitation remains open on 10 July 2027.
* The [native route](../../tools/qa/phase71_return_route.gd) copies the original into isolated player storage and checks its checksum. In Russian at 1600 × 900 the council selected route planning. Aida gained logistics on 21 August after both supporters travelled on 7 August. In English at 1280 × 720 the same offer instead led to a partnership on 24 July. Aida retained her prior skills. Both routes checked the selected outcome through the archive after saving and loading.
* Development screenshots and logs are under `Local-TERRACE/p71-events/run3-ru` and `run3-en`. Use the harness with `--return-slot <new file>`, expose that absolute path as `TERRACE_QA_RETURN_SLOT` and run the Godot route with `--language=ru` or `--language=en --partners`.

## Matched measurement

Run from the repository root with the 20 baseline and 20 current endpoint files available.

```sh
python3 -B tools/qa/phase71_events.py Local-TERRACE/p71/baseline Local-TERRACE/p71/final
```

[The audit](../../tools/qa/phase71_events.py) reports cumulative counts through years 1, 5, 10, 25 and 50 by reconstructing trigger dates from final histories. It reconciles source records and responses, distinguishes eligible lists from repeat decisions, and checks opponent-side changes, results, prior decisions, receipts and delayed teaching evidence. Trigger counts include both organizations. Decision frequency is not click frequency. The policies combine changes to attendance, budgets, turnover and event rules. Only controlled forks isolate the effect of a specific answer. Stable simulation does not establish sustained enjoyment.

### Matched event records

Each policy combines two 50-year careers. Each column pair follows the earlier and later series. Repeat counts require the same organization, routine, ordered eligible list and answer as the preceding occurrence. Other organizations and unrelated decisions in between do not break a repeat.

| Policy | All events | Routine events | Repeated answers | Returns | Trained | Closer | Missed |
|---|---:|---:|---:|---:|---:|---:|---:|
| passive | 332 → 257 | 318 → 220 | 114 → 16 | 23 | 9 | 13 | 1 |
| council | 176 → 171 | 166 → 125 | 53 → 13 | 36 | 9 | 26 | 1 |
| household | 119 → 109 | 111 → 87 | 44 → 12 | 14 | 1 | 12 | 1 |
| neglect | 318 → 242 | 308 → 212 | 108 → 12 | 22 | 6 | 13 | 3 |
| rebuild | 312 → 256 | 300 → 212 | 108 → 14 | 22 | 10 | 11 | 1 |
| expansion | 214 → 128 | 210 → 114 | 106 → 10 | 2 | 1 | 1 | 0 |
| creative | 316 → 255 | 304 → 214 | 108 → 14 | 21 | 10 | 8 | 3 |
| travelclub | 318 → 252 | 308 → 212 | 108 → 12 | 22 | 6 | 13 | 3 |
| conservative | 318 → 252 | 308 → 212 | 108 → 12 | 22 | 6 | 13 | 3 |
| community | 318 → 252 | 308 → 212 | 108 → 12 | 22 | 6 | 13 | 3 |
| Total | 2741 → 2174 | 2641 → 1820 | 965 → 127 | 206 | 64 | 123 | 19 |

| Through year | Events | Repeated answers | Returns |
|---|---:|---:|---:|
| 1 | 160 → 160 | 78 → 78 | 0 |
| 5 | 357 → 315 | 150 → 78 | 27 |
| 10 | 656 → 562 | 253 → 83 | 50 |
| 25 | 1407 → 1159 | 510 → 83 | 140 |
| 50 | 2741 → 2174 | 965 → 127 | 206 |

| Distribution | Earlier | Later |
|---|---:|---:|
| Routine eligibility · solo | 40 | 40 |
| Routine eligibility · pair | 828 | 834 |
| Routine eligibility · 3–9 | 471 | 277 |
| Routine eligibility · 10+ | 1302 | 669 |
| Routine eligibility · same | 975 | 141 |
| kind · archive-custody-v1 | 18 | 20 |
| kind · dues-review | 1851 | 1024 |
| kind · fixture-reflection | 790 | 796 |
| kind · group-service-v1 | 0 | 46 |
| kind · leadership-crisis | 62 | 62 |
| kind · return-home-v1 | 0 | 75 |
| kind · return-trip-v1 | 0 | 131 |
| kind · tradition-project-v1 | 20 | 20 |
| answer · anniversary-print | 0 | 46 |
| answer · depot-drive | 6 | 6 |
| answer · edit-programme | 0 | 43 |
| answer · elect-successor | 46 | 48 |
| answer · expired | 2 | 4 |
| answer · keep-pair | 0 | 123 |
| answer · keep-reserve | 12 | 12 |
| answer · keep-transparent | 1837 | 1003 |
| answer · lead-route | 0 | 40 |
| answer · make-facsimile | 3 | 0 |
| answer · oral-apprenticeship | 15 | 18 |
| answer · record-only | 14 | 21 |
| answer · renew-confidence | 16 | 14 |
| answer · share-support | 790 | 796 |
| month · 07 | 0 | 158 |
| month · 08 | 0 | 45 |
| month · 09 | 0 | 3 |
| result · -1 | 0 | 103 |
| result · 0 | 0 | 49 |
| result · 1 | 0 | 54 |

Eligibility counts invitations, including opening events whose eligible list can be empty or solo. The same row counts unchanged ordered eligibility regardless of response. Month and result refer to the paid return only. A loss is −1, a draw 0 and a win 1 from the group’s side. A missed assignment does not teach a skill. No additional event is counted for that outcome.
