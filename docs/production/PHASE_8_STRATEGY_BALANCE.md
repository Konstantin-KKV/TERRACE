# Phase 8 · Travel delegation under load

Evidence for P8-100, 114, 116, 120, 780 and 785 in the recurring two-group pilot. The linked-world and personal-career simulations are outside this control.

## Matched control

Starting from `46b0f6f`, the existing Phase 7.3 grid supplied 24 fifty-year campaigns. Two starts each for conservative finance, creative investment, community investment and the new targeted rota extend this to 32. The targeted council uses ordinary orders. It appoints only when demand exceeds committee capacity, keeps a free lead and switches to an available alternative when the lead owes calls from a recent short list. This checkpoint introduces the observer and policy without changing any trip outcomes.

```bash
dotnet build Terrace.sln
h=tools/Terrace.SimulationHarness/bin/Debug/net8.0/Terrace.SimulationHarness.dll
python3 -B tools/qa/phase8_strategy_balance.py "$h" Local-TERRACE/control
dotnet "$h" --office-slot Local-TERRACE/control/seed99/decentralized/decentralized-25.json Local-TERRACE/office.json travel
```

Use a fresh destination. The runner caps concurrency at two. It reconciles the ledger, attendance passports and hash receipts after save/load at years 1, 5, 10, 25 and 50 and writes `strategy.csv`. The control passed all 160 checks. Pairs use 17, 43, 73, 99, 137, 313, 509, 827, 1403 and 2026. Other policies use 99 and 2026.

All ten expansion pairs matched on fixture date, clubs and scores, booking date, venue, option, capacity and cost, plus each candidate's name, birth date, nomination, decision date and admission route. Event timing and choices diverged in all ten pairs. Seed 99 had seven leadership successions with the council and six with a standing delegate. The common policy is to answer the first eligible choice. It does not force the same events to happen.

The longest sequence of paid shortfalls filed by one officer was **42 away trips** on each standing-delegation run. The same lead received full credit on 55–56 trips despite at least four distinct supporters with unconfirmed paid places on that lead's previous lists in the preceding 35 days. Four is the highest direct contact allowance. The measure joins the actual visit ID to its named delivery and shortage minutes. Empty vehicle seats and ordinary ticket shortages create no callbacks. The 35 days mirror the headquarters review window, a pilot design choice.

The native English control at 1920×1080 used the travel slot above. On 10 July 2051 a trained officer confirmed 26 of 32 members with six paid names missing. On 7 August that officer again received all ten additional places, confirming 26 of 32. The saved witness retained 1,885 after both 1,000 bookings.

## Change and replay

Control code is at `da77137`. One recent paid shortfall reserves one contact per distinct affected person with the coordinator who actually ran that list. The next departure uses a rolling 35-day window, excluding the departure itself. A volunteer normally has two extra contacts, or four with logistics training. A partly occupied desk contributes the remainder. A fully occupied officer leaves the list to the council and cannot also supply a joint section for a replacement. Regular committee work and ordinary travel eligibility remain. The player can give the list to another available officer. Recall, reassignment, reloading or a cancelled booking cannot erase the prior minutes. The brief is derived from existing receipts. No new save fields, prices, refunds or membership rules are involved.

The council shows pending names and reserved capacity. A private `RotaFollowUp` entry identifies the holder, order and trip. Save validation requires previous linked delivery and shortage minutes confirming at least two calls, the minimum contact allowance. It does not reconstruct past skill changes from current skill alone. The comparison independently checks for deliveries while carrying four or more contacts and for unsupported handoffs.

```bash
dotnet build Terrace.sln
h=tools/Terrace.SimulationHarness/bin/Debug/net8.0/Terrace.SimulationHarness.dll
python3 -B tools/qa/phase8_strategy_balance.py "$h" Local-TERRACE/replay --strict
```

[All 320 observations](PHASE_8_STRATEGY_BALANCE.csv) include individual save digests. Final rows compare each policy against same-seed council expansion. `streak` is the longest sequence of booked away trips where the same lead filed a list with paid shortages. This count can span off-seasons. `overloaded` counts deliveries despite four or more outstanding contacts. `handoffs` counts lists returned to council under the new rule. Empty comparison cells at shorter horizons mean those full-history comparisons are only evaluated at year 50.

| Policy | Starts | Person-visits before → after | Paid names missed before → after | Registered / active after | Cash after |
|---|---:|---|---|---|---:|
| Council expansion | 10 | 7,012–7,016 unchanged | 2,048–2,053 unchanged | 57 / 52 | 6,755–6,965 |
| Standing delegate | 10 | 8,111–8,115 → 7,787–7,791 | 949–954 → 1,274–1,279 | 57 / 52 | 6,755–6,965 |
| Targeted handovers | 2 | 8,059 → 8,045 | 1,007 → 1,021 | 57 / 52 | 6,865 |
| Controlled growth | 2 | 5,499–5,502 → 5,434–5,435 | 76–80 → 143–145 | 33 / 29 | 2,625–2,645 |
| Balanced | 2 | 4,554–4,568 → 4,487–4,519 | 76–95 → 125–140 | 30 / 26 | 3,765–3,785 |
| Conservative | 2 | 100 unchanged | 0 unchanged | 2 / 2 | 360 |
| Creative | 2 | 132 unchanged | 0 unchanged | 2 / 2 | 220 |
| Community | 2 | 0 unchanged | 0 unchanged | 2 / 2 | 330 |

The twenty expansion campaigns again matched orders, games and intake across all ten pairs. All ten standing-delegate starts recorded 32 handoffs, a four-trip consecutive shortfall peak and zero deliveries at four or more pending contacts. More names missed paid seats when the standing lead was busy. At seed 99 proactive rotation restored 258 visits compared with leaving the standing appointment alone, at the same cash cost. It involved 71–73 appointments over 50 years in the two starts. All 80 council-only, conservative, creative and community checkpoint files stayed byte-identical across builds.

### Limits

- Growth still has a strong cash and volume advantage and no expansion exits here. Repeatedly paying for nearly every match helps sustain attendance. Retention and delegation remain open for broader tuning.
- The controlled path still reached 42 consecutive trips with some unconfirmed names. Partial capacity permits continued work. A long streak by itself cannot diagnose overcommitment.
- The comparison policies choose different activities. The creative starts each filed 50 publications and completed 140 displays. Community starts each completed 200 projects. Each of these and the finance starts retained only two members, with 44 active seasons without a player event. Their strategies do not recruit. This drought and the extra decision days needed for creative work warrant separate research before ranking strategies.
- These results cover travel work only. Other project teams, specialist availability, individual preferences and cross-project commitments need separate checks. They do not establish lasting engagement or global balance.

### Native verification

Use the pre-change travel save above. The given expected counts refer to the **control** slot. Set `TERRACE_QA_CAREER_SLOT` to that absolute file and `TERRACE_CAPTURE_DIR` to a new private folder, then run the native engine against `src/Terrace.Client` with `--script "$PWD/tools/qa/phase8_office_route.gd" -- --language=ru --qa-draw --capacity`. Add `--switch` for the alternative or `--keyboard` for keyboard activation. The route uses the existing isolated profile and source checksum checks.

The previously saved 5 August 2051 decision opened in Godot 4.7.2. The six awaiting calls occupied four of four contacts. Council confirmed 16 of 32. Reassignment to Aida Karimova confirmed 24, including four paired names and four direct contacts. Both branches preserved the purchased terms and all transactions through save, load and settlement. The archive contained the council handoff when no replacement took over. The separate prior 8 July slot retained 26 confirmed and 2,565 in cash.

The final four native runs passed in Russian at 1280×720 and English at 1920×1080. Russian used keyboard for the replacement and pointer for the standing order. English used the reverse. One earlier English pointer run missed the assignment button. Repeating from the untouched source and the final pointer run both succeeded. No action was retried against a live booking.

The scoped .NET regression passed 76 simulation and 91 persistence cases. It includes a controlled 35-day boundary and identity test, recall and reappointment, partial capacity, expiry and rejection of a handoff without the required evidence. The two campaign grids exercise natural shortfalls and progression.
