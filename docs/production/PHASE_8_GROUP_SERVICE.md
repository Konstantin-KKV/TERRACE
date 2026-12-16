# Phase 8 · When the group has a history of its own

## Why mature careers went quiet

The [personal teaching trials](PHASE_8_TEACHING.md) produced new individual choices, yet all six selected groups recorded zero organization events in years 46–50. The service milestone detector was restricted twice. At a match it only inspected the selected group, then required direct council control. A personal career delegates routine governance to NPCs. Even a group with half a century of paid journeys could never consider a commemorative issue.

Ordinary dues reviews and first-witness conversations already retire when the evidence runs out. Those limits stay in place. The patch also keeps personal letters, apprenticeships, council decisions and ordinary activities separate.

## Decision and consequences

- The existing service rules count 10, 25, 40 or 50 distinct calendar years in one activity. Annual evidence comes from paid trips with attendance, completed community gatherings or paid fanzine issues. The leading specialty earns each threshold once. The date range records actual work and makes no assumption about the group's founding date.
- Each newly settled qualifying visit now reaches its own council. Live autonomous review requires an eligible sitting NPC leader who has not stepped back. Vacancies, leadership proceedings, unresolved internal disputes, dissolution, a player leader and a branch affiliated to the selected parent prevent delegation. An unanswered player offer stays under its original expiry rules, even across a control change. Loading a past threshold creates nothing.
- On the new receipt only, the council considers the existing 45-unit booklet against ordinary cash, one month's dues, outstanding rent and dated debts through the decision window, pledged travel and the existing financially pressured leader's private commitments. A feasible experienced host and newcomer proposal takes priority. The normal season planner still decides whether that event can actually go ahead.
- A print uses the original ledger charge, receipt and capped confidence effect. Keeping the record spends nothing and grants no benefit. The council cannot consent to a personal apprenticeship. Existing player-controlled choices remain available.
- Source records, votes and receipts stay private to their group. The English and Russian archive displays the dates of the first and qualifying documents and the settled choice. The original wording remains available. No save format, event definition or history migration changed.

This contributes to P8-076, P8-429, P8-446–448 and P8-457–460. Founding anniversaries, other exhibition formats, hundred-year coverage and a complete chronology for every entity remain outside this check.

## Matched trials

The control is the saved decision arm of the teaching trial at `730c562` on this worktree. The candidate uses the same three strategies, seeds 99 and 2026, Elena Sokolova and Railway Terrace Group. Both follow real 14-day career planning, request responses, household obligations and group work. Each state was saved and verified by a reload at years 1, 5, 10, 25 and 50. All 12 year-one and year-five control/candidate pairs were byte-identical. The [60 slot hashes and counts](PHASE_8_GROUP_SERVICE.csv) also record the longest sequence of completed July–June years without a selected-group trigger at each checkpoint.

| July–June years | Selected group events before → after | Peer events before → after | Private teaching invitations before → after | Selected booklets paid / kept in archive |
|---|---:|---:|---:|---:|
| 1 | 24 → 24 | 24 → 24 | 0 → 0 | 0 / 0 |
| 1–5 | 26 → 26 | 72 → 72 | 10 → 10 | 0 / 0 |
| 6–10 | 0 → 4 | 69 → 75 | 12 → 12 | 0 / 4 |
| 21–25 | 0 → 4 | 69 → 75 | 12 → 12 | 0 / 4 |
| 46–50 | 0 → 4 | 72 → 78 | 12 → 12 | 2 / 2 |

Rows count triggers across six campaigns within each window. The final window runs from 1 July 2071 up to 1 July 2076 exclusive. Both arms still had eight accepted and four declined teaching requests there. The 44 distinct service decisions across complete candidate lifetimes produced 26 paid issues (1,170 ordinary cash) and 18 decisions to preserve the original records alone. Receipts and ledger entries reconciled one to one. No NPC apprenticeship was granted.

| Personal strategy | Longest uninterrupted quiet spell before → after | Years 46–50 in the selected council, per seed | Closing group cash before → after |
|---|---:|---|---:|
| Editor | 32 → 14 | Recorded 50 years of print, retained cash | 50 → 50 |
| Travel specialist | 32 → 14 | Paid for issue 50 after a real away visit | 70 → 25 |
| Historian | 28 → 18 | No new service decision | 150 → 150 |

The two historian careers had 36 distinct home years and 29 away years, spread across different activities. Both earned earlier home records at 10 and 25. Neither reached 40. Quiet periods of 14–18 years still deserve further work on independent everyday needs. These observations cover a small pilot with two groups. They cannot establish engagement or balance for every role, region or century.

## Regression and native checks

The first full run exposed a real conflict. Spending 45 in July left too little for a promised autumn co-hosting opportunity in two travel mandate scenarios. The council now checks the existing joint proposal before spending. Both the charity and tournament paths passed unchanged thereafter, alongside targeted reserve, role switch, career leader, paid receipt and expiry coverage in `GroupServiceTests`.

The final serial solution run passed 387 simulation and 447 persistence tests. The client built with zero warnings and errors. Godot 4.7.2 .NET with compatibility rendering and dummy audio opened isolated year-50 slots, navigated to the group archive, searched the translated records, checked the first and qualifying dates, saved, reloaded and compared transactions and triggers. The routes verify the source digest and never operate on a live profile.

- Russian 1280×720, specialist 99, paid 45 on 10 July 2075. The dated sequence starts on 24 July 2026.
- English 1440×900, press 2026, no extra charge on 9 January 2075. The dated sequence starts on 12 August 2026.

## Reproduction

Set CONTROL and CURRENT to the two Release builds of Terrace.SimulationHarness.dll. Use a fresh OUT directory. The CSV audit requires ordinary Python assertions.

```sh
for arm in before after
do
  mkdir -p "$OUT/$arm"
  runner="$CURRENT"
  if [ "$arm" = before ]; then runner="$CONTROL"; fi
  for route in press historian specialist
  do
    for seed in 99 2026
    do
      base="$OUT/$arm/$route-$seed"
      TERRACE_QA_REFERRALS=play TERRACE_QA_CONTRIBUTIONS=observe \
        dotnet "$runner" --career-horizon 50 "$seed" "$base" "$route" > "$base.log"
    done
  done
done
python3 tools/qa/phase8_service_audit.py "$OUT/before" "$OUT/after" > "$OUT/service.csv"
dotnet test Terrace.sln --no-restore -m:1
dotnet build src/Terrace.Client --no-restore -m:1
for path in specialist-99 press-2026
do
  route=${path%-*}
  lang=ru
  size=1280x720
  if [ "$route" = press ]; then lang=en; size=1440x900; fi
  mkdir -p "$OUT/native/$path"
  TERRACE_QA_CAREER_SLOT="$OUT/after/$path/$route-50.json" \
    TERRACE_CAPTURE_DIR="$OUT/native/$path" TERRACE_QA_DRAIN_MANAGED_SCENES=1 \
    "$GODOT_BIN" --path src/Terrace.Client --windowed --max-fps 75 \
    --rendering-method gl_compatibility --resolution "$size" --audio-driver Dummy \
    --script "$PWD/tools/qa/phase8_service_route.gd" --quit-after 2600 -- --language="$lang" --qa-draw
done
```
