# Phase 8 · a home and away record for the council

P8-424, P8-779 and P8-783. The [archive return](PHASE_8_ARCHIVE_RETURN.md) control had seven completed paid visits during the last five years of the historian run. Its group faced no new decision in that period. The [specialty tally](../production/PHASE_8_GROUP_SERVICE.md) counted 36 home years and 29 away years, with 15 in common. Across the two ledgers the group had supported its club in 50 different calendar years.

## Evidence and decision

The first attended, paid match in each year supplies one receipt. A mixed record needs 50 such years with neither venue type alone reaching 50. It also needs a supporter who was an adult at the first visit and attended the closing visit, alongside another adult born after the first visit. Only the first paid match of the fiftieth year can open this question. A missing witness, a cancellation or an empty party cannot qualify. Ordinary specialty decisions take precedence. A later single specialty reaching 50 cannot pay out a second time.

The council sees both names and the overlap. It can print a booklet for 45, hand the archive work to the younger attendee if they still meet the ordinary apprenticeship rules, or preserve the record at no cost. The existing 35-day window, capped confidence gain for print, ledger guards and skill checks apply. Delegated councils retain their spending rules and cannot enrol anyone. The private invitation to sign a former pupil's account remains separate.

Format 67 is selected only when the group has a private `ServiceAcrossGenerations` link. It points to the council proof, the opening and closing receipts and the two people. The loader reconstructs the record and checks the original attendance, payment trail, audience and apprentice. Older campaigns with no such link continue to use their specialty evidence and existing formats.

## Matched comparison

The [30-row audit](PHASE_8_MATCH_CHRONICLE.csv) contains seed 99 on three strategies, two arms and checkpoints at years 1, 5, 10, 25 and 50. Each checkpoint passed the harness reload check. Fourteen of 15 pairs have identical SHA-256 values. The one change was the historian at year 50.

| Final five seasons | Paid visits | Group decisions before → after | Cash before → after | Longest quiet span in 50 seasons |
| --- | ---: | ---: | ---: | ---: |
| Historian | 7 | 0 → 1 | 150 → 150 | 18 |
| Press | 0 | 1 → 1 | 50 → 50 | 14 |
| Specialist | 12 | 1 → 1 | 25 → 25 | 14 |

On 10 July 2075 the Railway Terrace Group kept the record. Pavel Morozov appeared on both sheets and Yaroslav Davydov on the later one. The 2071 private request remained unchanged. The two arms have equal cash flows, character and organization state. Additional history changes subsequent generated identifiers. The audit compares transaction fields apart from identifiers. `private_invitations` counts teaching requests in the latest five seasons and `private_returns` counts prior pupil requests to date.

This gives one earned option to a mixed group. The longest quiet spans are unchanged. One seed cannot establish how common the situation is or how much players enjoy it. No annual reminders or retrospective questions are generated.

## Verification

Run the release harness as in the [archive return instructions](PHASE_8_ARCHIVE_RETURN.md) with `TERRACE_QA_REFERRALS=play`, `TERRACE_QA_CONTRIBUTIONS=observe` and `TERRACE_QA_WITNESS=observe` on both arms. Use baseline `4cc0dd7` and this candidate with separate output roots. Run `python3 -B tools/qa/phase8_match_chronicle.py "$BEFORE" "$AFTER"` to emit the CSV.

The solution built with no warnings. All 406 simulation and 598 persistence tests passed. The six cases in `PersonalCareerPersistenceTests.MatchChronicle.cs` include all three resolutions, absent older or younger witnesses, downgraded and altered saves, and a later single specialty crossing the same threshold.

For a pending player vote, use the test's `MixedCampaign()` method in a temporary console project under a fresh `Local-TERRACE` subdirectory. The method simulates 50 annual match purchases, settles earlier questions and recruits a generated supporter before the last match. This example creates an independent slot without changing the shared harness.

```sh
stage=$(mktemp -d "$PWD/Local-TERRACE/chronicle.XXXXXXXX")
cp tools/Terrace.SimulationHarness/Terrace.SimulationHarness.csproj "$stage/Stage.csproj"
{
  printf '%s\n' 'using Terrace.Application;' 'using Terrace.Core;' 'using Terrace.Simulation;' 'using Terrace.Persistence;'
  sed -n '/private static WorldState MixedCampaign/,/^    }$/p' tests/Terrace.Persistence.Tests/PersonalCareerPersistenceTests.MatchChronicle.cs | sed 's/private static/static/'
  printf '%s\n' 'var store = new JsonCampaignStore();' 'store.Save(MixedCampaign(),args[0]);' 'store.Load(args[0]);'
} > "$stage/Program.cs"
dotnet run --project "$stage/Stage.csproj" -- "$stage/slot.json"
```

Godot 4.7.2 Mono ran `tools/qa/phase8_match_chronicle_route.gd` using `TERRACE_QA_CAREER_SLOT` and a fresh `TERRACE_CAPTURE_DIR` per run. Each script uses a new profile and checks the original slot digest. All three passed native save, reload and archive search.

- RU 1280×720 pointer with `--capacity` printed once. Group cash moved from 190 to 145. Captures in `Local-TERRACE/ruChron2`.
- EN 1920×1080 with `--capacity --keyboard --teach` taught Alina Sorokina cultural work and kept 190. Captures in `Local-TERRACE/enChron2`.
- RU 1280×720 with `--keyboard` opened the delegated historian year-50 slot and verified the reserve decision, both dates and witnesses, intact private request and unchanged transactions. Capture in `Local-TERRACE/npcChron2`.
