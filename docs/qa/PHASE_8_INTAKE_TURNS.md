# V490 · A place at the welcome table

## What the long saves showed

In the previously reported seed 99 gap, Railway's host paid for the same home dates when North introduced a new guest in 2051–54. The initial booking order repeatedly put North first. A prior deferral and a later competing invitation also mattered. A failing test isolated 7 August 2054, including reload the day before.

After three full years in which a returning sponsor attended the other group's first introductions but their own group started none, let that sponsor go first. Succession, existing meetings, match participation, the one-newcomer limit, eligibility and independent choice still take precedence. No order changes by organization identifier. No new history is shown to another group. This affects an opportunity, never a guaranteed acceptance.

Separate issue found in the same saves. A missing season of community work could force a group back to the same cultural evening even if the prospective pair stayed active. An experiment crediting a single home date broke two existing organic histories. The final rule requires three completed story evenings in four years, the newest last season, one intervening break, both people on two distinct paid domestic home dates during the break and the usual shared later away trip. The regular sponsor must be outside the chair. The learner still has to turn up and complete the new work to acquire the skill. Booking terms, dues and travel reserves apply. Format 303 adds the two gate references only for this branch. Intact older records retain their version.

On seed 73, Lidiya Frolova and Aida Karimova both attended on 24 July and 21 August 2033. Their group held story evenings in 2031, 2032 and 2034. They travelled on 7 August 2035 and scheduled a food drive for 60 on 18 September. The drive was completed on 21 September, crediting a skill. Loading rejects a downgrade, duplicate, reversal, substitution, empty ID or missing reference. The other group cannot read the private proposal. A generic Russian description had concealed the pair in charity searches. The archive now retains their dates and names, and an empty result cannot open the first unrelated record.

## Matched autonomous campaigns

[Forty council rows](PHASE_8_INTAKE_TURNS.csv) for ten seeds on each side. The same Kalinovka observer, unchanged synthetic start, 1, 5, 10, 25 and 50 year reloads. Measure the longest runs of complete seasons without an introduction and without admission separately. A member counted in the older cohort joined before July 2066. Retained includes inactive members. Active requires a staffed project or match in the final five years. Cash figures below sum independent final balances, never transfers between worlds.

| Measure | North before → after | Railway before → after |
| --- | --- | --- |
| Longest wait for a new conversation | 4 → 3 | 5 → 3 |
| Mean longest wait for admission | 4.0 → 3.6 | 5.7 → 5.4 |
| Worst admission gap | 7 → 6 | 8 → 8 |
| Guests / admitted | 356 / 307 → 368 / 303 | 311 / 194 → 295 / 194 |
| Older members retained | 224/247 → 215/238 | 110/140 → 113/145 |
| Completed projects / subset of most common kind | 417 / 322 → 421 / 315 | 350 / 307 → 345 / 303 |
| Staffed matches | 2,803 → 2,797 | 2,423 → 2,436 |
| Closing cash | 30,767.50 → 30,047.50 | 16,025 → 15,980 |

All retained older members had at least one recent receipt by this broad test. All North runs and eight Railway runs completed three project kinds. The other two Railway runs had two kinds. Seed 99 Railway's worst admission gap fell from eight to six, while seed 17 rose from six to seven. The remaining eight-season Railway gap in seed 43 (2055–62) includes ten encounters, three choices for North by actual sponsor attendance, one deferral, six community bookings and two role changes. The recruitment setback is real but those seasons were not empty. Total Railway guest count fell. These results do not imply equal appeal or a universal improvement.

## Strategy replay

[160 checkpoints](PHASE_8_STRATEGY_GRID.csv). Eight strategies for 99 and 2026, plus expansion and delegated coordination for eight additional seeds. Two runs of 32 fifty-year campaigns. Across the ten pairs delegated coordination ended with 47 active members and 7,785 attendances versus 36–37 and 5,793–5,796 for expansion. Delegation retained 6,465–6,585 versus 3,395–3,525 with expansion. It also left fewer travellers out, and delivered 32 handoffs with zero overloads. This is a material advantage against simple expansion. In the two eight-way comparisons targeted travel drew 8,154 and 8,184 attendances but retained only 5,975 and 6,070. Balanced play completed 200 community activities and 25 publications, across eight event types. Creative play produced 50 publications and only 132 attendances. Pure community, conservative and creative policies each had identical headline results across the two seeds. Strategic variety and player enjoyment still deserve observation.

## Reproduction and limits

Both final strategy tables, including all save hashes, compared byte for byte. All 34 shared synthetic files matched between the two final intake exports. The earlier smaller baseline and the extended baseline shared eleven identical slots. The complete comparison CSV includes all ten seeds. Recreate with `TERRACE_QA_VOICE_OUT` set to an empty absolute directory per revision, `dotnet test tests/Terrace.Persistence.Tests --filter FullyQualifiedName~OpenStand_`, and `python3 -B tools/qa/phase8_open_stand.py BEFORE AFTER OUTPUT --extended`. The control used the b77f22a2 simulation with the same ten test inputs. For the strategy grid use `python3 -B tools/qa/phase8_strategy_balance.py HARNESS_DLL NEW_FOLDER --strict`.

Build clean, 433 simulation tests, 25 targeted persistence tests, 29 partly overlapping runner setup tests and 24 Python checks. Six direct new host routes passed in RU and EN. Then 18 fresh native passes including the repeated 2037 first-hand choice. 60 captures, 87 checksum entries verified in native/run-_nyb1e6o. Repeat with `python3 -B tools/qa/phase8_native.py --only hostshift hostgenerations hostfirst hostreturn hostother hostwait hoststand recentrail recentnorth`. Earlier fixtures and a test driver had to be corrected. One test process with a failed script was terminated and aborted on shutdown. No such error in these final routes.
