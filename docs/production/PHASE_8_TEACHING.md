# Phase 8 · Personal invitations across 50 seasons

## What went quiet

The [7.2 event census](PHASE_72_EVENTS_REPORT.md) counted the selected organization's triggers. A supporter can still be active while their group's agenda stays quiet. I measured both levels separately on the isolated culture tree at `e4a86ff`, with three real personal-career strategies and seeds 99 and 2026.

- In years 46–50 all six baseline groups had zero new triggers. Their supporters completed 100 group duties and 106 personal commitments. The longest period with no selected-group trigger was 32 July–June years for press and specialist careers and 28 for historians.
- Each editor had six voluntary mentoring opportunities and **zero** direct requests in that window. Both historians still received six direct requests each. Both travel specialists had five each.
- The editor prioritizes issues, paid attendance and work. A home stamp can unlock volunteering. A direct request requires a prior meeting with that specific new supporter. An editor can keep producing relevant work without scheduling introductions.

This addresses a personal-career gap in P8-080, 085, 086, 087, 089, 120, 424 and 430. **The organization-wide trigger drought remains open.** No new organizational trigger or compulsory meeting was introduced.

## Change and safeguards

A local group leader or a mutually trusted active contact can now write a private introduction after the player attends an actual home match. The sender must be an available adult voter, still local and active, with no adverse tie to either party. A colleague with the relevant skill gets priority. The issuing group, recommender, current adult intake, home stamp, learner and qualifying work are retained. The career must already be 730 days old. These waiting periods are pilot tuning decisions.

A signed issue, delivered travel or an eligible veteran's archived stamp supports a specific editing, journey or archive request. Existing contribution rules check experience, skill need, eligibility, participation, trust and time. A prior direct introduction takes priority. The recommender can ask for help without pretending that the mentor already knows the learner. The learner receives neither membership nor a vote.

The journal shows the sender and time commitment. Opening the request reveals the learner and actual work. The player may teach, decline, or let the invitation expire. A two-hour lesson uses the established contribution command and current eligible work on that topic. It leaves one commitment, two personal memories and the actual skill. Passing consumes no hours, relationship or money. The player can still volunteer independently. A later departure, direct contact, expired source or loss of trust can remove the intermediary. A busy day prevents teaching.

The window is 28 days. Another invitation must wait at least 548 days, or 913 days from a refusal. A prior project or learner cannot prompt another letter. Letters and answers use private dated history and deterministic IDs, with no new save version or public random draws. Load checks the real earlier intake, visit, work and links. Current membership and trust are checked when the request is made and answered. The loader avoids reconstructing a former sender's authority from the present roster.

## Matched outcomes

All totals in the first table cover six careers. The first interval is a one-year subset of years 1–5. Other intervals use the five complete July–June years ending at each checkpoint. The observation policy follows the original choices and never answers referrals. The decision policy accepts two feasible requests then passes on the third, repeating that pattern. An accepted lesson replaces that turn's primary choice. Household scheduling and care retain their existing priority.

| Years | Baseline group triggers | Observed requests by issue / journey / archive | Observed total | Decision requests | Taught | Declined |
|---|---:|---:|---:|---:|---:|---:|
| 1 | 24 | 0 / 0 / 0 | 0 | 0 | 0 | 0 |
| 1–5 | 26 | 6 / 4 / 0 | 10 | 10 | 10 | 0 |
| 6–10 | 0 | 6 / 4 / 4 | 14 | 12 | 6 | 6 |
| 21–25 | 0 | 6 / 6 / 6 | 18 | 12 | 6 | 6 |
| 46–50 | 0 | 4 / 4 / 4 | 12 | 12 | 8 | 4 |

| Years 46–50, both seeds | Baseline direct / voluntary | Observed referrals | Decision direct / voluntary | Taught / declined |
|---|---:|---:|---:|---:|
| Press | 0 / 12 | 4 | 0 / 10 | 2 / 2 |
| Specialist | 10 / 10 | 4 | 6 / 10 | 2 / 2 |
| Historian | 12 / 8 | 4 | 8 / 8 | 4 / 0 |

Direct and voluntary counts in this table follow the original tracing window. A guest already eligible on its first sampled day can be counted. A later direct request can involve the same person as an earlier voluntary opportunity. Referrals also draw on those opportunities. **Do not add the columns to estimate unique people.** Choosing lessons changed later introductions. Direct requests fell from 22 to 14 across the six active routes and personal commitments rose from 106 to 114. Travel and archival roles especially need human comparison of those alternatives.

Across all 50 years the observation arm generated 140 offers. The decision arm generated 124, of which 84 were accepted and 40 declined. Each career received letters from two different senders over its lifetime. There were at most two successive July–June years without a letter on these specific active paths. Both ten-year passive controls produced zero. Timing and totals were similar across the two seeds. This remains a small, highly structured pilot sample, with no claim about human enjoyment, the other personal paths, independent play outside a group, or the full integrated branch.

[Checkpoint records and hashes](PHASE_8_TEACHING_WINDOWS.csv) cover 90 slots. [Annual evidence](PHASE_8_TEACHING_ANNUAL.csv) covers all 900 years. The annual direct and voluntary columns use first observation across the whole run. Baseline cells are blank because the original runner only traced those options in the late window. The audit removed just the private letters from the observation snapshots. All 30 paired baseline states then matched completely, including finance, fixtures and random progression.

## Reproduction

Use the release build of `tools/Terrace.SimulationHarness` from the indicated control revision and a separate build containing this block. Supply their DLL paths in `CONTROL` and `CURRENT`. Point `OUT` at a new experiment directory. The horizon runner requires fresh destination subdirectories.

```sh
for phase in baseline observe play
do
  mkdir -p "$OUT/$phase"
  runner="$CURRENT"
  if [ "$phase" = baseline ]; then runner="$CONTROL"; fi
  for route in press historian specialist
  do
    for seed in 99 2026
    do
      base="$OUT/$phase/$route-$seed"
      TERRACE_QA_REFERRALS="$phase" TERRACE_QA_CONTRIBUTIONS=observe \
        dotnet "$runner" --career-horizon 50 "$seed" "$base" "$route" > "$base.log"
    done
  done
done
python3 tools/qa/phase8_referrals.py "$OUT" "$OUT/years.csv" > "$OUT/windows.csv"
```

The runner samples the existing Railway Terrace Group career every 14 days from 1 July 2026. It applies the original planning, housing, employment, travel and bill choices and saves, reloads and compares digests at years 1, 5, 10, 25 and 50. The Python check reads the physical saves, validates their logged hashes, compares the matched controls and reconciles each response with its learner and time. The optional annual CSV path must be unused. With `TERRACE_QA_REFERRALS` unset the original harness action policy is unchanged.

## Native and regression evidence

The Godot 4.7.2 .NET route uses an isolated profile, checks its source digest, opens the named letter from the journal and verifies the answer after a native save and reload. Supply `GODOT_BIN`, use a fresh capture directory and run from the project root.

```sh
export TERRACE_QA_CAREER_SLOT="$OUT/observe/press-99/press-letter-first.json"
export TERRACE_CAPTURE_DIR="$OUT/native/ru-1280"
export TERRACE_QA_DRAIN_MANAGED_SCENES=1
mkdir -p "$TERRACE_CAPTURE_DIR"
"$GODOT_BIN" --path src/Terrace.Client --windowed --max-fps 75 \
  --rendering-method gl_compatibility --resolution 1280x720 --audio-driver Dummy \
  --script "$PWD/tools/qa/phase8_teaching_route.gd" --quit-after 2600 -- --language=ru --qa-draw
```

Four runs passed with three frames each. Russian 1280×720 accepted an editorial lesson on 12 July 2028. English 1920×1080 with `--keyboard --pass` declined the late press request from seed 2026 on 13 July 2072. Russian 1920×1080 with `--without-local-kit` taught from the late seed 99 historian save on 29 July 2071. English 1280×720 used the final client to review a delivered trip from the late seed 99 specialist save on 10 August 2072. Inspected the journal, first request, travel lesson and later archive invitation. These tests exercise native Godot interaction, without independent human review.

The existing `--replay-save` command passed all 90 distinct checkpoint files with the new invitation validator, including 30 before the change. It loads the slot, saves and reloads a compressed copy, then compares the next simulated day across both histories. These are additional compatibility checks on the same careers.

The serial managed suite passed 387 simulation and 442 persistence cases. Six referral cases cover both answers, speaker availability, negative trust, direct contact, proof strength, spent hours, expiry, corruption and reload. The production guard also checks the sender's age at issue. That defensive check was added after the matched runs. Every measured sender was already an adult. The controls were captured before any gameplay changes in this block. Exact hashes apply to this isolated implementation tree.
