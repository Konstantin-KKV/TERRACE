# Phase 7.1 comparative balance

**The largest surplus relative to monthly dues arose when a small group kept collecting after covering its plans.** The conservative group ended with 450 months of dues in the reference run and 18 months after the changes. Both paid for 50 home dates. Expansion still produced the largest treasury, the largest group and the most match visits. That advantage and the lack of late turnover need further playtesting.

## Evidence and boundaries

[Checkpoint CSV](PHASE_71_BALANCE.csv) contains 200 observations from 40 deterministic campaigns. Each version ran ten policies with seeds 99 and 2026. Each run saved at years 1, 5, 10, 25 and 50 from 1 July 2026. The baseline uses 539c856 and the same strategy harness. The candidate is the measured Phase 7.1 run in `Local-TERRACE/p71/final`. All 20 unique jobs reported exit code zero in `final.log`. SHA-256 identifies each exact compressed save. These are paired tests on one fictional pilot starting world. The five checkpoints within a run are dependent.

Seven group policies start with North Stand Collective and 1,000. Three personal routes start with Elena Sokolova, 100 in personal savings and Railway Terrace Group with 620. They sample opportunities every 14 days. The group harness advances through planning and fixture dates. A personal campaign can influence a treasury through membership and office. Keep those treasuries separate from player savings.

The analyzer matched all checkpoint digests, independently reconciled both organizations at each checkpoint, checked each personal balance against the log, matched attendance to passport totals and byte-compared all 40 final reloads. Ordinary cash excludes every transaction linked to a restricted fund. Positive inflows and costs are separate. Group revenue outside dues and uncategorized ordinary spending were both zero across this grid. Blank personal fields mean that the run had no individual career.

## Ordinary treasury

Ranges are minimum / median / maximum across policy and seed pairs in each mode. They include the preserved account of a dissolved group. The personal-mode rows show its selected organization's account.

| Mode | Year | Reference | Candidate | Reference save MiB, median | Candidate save MiB, median |
| --- | ---: | ---: | ---: | ---: | ---: |
| group | 1 | 325 / 970 / 1160 | 325 / 970 / 1160 | 0.025 | 0.025 |
| group | 5 | 145 / 850 / 1800 | 110 / 370 / 1335 | 0.098 | 0.095 |
| group | 10 | 85 / 1160 / 2600 | 110 / 355 / 1875 | 0.199 | 0.182 |
| group | 25 | 40 / 1220 / 5000 | 110 / 250 / 3565 | 0.705 | 0.662 |
| group | 50 | 25 / 1170 / 13120 | 110 / 330 / 8740 | 2.250 | 2.134 |
| personal | 1 | 170 / 200 / 350 | 170 / 200 / 350 | 0.038 | 0.038 |
| personal | 5 | 230 / 295 / 540 | 230 / 295 / 540 | 0.176 | 0.175 |
| personal | 10 | 220 / 500 / 880 | 220 / 500 / 870 | 0.375 | 0.373 |
| personal | 25 | 260 / 1650 / 3050 | 260 / 1555 / 2685 | 1.196 | 1.204 |
| personal | 50 | 240 / 4785 / 8900 | 240 / 4252.5 / 6480 | 3.387 | 3.422 |

Pairs below are seed 99 / seed 2026. A single value means the two results agree. The reserve divides closing cash by ten per current dues-paying member. It measures the scale of reserves relative to standard monthly dues. It does not forecast how long fixed commitments can be paid.

| Policy | Y1 | Y5 | Y10 | Y25 | Y50 | Y50 reference | Reserve months |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| neglect | 325 | 110 | 110 | 110 | 110 | 25 | No payers |
| rebuild | 325 | 110 | 975 | 1025 | 1015 | 1170 | 11.28 |
| expansion | 985 | 1335 | 1875 | 3565 | 8740 | 13120 | 15.33 |
| creative | 850 | 250 | 255 | 240 | 240 | 240 | 12.0 |
| travelclub | 970 | 370 | 265 | 220 | 280 | 220 | 14.0 |
| conservative | 1160 | 1120 | 675 | 250 | 360 | 9000 | 18.0 |
| community | 1100 | 960 | 355 | 365 | 330 | 7470 | 16.5 |
| passive | 350 | 290 | 220 | 260 | 240 | 240 | 12.0 |
| council | 170 | 230 / 300 | 560 / 440 | 1645 / 1465 | 4495 / 4010 | 5300 / 4270 | 11.83 / 10.84 |
| household | 200 | 540 | 740 / 870 | 2170 / 2685 | 6330 / 6480 | 8790 / 8900 | 14.39 / 14.4 |

## Where the money went

The candidate classic pilot can pause dues after three completed seasons from 2028 onward, subject to tenancy and branch obligations. At 18 months of ordinary dues in reserve it pauses calls. Below 12 it resumes. A rent commitment or affiliated branch can bring collection back sooner. Above eight paying members a July register and card renewal costs half the additional monthly dues, limited by available cash. Eligible home orders scale with covered places beyond eight. These are the rules of the classic pilot in [AssociationPressure](../../src/Terrace.Simulation/AssociationPressure.cs) and [OrganizationOperatingCosts](../../src/Terrace.Simulation/OrganizationOperatingCosts.cs). The two-division rules are separate.

- **Conservative.** The group books at most one home date per calendar year when it holds six months of dues. Both versions spent 4,000 on matches. The baseline collected 12,000 over 600 months. The candidate collected 3,540 over 177 months and spent 180 on anniversary printing. Together those two changes account for the 8,640 decrease in closing cash. Nineteen pauses and eighteen resumptions still create a repeating cycle.
- **Community.** Four planned projects a year and a June fundraiser produced 200 completed events, 200 collectibles and one established tradition. Ordinary project costs stayed at 5,530. The separate fund received 1,500 and paid 1,470. Its 30 left over cannot finance routine travel. Ordinary dues fell from 12,000 to 5,040. Printing added 180. The same number of projects now leaves 330 in ordinary cash.
- **Expansion.** Repeated recruitment and attempts to book both home and away brought in 195,120 of dues in each version. The candidate spent 134,010 on travel, 47,060 on home preparation, 6,130 on operations and 180 on commemorative printing. Match spending fell by 1,930 against the baseline. This partly offsets the two new categories and explains the net 4,380 fall in cash. Dues never paused. The group still grew from 9 at year one to 57 at year fifty without an exit. Only one held an active or organizer role at the end. Left-behind counts rose from 66 to 96 as visits fell from 9,572 to 9,449.
- **Travel.** Away-only bookings fell from 142 to 134. Transport spending fell from 12,780 to 12,060. Attendance fell from 284 to 268. Dues totaled 11,520 and printing cost 180. The candidate closed at 280 after reaching a low of 20. Simultaneous changes in collections and purchasing preclude attributing the missed trips to a single cause.
- **Creative.** Home plans used 5,200, displays 5,760 and 50 publications of 20 copies each cost 1,500. All 50 issues have a handout recorded. Commemorative printing cost a separate 180. Complete displays rose from 140 to 141. Booking a display and buying a group match plan are different actions, with 65 settled plans and 130 attendee visits.
- **Neglect and recovery.** Both paid 1,770 into premises, including 82 rent installments, while otherwise inactive. Both dissolved by year five with 110 preserved. Neglect remained dissolved. Rebuild resumed after five years, revived the original association and completed 180 community events. It spent 135 on anniversary printing. Its 105 remaining in the restricted fund is separate from 1,015 in cash. The closing roster includes one inactive registration.
- **Unexercised categories.** No merchandise transactions, regional crises or separate sales revenue appeared. The normal pilot uses fixed nominal rates without automatic annual inflation. [Regional economy](../../src/Terrace.Core/RegionalEconomy.cs) supports rate changes during a crisis. No conclusion about crisis pricing or commercial sales follows from this sample.

## Membership and historical activity

Year 50 candidate counts are cumulative except for current roles. Registered includes candidates and inactive members, excludes former and expelled members. Roster covers new, regular, active, organizer and veteran roles before individual fixture checks. Core counts active and organizer roles only. Dues roles are regular, active and organizer. Admissions count the recorded candidate route. Exits count explicit membership changes to former or expelled in the English pilot history. Revival can bring a former member back without a fresh admission. Succession counts recorded leadership appointments, with vacancies and revival tracked independently.

| Policy | Registered | Roster | Core | Admissions | Exits | Successions | Plans | Visits | Left behind | Events | Kinds | Final five years, events |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| neglect | 1 | 0 | 0 | 0 | 1 | 0 | 0 | 0 | 0 | 4 | 2 | 0 |
| rebuild | 10 | 9 | 1 | 6 | 1 | 0 | 246 | 1974 | 228 | 12 | 6 | 0 |
| expansion | 57 | 57 | 1 | 55 | 0 | 0 | 292 | 9449 | 96 | 57 | 4 | 6 |
| creative | 2 | 2 | 1 | 0 | 0 | 0 | 65 | 130 | 0 | 9 | 4 | 1 |
| travelclub | 2 | 2 | 1 | 0 | 0 | 0 | 134 | 268 | 0 | 9 | 4 | 1 |
| conservative | 2 | 2 | 1 | 0 | 0 | 0 | 50 | 100 | 0 | 9 | 4 | 1 |
| community | 2 | 2 | 1 | 0 | 0 | 0 | 0 | 0 | 0 | 9 | 4 | 1 |
| passive | 3 | 3 | 2 | 1 | 0 | 1 | 146 | 261 | 0 | 9 | 3 | 0 |
| council | 38 / 37 | 38 / 37 | 16 / 17 | 36 / 35 | 0 | 3 | 259 / 251 | 4686 / 4260 | 207 / 159 | 37 / 36 | 5 | 3 / 5 |
| household | 44 / 45 | 44 / 45 | 5 / 4 | 42 / 43 | 0 | 3 | 276 / 274 | 5933 / 6196 | 131 / 101 | 24 / 22 | 4 | 1 / 0 |

A visit is one attendee on a resolved group plan. Left behind counts places missed across matches, so one person can appear more than once. An event here is a selected-group TriggeredEvents record. Kinds count definition IDs. The CSV also records definition and choice combinations, distinct attendees, history categories, office vacancies and leadership confidence. The latter is distinct from individual reputation. There is no separate organization reputation scalar in these saves.

Two neglect runs remained dissolved at year 50. The two rebuild runs revived. The other sixteen were operating throughout the sampled checkpoints. All seven group policies showed identical selected-group economic and attendance outcomes across the two seeds at year 50, even where the other association varied. Expansion left the other association with just two roster members and 130 in cash, compared with 46 and 5,000 / 5,010 under conservative play. This points to competition for recruits. Two seeds cannot isolate every cause.

## The final service decisions

[GroupService](../../src/Terrace.Core/GroupService.cs) recognizes 10, 25, 40 and 50 documented calendar years of activity. Each specialty earns at most one credit per year. Eligible work consists of attended paid home or away plans, completed gatherings or paid publications. A threshold produces a single invitation from the leading specialty. [The decision](../../src/Terrace.Simulation/GroupServiceDecisions.cs) is available for 35 days to a controlled association. The group can spend 45 ordinary units on a booklet for a five-point confidence effect subject to the confidence ceiling, teach a missing skill to an eligible younger member, or leave the milestone in the records.

The 20 final campaigns produced 46 invitations across both seeds. The harness selected printing every time. Each recorded print linked to a distinct debit of 45, totaling 2,070 across the runs. Rebuild reached three thresholds per seed after reopening. Expansion, creative, travel, conservative and community each reached four per seed. The personal policies and neglect received none. This grid cannot establish whether players would prefer teaching, especially when confidence is already high. All 30 personal snapshots matched their intermediate counterparts byte for byte.

The intermediate batch in `Local-TERRACE/p71/after` had 15 of 20 campaigns with no selected-group triggers in years 46–50. The final batch has **7 of 20**, including both dissolved associations. Ten late service invitations reached ten runs. Eight of these had otherwise empty late periods. Expansion already had five triggers of one kind in each seed and now has six across two kinds. Excluding service invitations still leaves 15 quiet campaigns. The additional choice improves milestone coverage while the test policy repeats one response.

### Change from the intermediate run at year 50

Each row holds for either seed. Costs are positive. Changes in other spending include differences in the timing and mix of bookings. These comparisons reconcile the accounts and do not establish that the booklet alone caused every change.

| Group policy | Prior cash | Final cash | Dues change | Print cost | Other spending change | Change in visits |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Conservative | 280 | 360 | +260 | 180 | 0 | 0 |
| Community | 310 | 330 | +200 | 180 | 0 | 0 |
| Expansion | 9,090 | 8,740 | 0 | 180 | +170 | −40 |
| Travel | 280 | 280 | 0 | 180 | −180 | −4 |
| Creative | 260 | 240 | 0 | 180 | −160 | −8 |
| Rebuild | 1,060 | 1,015 | 0 | 135 | −90 | −15 |
| Neglect | 110 | 110 | 0 | 0 | 0 | 0 |

Community and conservative play still ended with nine events from four definitions despite their different projects. These totals exclude other history, match outcomes and personal actions. The next comparison should test changing strategies mid-career, competition for organizers and responses to a lost leader.

## Individual careers

The following totals exclude the opening 100 from income. Player stamps include recorded attendance with the group. A stamp does not imply a player-funded ticket.

| Route | Seed | Income | Essentials | Home help | Family | Tickets | Other costs | Spent | Cash | Reference cash | Stamps | Reputation | Family support | Health |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| passive | 99 | 78270 | 70335 | 7761 | 0 | 0 | 0 | 78096 | 274 | 274 | 75 | 0 | 0 | 80 |
| passive | 2026 | 78270 | 70335 | 7761 | 0 | 0 | 0 | 78096 | 274 | 274 | 75 | 0 | 0 | 80 |
| council | 99 | 81754.8 | 73166.5 | 650 | 4395 | 3192 | 36.0 | 81439.5 | 415.3 | 434.3 | 166 | 100 | 58 | 95 |
| council | 2026 | 81710.8 | 73156.0 | 624 | 4410 | 3178 | 36.0 | 81404.0 | 406.8 | 406.8 | 165 | 100 | 51 | 85 |
| household | 99 | 79586.8 | 72960.0 | 143 | 4285 | 748 | 36.0 | 78172.0 | 1514.8 | 1488.3 | 143 | 100 | 59 | 81 |
| household | 2026 | 79602.8 | 72981.0 | 208 | 4290 | 748 | 36.0 | 78263.0 | 1439.8 | 1474.8 | 139 | 100 | 50 | 83 |

Passive play leaves little disposable income and zero family support. The council route buys more travel and promotes a larger core. Household play earns less, supplements wages with station shifts and retains more savings. Both active policies finished in office at reputation 100 with three recorded successions. The shared endpoint limits differentiation. All sampled personal policies paid their household bills in full. They all use the regular opening, where the model collects group contributions in aggregate. The player-level means test in [MemberContributions](../../src/Terrace.Simulation/MemberContributions.cs) applies to other openings. This comparison does not establish hardship balance for those openings.

## Cost of the runs

Wall times in seconds include process startup, simulation, checkpoint compression, load and verification. Each pair reports separate runs. Harness concurrency and background work can vary, so these numbers describe the runs and cannot isolate a speedup.

| Policy | Reference seconds | Candidate seconds | Candidate year 50 MiB, 99 / 2026 |
| --- | ---: | ---: | ---: |
| neglect | 7.446 / 7.545 | 4.810 / 4.590 | 1.913 / 1.913 |
| rebuild | 8.150 / 8.209 | 7.106 / 5.848 | 2.883 / 2.884 |
| expansion | 6.493 / 6.683 | 5.970 / 5.843 | 2.460 / 2.460 |
| creative | 7.225 / 7.241 | 6.347 / 6.502 | 2.752 / 2.753 |
| travelclub | 5.972 / 6.242 | 5.448 / 5.850 | 2.097 / 2.096 |
| conservative | 5.892 / 5.925 | 5.116 / 5.136 | 1.971 / 1.971 |
| community | 7.254 / 7.079 | 5.444 / 5.342 | 2.134 / 2.133 |
| passive | 8.188 / 9.355 | 6.989 | 2.384 / 2.386 |
| council | 37.038 / 34.431 | 39.350 / 38.438 | 3.454 / 3.396 |
| household | 20.909 / 24.579 | 23.959 / 24.779 | 3.449 / 3.465 |

The longest recorded candidate process was council at 39.350 s. The largest compressed candidate file was household at 3,633,768 bytes. Group logs include cumulative checkpoint milliseconds. The personal harness supplies only total wall time. The CSV keeps unavailable intermediate timings blank.

## Reproduction

Run the analyzer from a checkout that has both trees produced by [phase71_campaigns.py](../../tools/qa/phase71_campaigns.py). Each input root must contain seed99 and seed2026 with the policy folders and sibling logs and timings. The default selects the final tree when present and requires its complete sibling job log. Use `--after` for intermediate evidence or a separately named candidate without a batch log. Use `--final` with a completed log to label a new comparison as final.

```sh
python3 -B tools/qa/phase71_results.py Local-TERRACE/p71 --csv - |
  cmp - docs/production/PHASE_71_BALANCE.csv

python3 -B tools/qa/phase71_results.py \
  --baseline "$REFERENCE_RUNS" --after "$CANDIDATE_RUNS" --csv "$NEW_RESULTS"
```
