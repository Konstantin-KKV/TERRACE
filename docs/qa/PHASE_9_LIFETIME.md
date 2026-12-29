# Phase 9 · After a break

Use alongside the [cadence controls](PHASE_9_CADENCE.md) and [private reader](PHASE_9_MENTOR.md). The [checkpoint data](PHASE_9_LIFETIME.csv) describe Elena Sokolova, Railway Terrace Group, pilot only. Two seeds (99, 2026), observations every fourteen days and a single main choice on each visit. Both controls and both forks use the original simulation. The harness changes only one strategy priority after an actual return.

## Matched outcomes

Elena stepped back on 8 January 2031 and resumed activity on 13 January 2038. With each seed, comeback and return-sponsor saves are identical through year 25. The first strategy never chooses to sponsor a pupil. Its 30 offered samples in the last interval include recurring opportunities. They do not signify 30 different pupils. The branch takes an eligible recommendation ahead of its other activities. The council decides membership independently.

| Year 50 or stated interval, same figures in both seeds | Comeback | Return and recommend |
|---|---:|---:|
| Lessons / distinct learners | 5 / 5 | 12 / 2 |
| Signed / admitted | 0 / 0 | 2 / 2 |
| Members in statuses new through veteran | 2 | 4 |
| Group outcomes / total seats occupied, years 26–50 | 16 / 32 | 32 / 103 |
| Group cash | 120 | 220 |
| Personal visits / away | 259 / 124 | 259 / 124 |
| Family support / health | 67 / 87 | 44 / 91 |

Both referrals came very late, 19 October 2061 and 23 October 2069. An early introduction is insufficient on its own. More repeat teaching and poorer family support are observed outcomes under these priorities. No fixed bonus or family penalty was added. Neither run justifies a blanket increase in recruitment. The long delay to an eligible lesson still deserves separate study.

The other fork prioritizes taking office, teaching and stepping back once a trained organizer is available. The defer control skips optional historical accounts. Elena held office at years 5, 10 and 25 and handed it back on 7 July 2055. At year 50 the chair was again the original other founder in all four cases. No younger chair was demonstrated. The share strategy produced 34 stories against zero, 42 versus 41 members with seed 99, 39 versus 39 with 2026. Nonleadership play, campaign ending, a generational change of protagonist and regional outcomes need additional evaluation.

## Reproduction

Run Terrace.SimulationHarness --career-horizon 50 SEED PREFIX-SEED-ROUTE ROUTE for each pair. The first prefix covers comeback, handover, defer. The second covers comeback, return-sponsor. Use fresh directories and no optional trace flags. Run python3 -B tools/qa/phase9_lifetime.py FIRST_PREFIX SECOND_PREFIX REPORT.csv. Private prefixes late89 and late90 contain ten runs. All 50 checkpoints had exact serialized reloads, correct character age, unique events and intact earlier commitment and history prefixes. The ten repeated comeback checkpoints matched exactly. Interval counts exclude the previous checkpoint day. Types are distinct record kinds. They alone cannot demonstrate narrative variety.

Godot veteran_career_route.gd with --chronology --archive-prints and TERRACE_QA_CAREER_SLOT set to the seed 2026 handover-50.json passed RU 1280×720 and EN 1920×1080 (elderly90). First attempt assumed at least 50 records on the currently selected page. The last page has 23. Home must now select row zero on a populated first page, End must select the very last ID with Next disabled. The person stayed Elena, 25 in 2026 to 75 in 2076. Contact pagination, first generation printed record, current chair, advance to 8 July, save and restart passed with the source unchanged.
