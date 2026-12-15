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

## Second series · 8c3fe62

The [updated 2026 pilot](PHASE_7_HORIZONS_CURRENT.csv) and [seed 99 comparison](PHASE_7_HORIZONS_SEED99.csv) retain distinct policies. The first series remains available for comparison. Read the row date, format and compressed-file digest before comparing results. Current actor and home group are unchanged.

| Change | Confirmation and limit |
|---|---|
| 9c8a8c8 · consent | In personal mode, silence and an old candidacy cannot install a successor. Another eligible member may stand. A current, explicit bid still works and an incumbent keeps the mandate. At year 50 both passive and travel policies leave Pavel Morozov in office while the player can lead under council. A two-person group without willing replacements still has a weak succession pool. |
| 8c6aba2 · cash | Home materials cover eight eligible places at 80, then one additional share per eligible place. These are pilot playtest values. Applies to new recurring classic league orders only. No extra charge on top of two-division running costs. Council ends with 42 members and 6640 versus 48 and 28950 before. The autonomous group opposite travel ends at 48 and 6420 versus 48 and 28852.5. Recruitment and later decisions also changed. |
| 630baa2 · paid print | [D05](PHASE_6_ACCEPTANCE_MATRIX.md) now distinguishes reserved, issued and retained print batches. No fictional legacy quantities or withdrawal refund. |
| 8c3fe62 · veteran lessons | The veteran can spend two private hours on a known younger adult in the same group who missed an actual paid visit five years ago or earlier and attended a later paid visit with them. A home display gives cultural work, an away visit gives logistics. A learner already holding the skill is ineligible. A source fixture and a learner can each be used once. Sharing has no financial effect. Two personal memories, a private journal entry and a group-restricted history record are tied to both outcomes. A save first requires v37 on that choice. Prior slots retain their feature versions. |

### What changed after retirement

With consent and new prices but before the new lesson, the last 25 years of handover had 252 visits with no primary action among 652 fortnightly samples. The same run with lessons has 220. The longest gap fell from 16 to 15 visits. There were 119 opportunities and 34 different students. The player reached 2076 with 49 contacts, 276 passport visits, 108 trainee reviews and 1089.8 of their own money. Yaroslav Sorokin leads 43 members. The group holds 5440. Seed 99 still follows the first series at five and ten years.

The change fills some quiet periods. It does not solve all long-term repetition. These 34 particular lessons were all cultural. The sponsorship route had already taught logistics to the next cohort. In a separate native case a 2026 home visit and a shared September 2075 visit enabled Kseniya Tikhonova to learn in July 2076. The pointer route in Russian and the English keyboard route preserved both original receipts, unchanged balances, private records and a functional diary link back to the right page of 49 people. The route used a copy of the pre-lesson 2076 save to retain the choice. The end-of-run v37 checkpoint has already spent it.

The simulation still needs new dilemmas in middle and late seasons. Passport accumulation in a passive career, low family support without intervention, tiny organizations with an ageing incumbent and repeated primary action types deserve targeted play review. No human enjoyment result is inferred.

### Acceptance evidence · 15 December 2026

| Area | Result |
|---|---|
| Source | 8c3fe62 is the game source. 5b2bbe9 adds reproducible controls to the harness. Later documentation does not modify the client. The internal universal app was made at 8c3fe62. |
| Managed code | Build completed with zero errors and warnings. 338 simulation and 250 persistence checks passed. The new lesson cases cover home, away, a shared source, eligibility at the fifth anniversary, invalid receipts and later departure. |
| Godot | 115 standalone checks passed, including both new home quote routes. The two intentionally malformed slot scenarios warn about a null Organizations section. The 17 prepared route checks and subsequent strategy, regional and repeated long campaign assertions passed separately. The sweep overlapped a change to the veteran panel. Both localized veteran routes ran again on the final client. |
| Native play | Russian and English 25-step journeys passed with process restart. The continuity suite covered ordinary play, no display and withdrawal in both languages on the custody implementation. English keyboard and Russian pointer tests passed on the first possible day of the away lesson in 2031 and on a deferred home lesson in 2076. The completed 2076 v37 save passed search, diary, seven more days and reload in both languages. These are native engine input tests. They do not prove accessibility service behavior or independent listening. |
| Repeatability | The 16 current pilot saves plus two seed 99 saves matched independent digests. Four controls with the lesson deferred reproduced the pre-lesson bytes, including year 50. The new lesson was offered at 545 visits in the deferred late segment. That is repeated availability, not 545 unique decisions. The original comparison of 252 vs 220 empty samples uses the build before and after the new ability. |
| Export | Four asset and four Windows transfer tests passed. Export allowlist passed, 183 development registry entries matched. The local Mac build passed two save/reopen pairs with and without development art on Intel. The [Windows job for 8c3fe62](https://github.com/Konstantin-KKV/TERRACE/actions/runs/49426369505) passed export, play, reopening and windowed controls. This job does not run the specific 50-year desktop lesson. |
| Local evidence | Local-TERRACE/life7/TERRACE-7-current.zip contains 48 distinct native captures from the incremental series. TERRACE-7-saves.zip carries 23 checked saves across two seeds and five additional control slots. The earlier series and original Phase 6 evidence are separate. |

For a fresh build, run bash tools/qa/verify_phase7_veterans.sh with a display and GODOT_BIN set to the Mono editor. This creates a separate 50-year control using the defer policy. The script also accepts the absolute path to the archive's controls/defer-50.json as its only argument. It creates the 2031 case using --away-story-slot, verifies both languages with separate directories and leaves the originals untouched. Use --career-horizon 50 2026 with a new destination and the handover policy for a character who already taught the next generation.

**Internal decision.** The current build is suitable for internal play and further simulation work. The baseline, follow-up, and unresolved external requirements stay independent. The 5, 10, 25 and 50 year horizons, technical checks and human enjoyment have different acceptance criteria. No release or financial commitments follow from these results.
