# Phase 7.2 · Career routes and household decisions

## Why the old paths converged

The [7.1 comparison](PHASE_71_BALANCE.md) had two active policies. At both seeds each ended in office with 100 reputation. Both the home-focused and council strategies inherited the same priorities for promotion and standing for election. Workshop shifts, attended tickets and delegated duties added permanent points repeatedly. The existing standing requirement unlocks organizer candidacy at 15 with separate requirements for work, attendance and education. It does not itself appoint a leader.

## What changes in play

**My story.** A supporter can record a private direction or keep the choice open. The eight subjects use actual visits, banners raised, published issues, pupils, passport entries, delivered transport, the upcoming household bill or a recorded return. The note can change once per date. It occupies no weekly slot, generates no money or credit and uses a private identifier. The history remains available when the focus changes.

**Recognition and authority.** [Recognition](../../src/Terrace.Core/CareerStanding.cs) counts personal home and away visits, dated workshop shifts, signed editions, travel arrangements, motions and teaching. A single day’s workshops count once. Teaching the same person twice in a year earns credit once. Each strand counts up to ten in a calendar year. Previous years carry one half, one quarter and then zero of the original weight. The three-year sum rounds down and caps at 14 per strand. Up to 12 past years of actual work provide lasting recognition. The remaining systems keep their own evidence. The journal distinguishes known incoming trust of at least 30, completed community gatherings, actual council votes, skills and held office. Recognized work can accumulate in several areas at once. A veteran may return to active duties without reclaiming a former position.

**Specialist work.** Three earlier signed issues for a group reduce the next issue from three hours to two. Three earlier transport arrangements on distinct dates for the same group reduce the next booking from two hours to one. Each trip must already have carried passengers. Unused or cancelled arrangements do not create the time saving. Admission, practice, funds and current eligibility still apply. The private endorsement belongs to the individual and group spending stays in the group's ledger.

**Housing.** After the first household bill a supporter can commit for 13 weeks from the following Monday. Sharing a room saves five per week and uses an hour on each working day. Living close to work costs seven extra per week and frees an hour per working day. Staying put requires no action. The term expires automatically. Room costs enter the existing weekly bill. The forecast checks for an earlier trip that a longer commute would disrupt. Weekend care, study blocks and rest remain separate. The household reserve for means-tested dues protects a higher rent. The [save reader](../../src/Terrace.Persistence/JsonCampaignStore.CareerStanding.cs) checks private notes, matching dates and non-overlap before verifying the weekly ledger.

**Old careers.** A slot without the recognition version keeps its saved figure on load. The first advance or new qualifying action recalculates from the existing record. Logged work and office remain. Modern saves check the derived figure and reject a changed reputation. Existing full-length duty receipts remain valid. A shorter duty must be supported by earlier work.


## Measured careers

The isolated control used the simulation, application, persistence and harness projects from `2c74cc6` plus the D changes and four additional CLI names. It excludes concurrent organization experiments. The local root is `Local-TERRACE/p72-career`. Its `series` folder contains 18 full campaigns with five checkpoints each. Another 16 campaigns in `starts` cover years 1, 5 and 10. All 138 compressed slots survived a byte-identical save/load/save check. The audit matched each SHA-256 receipt, recognition sum and personal cash total. The complete rows are in `career-metrics.csv`.

The table uses seed 99 at year 50. Cash is personal. A stamp can come from an organized visit. The trip count in the work column requires a personally arranged plan which actually carried passengers.

| Policy | Recognition | Office | Cash | Family | Health | Stamps | Recorded work |
|---|---:|---|---:|---:|---:|---:|---|
| passive | 0 | None | 274 | 0 | 80 | 75 | No chosen work |
| regular | 25 | None | 410.3 | 67 | 85 | 299 | Match attendance, no office bids |
| household | 29 | None | 890.3 | 52 | 85 | 85 | Manages shifts and family time |
| specialist | 33 | None | 382.3 | 43 | 89 | 292 | 125 trips delivered |
| press | 53 | None | 561.9 | 25 | 84 | 245 | 383 signed issues |
| historian | 25 | None | 414.3 | 60 | 86 | 249 | 51 notes and 3 lessons |
| comeback | 38 | None | 420.8 | 53 | 95 | 259 | 1 voluntary return |
| recovery | 35 | None | 378.2 | 22 | 86 | 173 | 5 short weeks |
| council | 42 | Chair | 449.8 | 42 | 90 | 166 | 130 council votes |

The council path elected Elena in both runs. Seed 2026 finished at 45 recognition, 404.3 savings and 51 family support. The editor reached 53 without standing for election in either run. The specialist earned 122 hours back across successful transport work and the editor saved 380. The veteran returned once after a long break and retained veteran membership. Across 16 active trajectories the minimum, median and maximum recognition were 10 / 16 / 30 at year one, 18 / 27 / 46 at five, 5 / 33.5 / 49 at ten, 25 / 36 / 52 at 25 and 25 / 34 / 53 at 50.

**Sensitivity remains limited.** The eight other paths repeated their final recognition and personal balances across the two long seeds. Across ten seeds each, the placement and recovery paths also repeated their sampled year-ten cash and recognition. The placement reached 376.9 and 49 with no underpaid weeks. The working carer reached 371 and 37 after five short weeks totaling 130. Family support still stood at 12 at year ten. These scripts select regular opportunities in the same club and economy. The outcome supports distinct deliberate strategies. It gives little evidence of seed-driven differentiation within one strategy. Neither the highest score nor the largest balance establishes which path is most satisfying.

## Causal checks

The [personal tests](../../tests/Terrace.Persistence.Tests/CareerStandingTests.cs) hold the opening state fixed. From both the trainee and carer starts two alternative leases produce a two-hour difference on a working day, no difference on Saturday and a 12-unit cash difference after one bill. The original terms return when the lease ends. A reserved rail journey blocks the incompatible move. The checks reject double signing, forged evidence, inflated reputation and early time discounts. Twelve group shifts in one year earn ten points, falling to one point of legacy after inactivity. No office is granted. A separate test loads a prior unversioned figure and recalculates on advance. All 104 career and personal persistence cases passed in the isolated run, including seven new cases.

## Reproduction

Run from the root with a fresh evidence destination. Each path uses a fresh campaign as Elena Sokolova in Railway Terrace Group. The harness samples opportunities every 14 days. The two full-length seeds are 99 and 2026. The shorter tests cover the trainee and carer openings at seeds 1, 7, 17, 41, 123, 302, 999 and 4096. The journalist uses the depot placement and part-time shifts. The carer interrupts paid work for twelve weeks. Comparisons across these paths combine personal circumstances with player decisions.

```bash
dotnet build tools/Terrace.SimulationHarness/Terrace.SimulationHarness.csproj
h=tools/Terrace.SimulationHarness/bin/Debug/net8.0/Terrace.SimulationHarness.dll
python3 -B tools/qa/phase72_career.py Local-TERRACE/career-replay --run "$h" --workers 2 > Local-TERRACE/career-replay.csv
dotnet test tests/Terrace.Persistence.Tests/Terrace.Persistence.Tests.csproj --filter FullyQualifiedName~CareerStandingTests
```

[The audit](../../tools/qa/phase72_career.py) checks checkpoint hashes against the save/reload log and reconciles each personal ledger. Disposable income excludes opening savings and subtracts paid essentials, outside help and personal contributions from earnings. Short weeks and unmet costs are cumulative. Times refer to the full process including saves and reloads. A year is a checkpoint inside its campaign. Re-reading a checkpoint adds no independent start.

## Native journeys

Six integrated windowed runs passed on Intel Mac with Godot 4.7.2 .NET, OpenGL compatibility and the 110-member local library. The evidence folder `Local-TERRACE/p72-career/native-c` contains 22 PNGs and six logs. Russian ran at 1600×900 and English at 1280×720. The scripts use private campaign slots, native controls and dropdown signals, with dummy audio. They give no evidence of OS accessibility automation, audio quality or independent human preference.

| Folder | Action | Observed outcome |
|---|---|---|
| admit-ru | Begin outside the group, apply, progress and travel | Admission, promotion, two protected decisions and two stamps |
| editor-ru, editor-en | Record the archive aim, write an issue, print and reopen the signed work | One new duty, one group payment, two personal hours, no leadership office |
| room-ru, near-en | Record the grounds aim, sign alternative leases from the same 1 July 2027 carer slot and advance | One new lease and one matching record each. The 5 July essentials entries were −30 and −42. Extra help at home is billed separately. |
| mentor-en | Revisit the 24 July 2026 trip five years later and teach Elena about travel | Two hours, one new skill and two memories, still present after reload. A second lesson from that story was unavailable. |

The editor and lease paths verify the source hash after saving and loading each private copy. Separately, the control harness ran `--replay-save` on all twelve 7.1 year-one and year-fifty slots for passive, household and council across the two long seeds. All advanced one day and returned `SAVE REPLAY PASS` in `Local-TERRACE/p72-career/old-replay.log`.

With the simulation outputs above, the local library and Godot .NET installed, use Bash from the root. The editor uses `press-1` and both housing alternatives use the identical `recovery-1`.

```bash
set -eu
dotnet build src/Terrace.Client/Terrace.Client.csproj
export TERRACE_DEV_LIBRARY="$PWD/Local-TERRACE/package/dev-library"
godot="${GODOT_BIN:-/Applications/Godot.app/Contents/MacOS/Godot}"
series="$PWD/Local-TERRACE/career-replay/series/seed99"
out="$(mktemp -d "$PWD/Local-TERRACE/career-native.XXXXXX")"
dotnet tools/Terrace.SimulationHarness/bin/Debug/net8.0/Terrace.SimulationHarness.dll --away-story-slot "$out/away.json"
career_route() {
  local scenario="$1" lang="$2" script="$3" source="$4" res=1280x720
  shift 4
  if [[ "$lang" = ru ]]; then res=1600x900; fi
  export TERRACE_QA_CAREER_SLOT="$source" TERRACE_CAPTURE_DIR="$out/$scenario-$lang"
  mkdir "$TERRACE_CAPTURE_DIR"
  local log="$TERRACE_CAPTURE_DIR/runtime.log"
  "$godot" --path src/Terrace.Client --windowed --max-fps 75 --rendering-method gl_compatibility \
    --resolution "$res" --audio-driver Dummy --script "$PWD/tools/qa/$script.gd" --quit-after 9500 \
    -- "--language=$lang" --qa-draw "$@" > "$log" 2>&1
  grep 'GODOT .* PASS' "$log"
  if grep -E 'ERROR:|Missing interface key|Unhandled exception' "$log"; then return 1; fi
}
career_route editor ru phase72_career_route "$series/press/press-1.json"
career_route editor en phase72_career_route "$series/press/press-1.json"
career_route room ru phase72_career_route "$series/recovery/recovery-1.json" --room
career_route near en phase72_career_route "$series/recovery/recovery-1.json" --near
career_route admit ru phase7_decision_route ""
career_route mentor en veteran_story_route "$out/away.json"
```
