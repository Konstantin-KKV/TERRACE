# Phase 7.3 · Travel work and personal opportunities

## What caused the split

Two fresh fifty-year controls at `93f1fc3` reproduced the [7.2 comparison](PHASE_72_MEMBERSHIP_REPORT.md) on seed 99. The council retained 26 registrations, recorded 3,393 person-visits and finished with 1,460. The delegated group retained 57, recorded 9,018 and held 6,865. The divergence began after intake outgrew the starter committee.

- Reusing role and ID priority for every trip left the same regulars at the end of the list. A season without a place prompted a concern, a second led to leave, and two unsupported years could lead to resignation. Departure shrank the payer and volunteer pools.
- A single logistics qualification changed *every* helper's capacity from two to eight. One delivered list could also support a return even if other paid seats went unfilled.

The [travel roster](../../src/Terrace.Simulation/SeasonOfficeRota.cs) keeps the chair and responsible coordinator first. A larger contract reserves crew places. Other places rotate by the date of the last paid journey with this group. A cancelled booking cannot move a name. The council can check eight names and each available helper another two. The coordinator takes one extra pair, or two with training. One helper who travelled with the coordinator in the previous year can check an extra pair, up to three helpers with training. Negative trust blocks joint work. Absence, conflicting duty, vacant leadership and late appointments retain their own consequences. A return now requires an ally or actual coverage across at least two away trips. These capacities are pilot assumptions.

## Management comparison

The two expansion policies use identical growth and booking decisions, apart from appointing an eligible coordinator. Controlled growth and a policy protecting the home budget after a defeat provide two smaller comparisons. Each trajectory starts on 1 July 2026. All 120 year 1, 5, 10, 25 and 50 checkpoints across 24 trajectories passed save, load and byte comparison. The independent ledger and passport check reran against all 120 files. Ten paired seeds use 17, 43, 73, 99, 137, 313, 509, 827, 1403 and 2026. The smaller comparisons use 99 and 2026 only.

| Policy | Starts | Registered at 50 | Exits | Paid names unconfirmed | Person-visits | Treasury |
|---|---:|---:|---:|---:|---:|---:|
| Council expansion | 10 | 57 | 0 | 2,048–2,053 | 7,012–7,016 | 6,755–6,965 |
| Delegated expansion | 10 | 57 | 0 | 949–954 | 8,111–8,115 | 6,755–6,965 |
| Controlled growth | 2 | 33 | 0 | 76–80 | 5,499–5,502 | 2,560–2,710 |
| Balanced | 2 | 30–31 | 0 | 74–95 | 4,554–4,578 | 3,780–4,030 |

At seed 99 the two open-expansion policies buy the same transport blocks and finish on 6,865. The staffed group makes 1,101 more person-visits. Control and delegation still differ in workload, attendance and wasted places. Neither full-expansion policy loses a regular to resignation in these ten starts. This reflects the opportunity to travel under rotation and the repeated choice to book transport. It does not establish a universal retention rate. A large group can now buy far more seats than it can staff. This matters when comparing full-party bookings to the small charter and rail alternatives. No fare, wage, collection formula or refund changed.

One useful human test is to offer a mixed roster competing duties and observe whether players can justify the cost of the last few confirmations. The balanced path paused collection 19–20 times and restarted 19 times. Controlled growth paused and restarted five times. Neither open-expansion path paused. Test how predictable these signals feel before tuning them.

### Reproduce the booking

Use a fresh output directory under the project. The scripts require .NET 8 and Python 3.11. The native route reads the seed 99 file and works only on a private copy.

```bash
dotnet build Terrace.sln
h=tools/Terrace.SimulationHarness/bin/Debug/net8.0/Terrace.SimulationHarness.dll
out="$(mktemp -d "$PWD/Local-TERRACE/balance.XXXXXX")"
python3 -B tools/qa/phase73_balance.py "$h" "$out/groups"
dotnet "$h" --office-slot "$out/groups/seed99/decentralized/decentralized-25.json" "$out/mature.json" capacity
```

On 8 July 2051 a 1,000 payment reserved 40 places for 32 candidates. The council and available helpers confirmed 16. The trained coordinator added four, and three recent working partnerships added six. The register shows the officer's photograph, destination, payment, vehicle seats, workload and six unconfirmed names. In the native matchday view the passenger list put 26 aboard. The archive retained both successful coordination and a distinct six-person shortfall. After save and reload the balance was still 2,565. The eight vehicle places beyond demand count separately from the six missing confirmations.

## Personal projects

The old [trigger count](PHASE_72_EVENTS_REPORT.md) measures invitations to the selected organization. Service milestones require control of that group. A stable pair can also run out of new fixture witnesses. A player can have duties, friendships and an active passport despite a quiet council. The new [personal opportunities](../../src/Terrace.Simulation/PersonalContributions.cs) use an independent measure. Reading a page or ignoring an offer consumes no time, history ID or money.

An adult from the latest public intake at the same club can learn a skill they lack. The offering supporter must be older and entitled to participate in the selected group. A documented personal meeting and positive trust from the learner can lead to a request. Without that meeting a home attendance after the learner arrived allows the player to volunteer. The project remains optional. A live candidacy, commitment to another group, lack of trust or lack of time shows an explicit reason. A new intake or expiry closes the opportunity.

| Work | Evidence required | Result |
|---|---|---|
| Travel | Three personal bookings on distinct dates which actually carried passengers. Use a trip from the past year. | Learner gains logistics |
| Press | Three personal editing dates, a signed edition from the past year and the corresponding duty | Learner gains cultural work |
| Archive | A veteran who stepped back from this group, a personal passport note and the matching visit at least five years ago | Learner gains cultural work |

Only one source and one project per learner can be used. The dated source does not become public. A session takes two hours, strengthens both ties, leaves two memories and enters the existing capped recognition calculation. A contact remains searchable in the roster. A nomination still requires the separate introductions, supervised review, qualified recommender, trust, deadline and vote or admission rules. A project can neither grant membership nor pay the individual. Click the diary entry to reopen its original booking, issue or note.

In the specialist save Elena can volunteer to discuss the 4 September 2075 trip to Foundry Park. In the veteran save Roman Gusev, last met on 2 October 2075, asks for help with the 18 September 2070 visit to White Borough Oval. In the editorial fork the source is a signed 27 May 2076 issue. The learner, role, two hours, skill, personal receipt, unchanged transactions, unchanged organizations, exact source and absence of a duplicate opportunity are checked across a native save and reload of the private slot.

### Final five years

The [checkpoint table](PHASE_73_GAMEPLAY_BALANCE.csv) includes 120 management, 90 personal control and 30 personal acceptance rows. All 90 personal controls on seeds 99 and 2026 reproduced the corresponding [7.2 SHA-256](PHASE_72_BALANCE.csv) exactly in the isolated balance worktree. The six acceptance branches share the control policy up to year 45. They are forks, not additional independent starts. Wall time per process ranged from 4.730 to 5.712 seconds for management, 7.508–62.898 seconds for the personal controls and 29.949–64.250 seconds for the acceptance forks. Parallel workload varied. These are replay times, not frame timings.

We sampled available work every 14 days from 1 July 2071 through June 2076. The original selected-group measure still shows 16 quiet trajectories of 18. Two council campaigns received the ten remaining group triggers. The new personal measure found at least one usable request in 12 of 18 campaigns, and at least one usable initiative in 14 of 18. Among the 16 quiet campaigns, ten had a personal request and twelve offered a voluntary project. Both passive controls and both ticket-focused regulars lacked qualifying work. Signed editions let the editors volunteer even without a prior meeting.

Across control trajectories, 84 distinct learner and campaign pairs were eligible. Of these, 68 were observed as requests and 67 as initiatives. These counts overlap when the player gets acquainted after a first opportunity to volunteer. They must not be added together. The period can include the previous intake which is still eligible in early July plus five subsequent intakes. Annual intake timing and the small pilot roster make the opportunity mix predictable. Whether familiar faces create enough surprise needs human playtesting.

In the acceptance fork the first available session competes with the normal primary activity. Employment, lease and family priorities stay in effect. Each fork delivered six sessions across the five years. All 36 projects survived reload. At both seeds these three paths repeated the results below. The numbers describe the cumulative trajectory, including changes in later activity.

| Path | Recognition without → with sessions | Personal cash | Family | Health |
|---|---:|---:|---:|---:|
| Travel specialist | 33 → 36 | 382.3 → 385.8 | 43 → 41 | 89 → 77 |
| Editor | 53 → 55 | 561.9 → 822.9 | 25 → 11 | 84 → 90 |
| Veteran historian | 25 → 28 | 414.3 → 405.8 | 60 → 67 | 86 → 89 |

The editor's 261 difference at seed 99 merits scrutiny. The ledger shows 230 less spent on rail tickets and 75 less on express tickets. Additional household bills of 21, home help of 13 and family activities of 10 offset part of that saving. There was no fee for teaching. Ask testers whether the opportunity cost of missing a trip was clear and whether substituting personal projects felt worthwhile.

### Replay and native checks

```bash
python3 -B tools/qa/phase73_balance.py "$h" "$out/personal" --personal observe
python3 -B tools/qa/phase73_balance.py "$h" "$out/forks" --personal accept
for pair in specialist:Journey historian:Archive press:Edition; do
  role="${pair%:*}"
  topic="${pair#*:}"
  dotnet "$h" --contribution-slot "$out/personal/seed99/$role/$role-50.json" "$out/$role.json" "$topic"
done
dotnet test tests/Terrace.Persistence.Tests --no-build --filter 'FullyQualifiedName~Personal|FullyQualifiedName~Career|FullyQualifiedName~SeasonOffice|FullyQualifiedName~Phase72Economy'
```

The focused checks included 12 office and personal project tests. The broader filtered run passed 136 cases, including those 12. The slot command checks acceptance on a separate branch with a `.accepted` suffix. The plain named files stop before the decision. For native review use the Godot .NET executable and the approved local development library. Run the following in Bash after setting `TERRACE_DEV_LIBRARY` to that directory.

```bash
godot="${GODOT_BIN:-/Applications/Godot.app/Contents/MacOS/Godot}"
for pair in mature:capacity specialist:Journey historian:Archive; do
  export TERRACE_QA_CAREER_SLOT="$out/${pair%:*}.json"
  for lang in ru en; do
    for res in 1280x720 1920x1080 2560x1440; do
      export TERRACE_CAPTURE_DIR="$out/${pair#*:}-$lang-$res"
      mkdir "$TERRACE_CAPTURE_DIR"
      "$godot" --path src/Terrace.Client --windowed --max-fps 75 --rendering-method gl_compatibility \
        --resolution "$res" --audio-driver Dummy --script "$PWD/tools/qa/phase73_balance_route.gd" \
        --quit-after 2300 -- "--language=$lang" --qa-draw "--${pair#*:}" >"$TERRACE_CAPTURE_DIR/runtime.log" 2>&1
      grep 'GODOT BALANCE PASS' "$TERRACE_CAPTURE_DIR/runtime.log"
    done
  done
done
```

The native run used Godot 4.7.2 .NET on Intel macOS with OpenGL compatibility and the 110-member local library. All 18 pointer cases passed with three captures each. A subsequent wording pass distinguished the previous shared match story from today's archive lesson. The keyboard route originally started before the personal diary existed. It now waits for the relevant visible control. With `--keyboard` at 1280×720 the veteran case passed in both languages, the editor in Russian and the route specialist in English. These checks exercise Godot input and private save/load, not OS-level automation, listening quality or human preference. This report covers the isolated balance worktree based on `93f1fc3`. Integrated package and renderer acceptance are reported separately.
