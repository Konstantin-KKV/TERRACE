# Phase 7 · gameplay walkthroughs

## Current movie · 4e743b4

Open `Local-TERRACE/p7-mandates/current/TERRACE-P7-gameplay.mp4`. Its four chapters use scripted inputs in separate Godot windows. No audio track is included. English and Russian stills are in `TERRACE-P7-gallery.zip`.

| Start | What to check |
|---|---|
| 00:00 | In the workshop Aida’s signed issue reaches Mikhail at the paid fixture. The second issue draws on a 4–0 result. Mikhail signs it, Aida reads it and his trust in her changes. The archive retains the exact link after reload. |
| 00:18 | The workshop revises 22 of 96 cells. The booked design consumes a single paid lot of 32 cells. Two actual holders attend. The 96, 97, 200 and 1,008-person grip studies are synthetic and the original count returns. |
| 00:53 | Railway cannot see North’s private records. After changing groups, search for the tied ballot in 2027, the 2028 trip and Roman’s 2035 lesson with Aida. The ledger, dates and stored history remain unchanged by reading. |
| 01:05 | An older July 2076 carer slot starts at zero family support. Reserve four Sundays. At two visits the score is 30. After a reload, all four bring it to 60 on 29 July. Total time is 13 hours, with 20 prepaid and 108 in household costs. Four manual visits took 12 hours at the same cash cost. |

The ballot route takes `scenarios/2026-challenge-10.json.gz`. The Sunday route takes `seed99/recovery/recovery-50.json` with `--family-sundays`. Give the absolute path as `TERRACE_QA_CAREER_SLOT`. Each route copies its input into isolated user storage. In the film the Sunday checkpoint comes from the earlier compatibility series.

## Earlier route evidence · cf2eef8

These are scripted routes with isolated copies. Different years and roles come from separate campaigns. The film `Local-TERRACE/p7-closure/TERRACE-P7-review.mp4` shows input in the native client at 2c11fb7 before the background witness optimization. The last windowed season route and two exported restarts run that optimization. The gallery folders below refer to `TERRACE-P7-gallery.zip`.

| Chapter | Player action and result | Source and boundary |
|---|---|---|
| 00:00 | A · The player leaves the parent, obtains a local sponsor and enters Kalinovka as a regular member. On 11 July 2026 the old register still says former member after reload. | 01, English and Russian. Prepared service and affiliation. Pointer buttons and a scripted selection signal |
| 00:17.375 | B · Choose a design, reserve a lot, pay 66 once, review the result and continue after reload. Two holders actually deployed it. | 02–07. The separate study of 96, 97, 200 and 1,008 spectators is synthetic. Four hands return to the real deployment |
| 00:48.250 | E · Choose a facsimile for 35 on 22 September 2051. Mikhail teaches Gleb Sorokin three weeks later. Jump from the dated journal to the museum original from 20 September 2026. | 08–09. The English route chooses free oral instruction. Both open accession `c3a5f5a9-635a-d06c-fc53-aea9536db54f`. Managed tests cover filing and missed teaching |
| 01:07.250 | C · A volunteer commitment overlaps work in 2076. Cooking and rest change projected health from −7 to +1. The next bill is 20. | 12. The comparison without those choices cost 30.5 on the earlier migrated career. The current press run also verifies the protected 20 payment |

Additional scenarios outside the film follow.

* **C · Recovering from zero support.** Use two copies of the genuine seed 99 recovery slot on 1 July 2076. Spend three hours each week for four weeks, save and reload midway. By 29 July visits cost 128 including household bills and restore support to 60. Housework costs 80 and restores it to 20. The same 12 hours produce different practical options. See 13–14.
* **D · Leaving the world alone.** Passive play leaves Railway at three members and North at 47 in both seeds. [Independent controls](PHASE_7_BALANCE_REPORT.md) vary North's initial cash, training, founders and confidence with an inactive player. These are harness comparisons. In 16 the Russian windowed client completed two seasons, checked 36 fixtures, admission, handover, a veteran and the historical standings.
* **E · Returning to an old group.** Six native checks cover a 2031 away gathering and 2076 home meetings in both languages and two display sizes. The separate Russian veteran route found a generated contact through pagination, checked the intake date, advanced a week and reopened the slot. See 10–11. The [outcomes](PHASE_7_OUTCOMES.md) trace one recovery over almost twenty years.

## Earlier campaigns

These runs cover directive §§132–138. Logs for A–C start in `Local-TERRACE/phase7-master/`. The final seed series and veteran replays for D–E are in `Local-TERRACE/phase7-verified/`. A and C used windowed Godot with isolated saves. The `live-extra` routes ran Godot headlessly. The long campaigns used the simulation harness.

## A · A new supporter

Nikita Lebedev started outside North Stand on 1 July 2026. He met Aida, applied, secured her recommendation and studied. After admission on 3 July he helped the group, spent 22 of his own money on a ticket, attended the home match and became an active member without taking office.

The clock stopped on 9 July even after reloading and trying again. On 22 July, before the group allocated seats, the Russian pointer run chose travel. The English keyboard run took a station shift. On 24 July the traveller had two passport stamps and no shift pay. The worker had one stamp and one wage. The passenger list agreed. Reload preserved both histories and accounts.

The same Russian travel route took **16 date-changing actions with the original controls and 5 with protected advance**. This excludes navigation, saves, inspection and the deliberate repeat at the deadline. The candidate selector was scripted. See `Local-TERRACE/pacing-master/{manual-a,ru-e,en-e}/run.log`.

## B · Leading a group

In both languages the council accepted club funding despite Mikhail Orlov's stated preference for self-funding. The minutes survived reload without creating a payment. The route continued into the workshop and checked the recorded display. A separate mentor route took Margarita Nazarova through admission and two match reviews to active membership. See `full-suite/assembly-*.log` and `live-extra/learner-*.log`. The separate `PhaseSevenChairJourneyTests` route followed one mandate through 1 July 2027. North Stand nominated Nikita, Sofia and Dmitri. Dmitri initially failed to get a recommendation. A negotiated leadership settlement failed, the game saved with the challenge unresolved, and Aida won three votes with the previous chair dissenting. A paid home trial admitted Dmitri. He signed a 20-copy issue. The group chose a charter carrying all five over rail carrying three. Cash, five stamps and the privacy of the issue matched its receipts. The uninterrupted and resumed paths reached identical save bytes in the following season. This continuous test used the organization API. The individual windowed routes cover portions of it.

In `Local-TERRACE/pacing-master/ru-group-e/run.log`, the player advanced a quiet week and chose 12 July. The booking deadline stopped play on 9 July. A single 80 payment bought the banner for the next day's match.

Three replays of the same rented headquarters with 150 free cash produced different outcomes by 24 July. Spending 140 on the home display left too little for rent. The group lost its room and 120 deposit on 8 July. Two of four required people turned up on 10 July. Rail brought two travellers and left 15. Paying rent alone left 105. Both alternatives kept the room. See `live-extra/priority-*.log`.

## C · Financial pressure and recovery

In `test-carer/run.log`, Nikita started with 130, stopped working and fell short after eight weeks. The fourth household payment took only 25. After reload, full-time work and housework cleared the warning within a week. In `test-trainee/run.log`, the same character began with 48 and completed three classes. The qualified part-time offer reached 36 after placement. The mixed pay periods actually credited 31.2 and 30.4 respectively. Both saves reopened without changing personal records or transactions.

A separate continuous simulation, `PhaseSevenRecoveryJourneyTests`, followed Railway chair Pavel from 1 July to 1 October. His open event attracted two of four required people. The payment stood and no keepsake was created. Three 1–1 votes left the funding motion lapsed. He paid 10 in August dues, exhausted his savings and fell 20 short on household costs. On 26 August he stepped down voluntarily and lost access to payment review.

After reload, full-time work and housework reduced his bill to 20 and restored positive savings. On 2 September he returned as a veteran, reviewed the original failed event payment and left his successor in office. By October he had saved more. The second reload preserved the single debit, outcome and motion. This test exercises the live simulation. A continuous windowed replay of the same three months remains open.

## D · An inactive player

The passive harness observed Elena Sokolova every 14 days without choosing actions. North Stand evolved independently. The table uses `seed2026/passive.log` and its saved campaigns. In `seed99/passive.log`, the first year ended with one tie instead of two. Membership and cash matched at each checkpoint. At year 50 the history counts were 4,485 and 4,501 respectively. Both runs reloaded byte for byte.

| Year | Current North Stand members | Group cash | Ties among members | World history records |
|---|---|---|---|---|
| 1 | 2 | 695 | 2 | 93 |
| 5 | 6 | 662.5 | 10 | 464 |
| 10 | 8 | 895 | 15 | 960 |
| 25 | 22 | 2,730 | 42 | 2,477 |
| 50 | 47 | 6,005 | 92 | 4,485 |

## E · One organization across generations

In `seed2026/passive/passive-*.json`, the first story programme from September 2026 retained its source and contents through year 50. The gathering became a tradition in 2027. Four members later left after repeated missed away seats. North Stand recorded four successions from 2063 to 2075. Of its 47 current members, 46 joined after the start. Its 47 keepsakes included 42 story programmes, three tournament badges and two thank-you cards. Repetition remains a concern.

Separate Godot runs cover two completed seasons, intake and handover in `full-suite/seasons*.log`, and the 2027 and 2028 signed reviews in `live-extra/annual-minutes.log`. Fifty years of automated continuity cannot establish sustained player interest.

The seed 2026 press and recovery runs ended with 3 and 36 current Railway members respectively. Starting terms and decision patterns both changed, so the gap cannot be attributed to either alone. See `seed2026/press.log` and `seed2026/recovery.log`.


On the final seed 2026 deferred slot, windowed 1280×720 and 1600×900 replays used the 10 July 2026 home visit for a 2076 lesson with Kseniya Tikhonova. In a separate 2031 away route Pavel and Elena used a witnessed visit for logistics. Each of six RU/EN routes checked two hours, a skill, two memories, reload and refusal of a duplicate. The handover slot separately reopened at 2076, paged contacts, checked the incumbent, advanced a week and reopened the saved state. See `veterans.log` and `veteran-ru/run.log`.
