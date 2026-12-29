# Who takes office, and why does every household look the same?

[Opening register and seed 99](PHASE_9_READINESS.md) · [Second seed and first decade](PHASE_9_REGIONAL_DECADE.csv) · [All 160 office and household traces](PHASE_9_OFFICE.csv) · [Alternative plans for Sundays](PHASE_9_SINGLE_SUNDAY.md)

## Repeatable comparison

Use the d4012502 harness for both cohorts in fresh private directories. Run `dotnet tools/Terrace.SimulationHarness/bin/Debug/net8.0/Terrace.SimulationHarness.dll --regional-readiness 5 99 "$first"` and repeat with `10 2026 "$second"`. Elapsed times were 132.57 and 615.64 seconds. Run `python3 -B tools/qa/phase9_readiness.py "$first" "$a"` and repeat with `"$second" "$b" --seed 2026 --years 10`. Save/reload matched for 64 and 96 endpoints. Use `python3 -B tools/qa/phase9_office.py "$first" "$second" "$newCsv"` against the checked-in career digests. The extra pass replays vacancies, changes and ballot history for the installed groups, verifies the final office holders and accounts for support at home. The Phase 9 Python suite passed 73 tests.

Each seed starts 16 separate circuits twice. One ordinary member and one chair each pursue the same weekly travel policy. Only the chair goes into council to provide one 35-unit local evening. The two worlds share the same 401 starting groups, so each horizon has 802 observations and 3,220 founding memberships. Counts follow WorldState.IsCurrentMember including candidates and inactive members. A single ballot can occur in both paths. The pilot groups and other organizations outside that circuit's register are excluded.

| Seed | Years | Memberships | Formal reviews | Retained | Changes | Vacancies | Origin reviews |
|---|---:|---:|---:|---:|---:|---:|---:|
| 99 | 5 | 4,725 | 62 | 62 | 0 | 0 | 0 |
| 2026 | 5 | 4,796 | 40 | 40 | 0 | 0 | 0 |
| 2026 | 10 | 5,890 | 693 | 685 | 8 | 6 | 0 |

All eight changes have an election record. Four distinct groups changed in both runs. Berezina 307 changed on 27 November 2032 without a vacancy. Rhine 242, 229 and 203 changed on 31 January 2033, 15 August 2034 and 30 December 2035 after the incumbent stepped back. The two founder roles reproduce these events. The 32 opening groups still had the original chair, aged 44–63 at year ten. The age threshold is 65. NPC recruitment and the travel mandate review explicitly exclude the selected organization and the player's memberships. A career can still see a leadership crisis. Keep this distinction when testing longer careers. Do not schedule a change just to hit a rate.

## Outcomes and causal check

At year ten there were 16,704 weekly observations, 10,426 days with commands, 2,689 home and 1,288 away stamps including party visits. There were 3,852 paid admissions including 734 shared passages, 70 rooms, 2,092 unavailable and 2,382 unaffordable attempts. No unpaid household week. Comparing the same role and circuit at year five between seeds, two home totals matched, four away totals matched and only one pair matched on both. All 32 closing cash amounts differed from their counterparts.

All 64 year-five paths reached zero household support. The same 128 chore dates and 123 weekly observations at zero reproduce it exactly. At year ten each path has 259 chores, 254 zero observations and five points left. A chore adds five. Monday subtracts eight if the previous seven days have no chore. Starting from 55 and replaying the recorded dates without family visits, missed bills or notice actions yields the observed values. This shared choice explains the match. The [single-Sunday comparison](PHASE_9_SINGLE_SUNDAY.md) demonstrates one way to change the outcome.

The week policy still skips opportunities. Longer histories, recruitment in the player's own organization, competing ambitions, native follow-through, turnover of later generations and the value of playing the quiet seasons remain open.
