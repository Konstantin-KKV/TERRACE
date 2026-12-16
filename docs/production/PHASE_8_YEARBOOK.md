# Phase 8 · Evidence for annual honours and reviews

## Access

The **Yearbook / Ежегодник** opens beside the Season book under Cash & archive. In personal mode it opens from the journal. Both use the same public categories. Private membership credits are confined to the active group's book, and the personal financial review belongs to the active character. The pre-existing competition tables and monthly cashbook remain available.

The **calendar year** is the common period across clubs with different competition schedules. A new year closes the previous edition. Current candidates remain nominees. Equal scores share recognition. An empty category produces no laureate. One group can win in several categories or repeat in later editions. A lone country cannot win an international category. No money, authority, affection or extra simulation draws arise from reading the list.

## Evidence model

| Requirement | Implemented path | Limits |
|---|---|---|
| P8-461 | Club city, country and international shortlists. An international category requires eligible entries from at least two countries to confer an award. | City coverage uses the club's registered locality. Broader subnational regions and a separate ceremony are open. |
| P8-462–464 | Public group categories cover coordinated chants, complete displays, successful local projects and best tournament place. Both sides earn joint display credit when they actually participate. Members' categories recognize away attendance, project service, presented designs, restored banners raised again and signed issues with actual readers. | The members' register credits documented contribution. It does not infer a restorer or name athletes who lack individual participation evidence. |
| P8-465 | Each entry links to dated history and a source fixture where available. Prior wins are scoped by category, recipient and edition. A missing, private or incomplete record cannot establish a public nomination. | No parallel mutable awards database. An edition relies on the retained evidence and country registrations. Future historical relocation or renaming requires dated territorial and name sources. |
| P8-466–467 | Personal visits, away matches, participation, publications, duties, commitments with others, financial receipts and a journal highlight. Group review adds admissions, recorded away-related departures, role changes and a linked decision when available. | The departure line covers the named reason only. Relationship commitments count actions, without reconstructing past private feelings. |
| P8-468–470 | Public club, city and country project counts deduplicate shared records. Actual credited outcomes link to the archive or a personal passport stamp. Two years use identical measures and flag partial periods. | Existing stadium and venue artwork illustrates the event. No claim is made that it is a photograph captured during the match. The annual view complements competition seasons with different calendars. |

Rank uses distinct days on which the category was delivered. Sport uses the best recorded place. Club size, money spent, role, number of copies ordered and planned attendance cannot substitute for completed work. Named recipients and eligible organizations must have fictional or simulated provenance. The confidential register counts away travel only from people who actually travelled. Signed print credit needs a settled distribution receipt with a reader. A published report from the individual press desk counts once in the personal year.

`src/Terrace.Application/SupporterYearbook.cs` builds the editions on demand. The current review, comparison and repeat counts share the same index. `src/Terrace.Client/MainScene.Yearbook.cs` uses that view and the existing archive, journal, photographic stock and localization. All receipts, roles and financial transfers come from the campaign. No new save field or format version is required.

## Reproduction

Run these commands after restoring and building the solution, with `GODOT_BIN` pointing to Godot .NET. The runner creates a separate player profile and writes only its own review captures.

```sh
dotnet test tests/Terrace.Persistence.Tests --no-build --filter FullyQualifiedName~Yearbook_
dotnet test Terrace.sln --no-build
export TERRACE_QA_DRAIN_MANAGED_SCENES=1
for lang in en ru
do
  export TERRACE_CAPTURE_DIR="$PWD/Local-TERRACE/yearbook/$lang-1280x720"
  mkdir -p "$TERRACE_CAPTURE_DIR"
  "$GODOT_BIN" --path src/Terrace.Client --windowed --max-fps 75 --rendering-method gl_compatibility \
    --resolution 1280x720 --audio-driver Dummy --script "$PWD/tools/qa/phase8_yearbook_route.gd" \
    --quit-after 2300 -- "--language=$lang" --qa-draw --roll-year
done
```

Look for `GODOT PHASE8 YEARBOOK PASS`. The route checks a quiet opening, a paid plan and chant, the career summary, actual member credits, a public result ID before and after reload, and the archive. With `--roll-year`, 26 weekly advances in personal mode cross New Year. Opening the previous year must show a winner alongside the unfinished current year. Button input runs inside Godot. Candidate, tab and year selectors are set through their controls.

`PersonalCareerPersistenceTests.Yearbook.cs` covers an empty year, a completed song and display, an actual away contingent, restricted records, original source IDs after save/reload and later work, a real article and account boundary, repeat winners in groups of different sizes, delivered fanzines, and a cross-country edition.

## Verification in the isolated implementation tree

The complete solution passed 387 simulation and 420 persistence tests, including five new yearbook scenarios, with zero skipped. The Debug build reported no errors or warnings. Native Godot 4.7.2 .NET on Intel macOS 14.3.1 with the OpenGL compatibility renderer and Radeon Pro 5300 passed the following runs.

| Run | Evidence |
|---|---|
| EN and RU 1280×720 | Eight images each. The 10 July coordinated performance survived reload. In January 2027 the 2026 entry was an award and the partial-year comparison was identified. |
| EN 1920×1080 with keyboard button activation | Seven images through the archive link. |
| RU 2560×1440 without the development kit | Seven images through the archive link. |
| RU 1280×720 press regression | The entire byline, correction, receipt and source route remained playable after both books were added. |

The yearbook route verified source `2f44b7f4-0753-743d-a66a-21062954d32e` and both actual voices. All 30 yearbook PNG dimensions matched the requested sizes. Review images and logs are under `Local-TERRACE/yearbook` outside Git. This sample covers these input and display configurations only.

## P8-336 · Correspondence

The annual personal page now counts posts and responses in their respective calendar years. A dated link returns to the original opinion and its later annotations. A 31 December share that receives a 1 January reply leaves the December figures unchanged. A signed fanzine joins the annual recap only when distribution is evidenced. The most-read issue uses the largest actual readership of a single run, while copies handed out add across all deliveries. The group yearbook never exposes a personal correspondence summary.

Two more tests cover a cross-year response after a save and the distinction between 100 copies printed and a single actual recipient. The full managed run passed 387 simulation and 422 persistence tests. The updated press route also passed RU 1280×720 pointer and EN 1920×1080 keyboard checks. The extra `05-recap.png` image shows the dated link. The route compares its source ID with the actual letter and reopens the original opinion.
