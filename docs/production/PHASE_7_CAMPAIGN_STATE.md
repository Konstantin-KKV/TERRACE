# Career campaign record · 15 December 2026

The internal Phase 6 checkpoint is c5a1268 on mac/phase-6. The first Phase 7 playable series uses a78746d on mac/phase-7 plus the bilingual date assertion in 7ad19a1. The [master plan](PHASE_7_MASTER_PLAN.md) and the original [matrix](PHASE_6_ACCEPTANCE_MATRIX.md) remain in force. This is a technical and gameplay progress record. It confers no distribution approval.

## What changes a career

| Track | Implemented consequences | Evidence and limits |
|---|---|---|
| Work and family | Pay follows days served under each schedule. A job change cannot retroactively reprice a week. Personal time, fatigue and essential bills compete with trips and group work. Household work can reduce the bill. A shortfall affects the character. | Separate household and club accounts. Save versions 32–33 retain work periods and bills. Unsupported older weeks stay unpriced. Payroll and native diary checks include a midweek change and repeated settlements. |
| Entry and progression | A real encounter, logistics lesson and personal introduction can precede a sponsor decision. The organization reviews admission. A trainee and sponsor must attend a paid fixture together for a debrief, once per fixture in its review period. Reviews can lead to promotion. | Versions 34–35. RU and EN introduction, pledge, later admission, two distinct reviews and promotion into active membership. Check absence, resignation and duplicate credit. Simulated later advancement does not substitute for a human campaign. |
| Disputes and mandates | Confidence follows the incumbent. A stalled issue can be addressed in person or lapse without a fabricated majority. The next issue can then proceed. A failed challenge needs new evidence. | Version 36. Older 2051 and 2076 saves with 350 and 1,002 ballots went through speech and waiting paths in the native client, including reload. The uninterrupted series capped at three ballots on one question. |
| Independent groups | Seat shortages and repeated encounters have consequences for other groups. Autonomous recruitment, departures, succession, ties, expenses and community activity continue during personal play. | Tested seeded recurring worlds and a later generation in charge. Real membership and paid bookings are required to support shortage claims. Insufficient career consent and late cash growth are follow-up items below. |
| Matchday | Paired rehearsals for small travelling groups, founder and revival evidence, paid attendance and mentorship connect preparation to the next generation. | Native chorus and linked display cases, founding record and revival corruption tests. No assumption of automatic attendance or deployment. |
| Retirement | A named veteran can leave office, keep a diary and relationships, mentor and see the current leader separately from their own historic win. Further mentoring needs a new shared experience. | A 2076 slot reopened at 1280×720 in both languages. Contact pagination, search, diary, seven days, save and reload passed. An old election used to obscure the incumbent. |

## Comparative series before consent and home pricing changes

[Sixteen dated snapshots](PHASE_7_HORIZONS.csv) follow Elena Sokolova from 1 July 2026 in Railway Terrace Group. Each policy starts independently with seed 2026. A second council run with seed 99 reached years 5 and 10. Compression and format are native. Versions describe used features, so the four routes can legitimately have different versions. Each checkpoint actually reloaded, produced identical bytes on the immediate re-save, and continued from the loaded world. The files reflect successive builds during development. Do not demand identical trajectories after rules change.

| Year 50 | Contacts | Passport | Debriefs | Personal cash | Home group size / cash | Other size |
|---|---:|---:|---:|---:|---:|---:|
| Passive | 0 | 146 | 0 | 8035 | 2 / 240 | 48 |
| Travel | 40 | 300 | 0 | 211 | 2 / 60 | 48 |
| Council | 49 | 283 | 113 | 1625.8 | 48 / 28950 | 4 |
| Handover | 49 | 283 | 113 | 1067.8 | 48 / 26810 | 4 |

The council route and handover matched through year 25. At year 50 the retired career showed Yaroslav Sorokin in office. Passive means no personal decisions. The organization still buys places. A leadership crisis on 20 February 2060 installed the silent player. This is a consent defect. The fixed home supply price also left much larger groups with growing balances. Both require comparison against this baseline.

A visit is sampled every 14 days. The counts cover decisions in the harness, not all actions in the client. Handover offered none of those primary actions at 227 of 652 visits in years 26–50, with a longest gap of 14 visits. Travel and council saw zero new primary action kinds in that interval. More records, financial solvency and successful loading do not establish lasting interest. Human play and late campaign tuning remain open.

## Reproduction and safeguards

Build Terrace.sln from the repository root. Choose a new empty QA destination for each set of runs. Let OUT be a new local directory. The harness writes compressed slots, including a temporary reload file per policy directory.

```sh
h=tools/Terrace.SimulationHarness/bin/Debug/net8.0/Terrace.SimulationHarness.dll
for strategy in passive travel council handover
do
  dotnet "$h" --career-horizon 50 2026 "${OUT:?}/$strategy" "$strategy"
done
python3 -B tools/qa/check_career_continuity.py "$OUT/passive" "$OUT/travel" "$OUT/council" "$OUT/handover"
dotnet "$h" --career-horizon 10 99 "$OUT/variant" council
python3 -B tools/qa/check_career_continuity.py --years 10 "$OUT/variant"
```

The independent reader checks stable identities, retained history, memory and transaction links, contacts, passport, balances and ballots. A negative case flags the old 1,002-ballot slot. Use the actual 50-year handover for tools/qa/veteran_career_route.gd with TERRACE_QA_CAREER_SLOT pointing to a QA copy. Live user saves are outside this work.

## Acceptance and recovery

* The first integrated series passed 317 simulation and 233 persistence tests, 4 asset and 4 transfer tests, the export allowlist and 183 local registry entries. All 113 standalone Godot cases have passing logs. One run failed its old Russian retirement wording. Both languages passed again with a stricter transition date. The prepared economic, strategy, career, seasonal, regional and deterministic reruns passed separately.
* The 25-step display journey passed in both languages through separate processes. The Mac export from a78746d passed two save and reopen pairs with and without local development artwork. [Windows job 49423771485](https://github.com/Konstantin-KKV/TERRACE/actions/runs/49423771485) passed exported play, restart and windowed input on that source. This does not certify every desktop or the exact earlier transferred executable.
* The local life7 evidence folder holds the 33-frame gallery, 18 compressed QA saves, checksums, test logs and independent recovery bundles. Use a fresh clone from the specified branch and verify the full tree. Development artwork and credentials are outside Git recovery. Do not restore an intermediate split commit af34ce3 as a playable build. Two misplaced client statements were corrected in 310263a. The integrated anchors above supersede it.
* Independent listening, hardware-specific Apple Silicon checks, geographic breadth, unavailable desktop services and commercial asset review remain separate. No Steam submission, commercial package, paid engagement or closed alpha was initiated.
