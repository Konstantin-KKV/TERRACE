# V393 · How many applicants can the stand actually host?

In a recurring managed Pilot League season, a trial needs a booked home game attended by this organization after the application. Each game hosts one admission. If an active member missed two paid away allocations for staffing reasons in the last season completed at nomination, that member has to travel on a paid visit after the season before the trial can count. A return may cover several members. A withdrawn plan, an empty bus and an ordinary sold-out trip cannot substitute for either record. The leader can waive the trial at a confidence cost. An eligible sponsor can still recommend the applicant.

The admission minute records the particular home game, attendance, prior season and each named person's two missed lists and subsequent return. Format 251 is conditional. Earlier applications in historical saves remain intact. The original introductory season with no earlier register still permits shared introductory trials. Separate rules for apprentices, pyramid clubs, personal careers and autonomous councils remain.

## Measured effects

[150 checkpoint rows](PHASE_8_TRIAL_HOSTING.csv) compare the same 15 combinations on 83b50821 and 8573083a. Each ran through years 1, 5, 10, 25 and 50 with matching save/reload bytes at every stop. Across seeds 17, 99 and 2026 each set had 594 admissions by trial from 2027 onwards. Previously 16 had no group attendance on the qualifying date. Now all 594 have their own paid home game. Their minutes include 1,944 documented return claims, counting repeat seasons. Mean wait rose from 9.0 to 22.2 days. Three models in the original sample also used a shared opening day. This table excludes those opening trials.

| Policy, seed 99 at year 50 | Active | Exits after breaks | Paid plan costs | Person visits | Cash | Days waiting across recurring trials |
|---|---:|---:|---:|---:|---:|---:|
| Council expansion | 37 | 16 | 137170 | 5796 | 3525 | 1706 |
| Standing coordinator | 47 | 6 | 168220 | 7785 | 6585 | 978 |
| Targeted handovers | 52 | 0 | 172430 | 8154 | 5975 | 866 |
| Controlled | 31 | 0 | 105760 | 5512 | 2870 | 434 |
| Balanced | 28 | 0 | 80690 | 4549 | 4250 | 365 |

The three expansion policies admitted 55 people each including opening and recommendation routes. Compared to the earlier group with 35 active and 18 exits, plain expansion held two additional regulars. Its 125 short lists still cost members. Delegation preserved the largest cash balance. Targeted coverage had the most visits at the highest cost. Balanced retained more cash than plain expansion. The new constraint changes timing and service, with no automatic annual loss or arbitrary roster ceiling. Identical results across some seeds and the value of targeted handovers warrant continued long-horizon tests under P8-120. No global optimum is asserted.

## Checks

Build with dotnet build Terrace.sln. Use tools/qa/phase71_campaigns.py run with the group harness for expansion, decentralized, targeted, controlled and balanced, each of the three seeds, in isolated before and after roots. Run python3 -B tools/qa/phase8_trial_hosting.py BEFORE AFTER NEW_CSV to verify payments, counts, timing, named short lists and return visits against both sets of receipts. The harness independently checks the closing account.

427 simulation tests and 64 targeted persistence tests passed. All three live forks reached the 2040 application with three backed returns by July 24. A waiver on the waiting fork costs leadership confidence. Tests reject a reused home fixture, a downgraded format, a false game, repeated proof and a home attendance presented as an away return.

Eight native Godot runs in studio954 opened the admission register in RU 1280×720 and EN 1920×1080. The unbooked case and pending claims stayed blocked. A paid home fixture admitted only one of two candidates. The 2040 successful fork kept all three names after reload. The long list of individual sponsor controls still needs attention.

The prior recovery at b1ec1660 passed 2,720 tests (427 + 2,293) from the restored Git bundle with verified checksums. Its private universal app passed save and reload twice on Intel. That build predates these rules.
