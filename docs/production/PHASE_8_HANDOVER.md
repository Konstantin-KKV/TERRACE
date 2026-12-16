# Phase 8 · A guest learns the work of an ageing stand

This pass advances P8-044, 115, 120, 424, 427 and 430. It creates a possible first step toward P8-095, 096 and 429. Holding office still needs the ordinary membership, standing and leadership decisions. Retirement, other traditions and the wider opportunity drought remain open.

## Why this offer appears

In the [retention cohort](PHASE_8_RETENTION.md) the two founders could still be the entire working group after fifty seasons. An anniversary lets them pass on a skill to a younger member. These particular groups had nobody to teach.

A player council can now offer a single post-event lesson once an active elder at the existing retirement threshold of 65 has practiced the same skill before the guest was born and participated again today. Both receipts must show a paid, attended home action or both must show a completed paid culture gathering. The elder must have the corresponding cultural or community skill. The group must lack any current member aged 35 or younger. The learner is an actual unaffiliated arrival aged 18–21 with the same club, a public intake record and no such skill. A stepped-back participant, the personal protagonist, a negative tie in either direction, a leadership question or an open policy dispute can rule out the lesson.

- The existing agenda gives 35 days to keep the notes private, teach independently or teach and consider recruitment. The two teaching choices confer the skill and the ordinary directional relationship effects of a meeting. The two people remember the decision. There is no charge for a second seat and no invented attendance, ticket or passport stamp.
- Only a request for follow-up can open another vote. The same mentor must participate again in the same kind of paid activity in the calendar year following the lesson. The archive shows the year and work required. No qualifying review by the following January closes the request permanently. The skill remains with the guest. Another organisation can recruit the guest first. An expired or declined invitation never reopens.
- The second vote can leave the learner independent or open a genuine candidacy and record a second meeting. The council selects that person's application directly. Vouching still requires a willing eligible member. A trial requires a subsequent attended home booking, with one trial per match. A bare club score no longer qualifies a learner in this path. Ordinary pilot applications retain their earlier rules. Admission and leadership are separate commands. An explicit waiver retains the ordinary cost.
- Format 73 is used only with a handover decision in this branch. Existing event, relationship, application, work and private record types carry the state. Loading checks the published options, real work, named pair, arrival, source and outcome links, private visibility, deadlines, lapses, skill, membership bid and the basis of any admission. A stale invitation remains dismissible if another decision changed availability.

The single offer per council, the learner age bands and the use of calendar years are reversible pilot rules. The two types of work are the only supported activities. An automatic election is never part of this route.

## Matched pilot

The frozen baseline was `27671e6`. The two seeds were 99 and 2026. Each row occurred in both seeds. Each policy ran 50 years through the same five save checkpoints on both builds. The existing policy runner picks the first available ordinary event answer. These three specialist policies never run active recruitment commands themselves.

| Council policy | Active seasons without a trigger before → after | Triggers in seasons 41–50 | Triggers in seasons 46–50 | Longest quiet run | Final cash | Actual visits |
|---|---|---|---|---|---|---|
| Creative | 44 → 42 | 1 → 4 | 1 → 1 | 14 → 14 | 220 | 132 |
| Community | 44 → 43 | 1 → 4 | 1 → 1 | 14 → 14 | 330 | 0 |
| Conservative | 44 → 41 | 1 → 4 | 1 → 1 | 14 → 14 | 360 | 100 |
| Expansion control | 1 → 1 | 34 → 34 | 16 → 16 | 1 → 1 | 3335 | 5642 |

All 80 save digests and the terminal reloads were checked. All pre-year-50 checkpoints and both terminal expansion saves matched the original bytes. The six other campaigns received two new decisions and one already existing dues review following an application. Their totals rose from 9 to 12 triggers and 4 to 6 distinct definitions. The culture decisions occurred on 2066-10-03 and 2067-03-03, both in the same July–June season. The two home-support routes opened on 2067-07-24 and 2068-07-10. A candidature explains the change from two to three registered people. These policies still had zero admissions. Visits, final cash, 50 creative issues and 200 culture events were preserved.

**Limit.** The new decisions reduce quiet seasons late in these careers. The last five seasons and longest middle gap are unchanged. Identical counts across two seeds, an unanswered application and a narrow activity set leave considerable uncertainty about career variety. Event counts cannot establish enjoyment.

## Verification

The local solution built with zero warnings and errors. The focused run passed 126 simulation and 89 persistence tests, including 11 handover cases. It covered both paid routes, the ages and same-person follow-up, competition from another group, cross-council access, stale choices, duplicate presses, private records, dates, missing or tampered evidence, trial admission, malformed terms, format downgrade and expired votes.

Run the first two commands on the frozen baseline and on the changed build, with separate new output directories. Existing baseline evidence can be reused. Run the comparison in the changed build.

```bash
dotnet build Terrace.sln
python3 -B tools/qa/phase71_campaigns.py tools/Terrace.SimulationHarness/bin/Debug/net8.0/Terrace.SimulationHarness.dll "$cohort" --jobs 2 --policies creative community conservative expansion
python3 -B tools/qa/phase8_handover_check.py "$before" "$after"
mkdir "$slot_dir"
TERRACE_QA_HANDOVER_OUT="$slot_dir" dotnet test tests/Terrace.Persistence.Tests --no-build --filter FullyQualifiedName~StandHandover
```

The optional slot directory must be absolute and empty. The fixture uses the ordinary live pilot with paid activity in 2026, 2048, 2061, 2067 and 2068. It exports home-lesson, home-review, gathering-lesson and gathering-review JSON files. A separate seed 99 test delaying the fourth home action to 2072 saw another council admit the incoming supporter before the next meeting. The original council's review lapsed without issuing another application.

Native Godot 4.7.2 Mono used the 110-member local development catalogue and separate throwaway profiles. Each session checks the source digest, uses real controls, saves, reloads, then searches the private archive. Run the following in a fresh capture directory with the designated development library available.

```bash
TERRACE_QA_CAREER_SLOT="$slot_dir/home-review.json" TERRACE_CAPTURE_DIR="$captures" TERRACE_QA_DRAIN_MANAGED_SCENES=1 \
  "$GODOT_BIN" --path src/Terrace.Client --windowed --max-fps 75 --resolution 1280x720 --rendering-method gl_compatibility \
  --audio-driver Dummy --quit-after 9500 --script "$PWD/tools/qa/phase8_handover_route.gd" -- \
  --language=ru --qa-draw --window-size=1280x720 --capacity --keyboard --admit
```

Russian keyboard at 1280×720 and English pointer at 1920×1080 passed the lesson and the explicit application, mentor endorsement and admission. Separate English pointer at 1280×720 and Russian keyboard at 1920×1080 passed leaving the applicant independent and declining the lesson respectively. Use `--decline` instead of `--admit` for those cases. The native run surfaced untranslated statements about the candidate and incomplete trial eligibility, corrected in this block. The shared generated portrait index still needs a visual identity review. No portrait assignment was changed here.

## Candidate identity and focus follow-up

Inspection of the supplied development contact sheet selected `register-v15.png`, zero-based cell 28, for the four-club pilot's seed 99, 2067 intake, slot 1. The original supporter ID, simulated source, pilot-only schedule and founding club in that intake must agree. Changing the display name or selected organisation does not change the file. The same cell belongs to a different retake in the independent 2026 cast and is free in the 99 cast. Prior assignments and all save data remain unchanged. The production library and the wider generated cast still need their own reviews.

The earlier screenshot helper scrolled the list to the top of the page, hiding part of the portrait positioned above its first row. Capturing the unmodified viewport revealed that the default focus could instead leave the admission controls below the fold. The admission section now scrolls into view after layout. Taller applications prioritise the selected entry and portrait. The native route captures the real focus position without helper scrolling. Add `--retake` to a review run with the development portraits to check the selected texture, cell and on-screen bounds. Tested with the home review in Russian at 1280×720 by keyboard and the gathering review in English at 1920×1080 by pointer. Both proceeded through explicit endorsement, admission, save, reload and archive lookup.

## Integrated 50th season

Three native runs passed in the shared client with the lesson, independent choice and endorsed admission. Two earlier assertions expected the pre-apprenticeship version even in campaigns where a real teaching event had arisen. There are now two explicit schedules. A front-loaded run with all home dates before 2051 still writes below 67 without a new generation and exactly 67 with the private chronicle. The late-home run writes 73 and validates the presence or absence of that separate chronicle independently. Cross-version substitutions and corrupt sources are rejected in both schedules. The complete integration suite passed 412 simulation and 744 persistence cases.
