# A member can see the next generation take office

[Office replay](PHASE_9_OFFICE.md) · [Regional paths and digests](PHASE_9_SENIORS.csv) · [Earlier retirement and return](PHASE_9_LIFETIME.md)

## Why the Serbian group never trained a successor

On the weekly Serbia path the chair changed on 8 February 2047. The replacement, Jelena Dukić, was an ordinary member already aged 69. The former chair was still eligible. Age by itself cannot repeatedly trigger a crisis, ordinary members could not sponsor a retirement handover and the former chair's eligibility blocked all training. After 50 years the original three remained, Jelena was 98 and the group had paid for 249 matchdays.

The personal group can now use its existing recruitment route when all other willing successors are themselves at least 65. The holder of the office can sponsor even at regular membership rank. No automatic invitation of the protagonist. A current bid still takes precedence. Keep the existing rank order except for a sole active younger successor introduced at two paid home games and admitted on the recommendation of the outgoing chair, with an earned role after actual shared duties. The vacancy on that date checks the same sponsor, including after reload. The outgoing chair stays on as a veteran. Ordinary candidacy, disputes, the council game, consent and competition among multiple candidates retain their own rules.

The personal membership sheet now shows a member who is training alongside the chair, with the actual joint service dates. After an evidenced handover it shows the former and current chairs. A link opens the exact person in the existing register, without spending time or implying a relationship. There is no new save field. Leave unproven appointments on their ordinary leader line.

## Evidence

* The new 71-year-old regular case failed with no bid before the change. The 40-year-old control retained office. Both now pass, together with all 449 simulation cases. 110 targeted persistence checks passed. The added access matrix for applicants, former and expelled members, no membership and group mode passed with the original round trip in four cases. 78 Phase 9 Python checks passed.
* The isolated pilot uses deliberately advanced birthdays. Elena remains an active member. Dmitri met Margarita twice in 2027, recommended her on 9 July 2028 and admitted her on 10 July. Their paid service on 24 July and 7 August allowed the handover. The saved day before, reloaded day after, later history IDs, transaction IDs and both wallets matched uninterrupted play. Generated clocks and ages serve testing only.
* The initial native probe needed explicit types for values read from the save. studio218b passed RU and EN with both the 6 August keyboard advance and the 7 August pointer case at standard size, each saving and reloading. The link focused Margarita's visible contact. No extra personal action. Leadership passed once and the mentor became a veteran. These tests are separate from the long regional paths.
* In the unmodified Serbian opening the second run led to two meetings on 30 July 2050 and 4 March 2051. Nomination and admission on 21 and 22 July, paid joint service on 9 September and 11 November. Sava Đokić took office on 11 November 2051. At year 50 Sava was 43, four people remained on the roll, with 250 paid group matchdays and 571 attendee places versus 249 and 512. The private ledger closed at 923.37 in both with 45 home and 333 away stamps. The absence of further home visits after ten years needs its own trace.
* Belarus 301 also admitted a new member on 22 March 2070, but no joint service happened in the 29 subsequent paid dates. The authorization in force was signed on 4 August 2027. Only signatories from the original evening may attend. Protect the original vote and individual refusals when addressing later arrivals. No handover claimed. The personal ledger closed at 273.95 in both runs. Home stamps fell from 245 to 244. The two regional examples cannot establish general balance.

## Reproduction

Use the same weekly road strategy, seed 2026 and the original founding member in all runs. The first decade is checked byte for byte against the [role matrix](PHASE_9_REGIONAL_DECADE.csv). All 32 endpoints check byte-identical save/reload, weekly household cash and actions, group offices and paid records. Earlier horizons in the repeated runs are controls, not additional independent careers. The sampling includes three quarter-century controls and two matched pairs at 50 years.

| Harness | Slots in order | Elapsed seconds |
|---|---|---|
| Before, 25 years | 301, 101, 201 | 28.11, 51.43, 552.91 |
| Before, 50 years | 101, 301 | 247.63, 101.18 |
| After, 50 years | 101, 301 | 245.24, 93.61 |

The unchanged harness before uses the a83bd79b rules. The after sample used the simulation in this change before adding the read-only member view. Concurrent work affects elapsed time.

```sh
dotnet tools/Terrace.SimulationHarness/bin/Debug/net8.0/Terrace.SimulationHarness.dll --regional-budget "$years" "$slot" 2026 road "$root/$slot-2026-road"
python3 -B tools/qa/phase9_seniors.py "$readiness199" "$quarter" "$before" "$after" "$freshCsv"
```

The earlier run accepted a zoom flag without applying it. Studio234 reran both 6 August advances with measured 125% scaling, including the second day, handover and focus on the correct successor after loading. Both passed.
