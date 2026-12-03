# TERRACE development state

## Baseline for Directive 2.0

- Project and Git root at intake: `/Users/konstantinkopenkin/Desktop/Terrace`.
- Starting point: `145db1c` on `codex/design-campaign-finish`, with the same commit at the GitHub branch tip. This includes the Phase 5 gate and the subsequent native campaign screen work.
- Working branch: `codex/directive-2-baseline`. Existing local changes to `project.godot` and untracked C# UID files are outside the milestone.
- Environment observed on 3 December 2026: macOS 14.3.1, x86_64, 16 GiB RAM, .NET SDK 8.0.134, Godot 4.7.2 stable Mono, Claude Code 2.1.334. The installed Claude Code session authenticated and accepted the Opus alias. Other models were not needed for this checkpoint.
- Claude Design browser access was unavailable. The computer and browser inventory returned a startup/service error. Local design exploration and Claude Code critique were used. All agent tasks ran with restricted tools and MCP servers disabled per invocation.

The [original specification](../product/MASTER_SPECIFICATION.md) governs product scope. The [existing feature matrix](../product/FEATURE_MATRIX.md) records accepted pilot increments. Read the [traceability matrix](SPEC_TRACEABILITY.md) for what each specification section still needs. Documentary and browser experiments are tracked apart from native visual acceptance.

## Agent protocol

1. Codex records task ID, baseline Git tip, observed defect, acceptance criteria and named file ownership. Protect changes already present in the working tree.
2. Dispatch an English brief through the existing Claude Code subscription. Inspect the returned session status and use the local transcript for review and resumption. A nonzero exit, timeout or approval denial leaves the task open.
3. Review the actual diff. Reproduce relevant behavior from the game or harness and note evidence separately from agent reports.
4. Commit accepted work on an authorized working branch and update this file. Keep decisions requiring external rights clearance or release authorization in their own milestone.

```sh
python3 tools/dispatch_claude.py A-001 /absolute/path/to/english-brief.md
python3 tools/dispatch_claude.py B-001 /absolute/path/to/english-brief.md \
  --allow-file src/Terrace.Application/HeadlessCampaignRun.cs
```

The runner starts in the TERRACE root, uses read-only tools by default, records the session ID/output/exit status in a private temporary directory and accepts a prior session UUID through `--resume`. File-write requests remain subject to the Claude Code approval mechanism. Never commit task logs, credentials, personal information or temporary saves.

## Task queue

| Task | Owner | Acceptance evidence | Next work |
|---|---|---|---|
| A-001 Baseline and independent audit | Codex + Claude Code | Baseline tests, deterministic old CLI modes, native card and flag routes, scoped Opus dispatch and reviewed findings | Re-run from each accepted branch tip |
| A-002 Traceability | Claude Code authors, Codex reviews | Sections 1–143 each appear once with status, evidence and a remaining gap | Verify weak-evidence rows when their milestones become active |
| B-001 Long-horizon diagnostic | Claude Code implements, Codex verifies | 5/10/25/50-year runs across three seeds, reproducible output and legacy parity | Use to expose post-pilot football inactivity, cash growth and pending decision buildup |
| B-002 Next seasons | Codex specifies, Claude Code implements | Two distinct season transitions with preserved standings, deterministic IDs, player calendar and reload parity | Define eligible competition schedules and collision handling before expanding formats |
| B-003 NPC economy and decisions | Codex + Claude Code | Accepted pilot: paid match bookings, bounded pending prompts, ledger reconciliation and reload checks | Extend autonomous decisions beyond attendance and spending |
| B-004 Supporter intake | Claude Code + Codex | Accepted pilot: dated cohorts in the normal career chooser, seed repeatability, reload without duplicates and measured save growth | Give the new supporters routes into groups and connect older members to succession |
| B-005 Group finances and diary growth | Opus implementation, Fable review, Codex integration | Two-division groups pay recurring costs as membership grows. The ledger, attendance and decisions persist. Repeated 50-year runs and bilingual budget checks passed | Tune the expanded economy against different human strategies and larger club populations |
| B-006 Strategy season | Opus diagnostic, Codex verification and tuning | Three player-led approaches plus a control run in both formats, across two seeds and two starting budgets. Trial admission now needs a staffed home match in expanded formats | Test mixed strategies and year-two choices with human playtesters |
| C-001 Membership renewal | Codex + Claude Code | NPC admission and leadership handover are accepted for the pilot. Supporter cohorts have no automatic affiliation | Connect earned mentorship and organizer responsibilities to the generated cohorts |
| C-002 Newcomer career | Claude Code authors, Codex verifies | A generated Red Stars supporter earned the organizer role through the existing career commands and recovered it from a save | Exercise the full player route in the native client |
| C-003 NPC newcomer progression | Codex + Claude Code | A generated NPC built trust at home fixtures, earned admission and took on an organizer role after actual work with a mentor. Native roster and reload passed | Measure long-run treasury and population balance as groups grow |
| D-001 Art direction | Codex + Claude Code critique | Three distinct layouts with the same campaign state and verified prototype interaction | Compare in context with a native character, relationship view and matchday handoff |
| E-001 Production UI route | Codex + Claude Code | Open decision, paid commitment, outcome and archive linked in the native client in English and Russian at both resolutions | Extend the bilingual catalogs and evidence to the other core screens and existing engine records |
| E-002 Archive navigation | Claude Code proposes, Codex implements and verifies | Accepted pilot: year navigation, search over authorized records, and fixture links verified in Godot | Extend the visual system once Claude Design access or a reviewed replacement is available |
| E-003 Relationship Iceberg | Codex + Claude Code | Bilingual controls and tier scale, with a native route through inquiry, independent corroboration, reload and observer switch | Localize remaining source prose and extend the same treatment to council and player tier lists |
| F-001 Campaign entry | Codex + Claude Code | Native EN/RU startup menu. New campaign validates the optional seed, Continue restores the save, and replacing an existing save requires confirmation | Review museum, campaign setup options and the remaining interfaces in section 159 |
| F-002a Museum collection | Codex + Claude Code | The workshop archive opens the exact event collectible in the museum. Its source persists after reload and stays scoped to the owning group | Add exhibitions and extend the collection beyond banners and souvenirs |
| F-002b Museum exhibitions | Opus implementation, Codex integration and QA | The owning group can curate one exhibition with up to four objects. Godot verifies opening, reload, closing, and the archived dates in EN and RU | Extend artifact types and give exhibitions effects beyond the group's history |
| F-003 Workshop localization | Codex + Claude Code | The EN/RU workshop makes and saves a banner which the museum displays with its actual provenance | Localize remaining simulation validation and authored records |
| G Geographic and global expansion | G-001a pilot atlas accepted | Four host cities on a native map, with fixture-calendar and Matchday handoffs verified in both languages | Extend city detail, zoom, layers, competition formats, imports and larger worlds against section 160 |
| G-002a Competition tables | Codex | The calendar can reopen a completed season on its own table. The usual view still shows the just-finished table until the new season starts | Verify the competition picker against a playable two-division campaign |
| G-002b Two-division campaign | Fable review, Opus content, Codex implementation and QA | The optional eight-club campaign schedules both leagues, promotes and relegates clubs from final tables and resumes from a v16 save. EN/RU Godot routes follow a relegated club into the next season | Add distinct groups for new clubs, leagues in more countries and scalable imports |
| G-002c Playable club groups | Opus content, Codex verification | Four selectable groups with 14 named supporters. EN/RU Godot routes book and resolve a new group's away trip after reload | Tune multi-group treasury growth and save size before expanding beyond the regional pilot |
| G-003a Football geography packs | Opus implementation, Codex integration | The playable Foundry clubs and grounds load from a validated v1 pack. Import and reload tests preserve geography and provenance | Build competition and historical content packs on top of the geography format |
| G-004a Supporter exchanges | Opus implementation, Fable review, Codex integration and QA | The optional campaign compares two foreign supporter groups, books the selected fixture, and records actual attendance and costs | Extend the playable network to more countries and competition formats |
| G-004b Veyland League | Opus content, Codex integration and QA | An optional four-club foreign league plays independently beside the two domestic divisions. Its group, booking, table and second season survive reload | Tune the larger world with player-led strategies and repeat the route in the Windows export |
| H-001 Supporter culture expansion | Codex + Claude Code | Autonomous groups can pay for a gathering after the season. Its collectible, provenance and tradition persist. The native archive opens the matching item in both languages | Extend the types of traditions and culture activities in section 161 and revisit the long-run economy |
| I Production readiness | Open | Repeatable .NET, native and 50-year pilot checks, plus a verified Windows x64 export package | Boot and playtest the export on Windows. Complete localization, accessibility, scalable QA, save management and candidate verification under section 162 |
| I-002 Large saves | Codex | Compact streamed v16 JSON. Verified replacement, blocked-write cleanup, legacy Unicode signatures and full campaign reload | Reduce the underlying growth of personal memories and test interrupted saves on Windows |
| I-003a Separate save slots | Opus implementation, Codex integration | Three slots, slot-specific Continue and replacement confirmation, and a confirmed return to the menu. Both native locales passed | Verify real Windows input and save handling |
| I-004 Exported Windows playthrough | Codex export and verification | The packaged Windows executable played a home match, saved, quit, and continued the next season in a separate process, in both languages | Windowed Windows inspection is separate from the automated playthrough |
| J Commercial release preparation | Approval gate for external actions | An unsigned private Windows QA package can be built locally | Track release asset rights, final packaging, store materials and separate owner authorization for consequential external steps under section 163 |

## Verification from the original baseline

- `dotnet test Terrace.sln --no-restore` passed 169 tests on the starting branch.
- The existing month, season and year reports were each run twice and matched. The one-year report recorded 12 fixtures, one completed season and 18 pending player decisions. Subsequent fixtures are absent from the current pilot.
- Godot opened, paid and reloaded the cards route at 1280×720 and flags at 1920×1080 with isolated saves. Both recorded participant outcomes. The card route exposed a 21-unit rail shortfall and flags allowed booking, leaving 59.
- Native visual evidence in this checkpoint is of the existing English client. Direction mockups do not establish native or Russian-localization acceptance.

## Resume

Read the traceability matrix and handoff before changing simulation rules. Preserve the deterministic diagnostic report format unless a recorded measurement requires a new field. Prioritize a verified second-season transition, then measure whether the football-driven mechanics continue into that season. The release step requires separate authorization under the directive.

## Accepted measurement B-001

Commit `6e98e2b` adds deterministic diagnostics at 5, 10, 25 and 50 simulated years with an explicit integer seed. It preserves the original month, year and season output. The suite reached **189 passing tests**. Each of the 12 combinations of horizon and seeds `2026`, `99` and `-7` matched a second run byte for byte. The three seeds produced distinct scorelines for Red Stars v White Borough on 10 July.

| Years | League fixtures resolved | Finished seasons | Cumulative dues | Pending player decisions, seed 2026 |
|---:|---:|---:|---:|---:|
| 5 | 12 | 1 | 2,400 | 66 |
| 10 | 12 | 1 | 4,800 | 126 |
| 25 | 12 | 1 | 12,000 | 306 |
| 50 | 12 | 1 | 24,000 | 607 |

The football calendar ends on 18 September 2026. At 50 years, combined ordinary cash grows from 1,620 to 25,620, current membership remains at four and the save model holds 3,038 history entries. These indicators were the same in all three measured seeds. The default 50-year run took 1.60 seconds wall time and reached 51,830,784 bytes of maximum resident memory under macOS `time -l`. Its deterministic report excludes timing. Save byte size, broader autonomous organization behavior and performance under larger worlds remain unmeasured.

```sh
dotnet run --project tools/Terrace.SimulationHarness -- --years 50 --seed 2026 --metrics
```

## Reproducible native route

Build the client first. Run this from the repository root with the installed Godot .NET binary. Append `-- flags` for the other branch. The script creates an isolated save location, runs the actual actions, reloads the campaign, and follows a saved archive entry to its fixture. For windowed screenshots, set `TERRACE_CAPTURE_DIR` to an existing absolute directory outside the repository, remove `--headless` and select 1280×720 or 1920×1080 with `--resolution`.

```sh
godot --headless --path src/Terrace.Client \
  --script "$PWD/tools/qa/campaign_display_route.gd" --quit-after 950
```

## Accepted continuation B-002

The native game generates the next season of the existing four-club pilot after the final result and retains the completed season. Older completed pilot saves schedule the next available season on their first time advance. The calendar rotates round order, keeps both legs for each pairing, and moves the full schedule off dates already occupied by participating clubs or national friendlies. Fixture IDs depend on the season year and slot, so an unrelated treasury transaction cannot change later football scores. The saved season and fixture representation retains format v16.

- The Godot route completed two seasons, reloaded between them and found 36 unique scheduled fixtures across three seasons. Both 1280×720 and 1920×1080 passed. The finished 2026 table and the 2027 opening were visible together. The display and archive regression ran for flags and cards.
- The full .NET suite passed **205 tests**. The build had zero warnings and errors.
- With `--recurring`, each of the 12 combinations of 5/10/25/50 years and three seeds repeated byte for byte. At 50 years, all three cases had 600 played matches, 50 completed seasons and the next scheduled season. The old month, year and season CLI outputs and the frozen 50-year diagnostic still match B-001.
- The active calendar now exposes additional economic and agenda pressure. The 50-year run has 901 pending player decisions and combined cash of 25,620. B-003 starts by addressing recurring agenda growth, then tests NPC spending against the same diagnostics. Promotion, relegation, cups and broader competition formats are separate work.

```sh
dotnet run --project tools/Terrace.SimulationHarness -- --years 50 --seed 2026 --recurring --metrics
godot --headless --path src/Terrace.Client \
  --script "$PWD/tools/qa/season_continuation_route.gd" --quit-after 950
```

## Accepted agenda, supporter commitments and archive navigation

B-003 adds bounded prompts and NPC bookings to the native pilot and live diagnostics. The monthly dues review and the post-match reflection retain their unresolved records, including imported backlog, until a choice is made. A new copy waits until the group clears that kind of prompt. Other event definitions and the frozen diagnostic retain their behavior.

Autonomous groups evaluate domestic fixtures the day before kickoff, prefer the option that carries the most eligible members and then the lower cost. They spend from ordinary cash, leaving a reserve equal to one month's current dues. A booking uses the existing ledger, history, attendance and passport flow. Match outcomes are still independent of transaction IDs. The selected organization in organization mode keeps control of its own commitments. Outreach, financial planning for the player, and population renewal remain separate tasks.

- Repeated 50-year live reports at seeds 2026 and 99 matched byte for byte. Both still show 600 matches and 50 seasons. New runs finish with 3 pending decisions (previously 901). NPC groups make 146 paid commitments totaling 12,380 units and record 292 attendances. Railway Terrace Group finishes with 240 units instead of 12,620. The unattended player's treasury still grows.
- The frozen month, season, year and 50-year diagnostic remain unchanged. The full suite passes 214 tests, including ledger reconciliation, loading a booked NPC plan without a duplicate charge and preserving unresolved decisions.
- E-002 adds year navigation and text search over observer-visible records in the archive. Verified the absence of a stale fixture link on an empty filter, the link from a filtered payment to its fixture and picking the previous season's record. Native display capture passed at 1280×720 and 1920×1080.
- The browser host for Claude Design again failed at startup. Claude Code prepared the native archive candidate. Codex reviewed the patch, moved year-index rebuilding out of the search path and rendered the result.

Run the repeatable verification with `GODOT_BIN=/absolute/path/to/Godot tools/qa/verify_live_campaign.sh`. It compiles, runs .NET tests, checks three Godot routes, and repeats two 50-year live seeds. Art-direction acceptance and rights remain separate from this check.

## Accepted supporter intake B-004

At the opening of a generated pilot season from 2027, each participant club receives one fictional supporter aged 18. The supporters are available in the ordinary character and career routes with neutral membership. Loading an established save only fills the last eligible started cohort if absent. IDs and arrival records are deterministic and separate from the competition ID namespace. No change to v16 was required.

- Native Godot completed two seasons and reloaded between them at 1280×720 and 1920×1080. The four new supporters appeared in the career picker, and choosing Volga Rovers narrowed it to that club's new supporter. The earlier cohort and season records remained.
- The full suite passes **228 tests**. The clean build had zero warnings and errors.
- At seed 2026 the 50-year live comparison shows 196 arrivals and 207 total characters. The underlying result stayed byte-identical across the performance correction. Calendar checking adds intake only in the opening window or on the initial advance of an older save.
- The 50-year run on this machine fell from about 25.5 seconds to 1.85 seconds after correcting daily rescans. Both serialized saves measured 5,148,956 bytes. The deterministic stdout remains separate from stderr metrics. `--metrics` now writes the temporary v16 snapshot only to measure its size.
- Intake makes people available. NPC admission, leaving active roles, mentorship and succession based on the cohort are still to be designed and verified.

## Accepted NPC admission C-001a

From the first generated season, autonomous groups may nominate a supporter on the day before the opening round. A known tie with a member who can recommend under the group's rules is required. Admission can first occur on the following day and runs through the existing governance decision. Groups controlled by the player keep their decisions. A persisted nomination flag distinguishes NPC and player bids, including player bids from old saves. The v16 reader accepts older snapshots. Ordinary bids omit the new field.

- All **241 tests** passed with zero build warnings or errors. Persistence tests cover a reload between recommendation and admission and a manual same-day nomination that stays pending after changing the selected group and reloading.
- The Godot continuation route passed at 1280×720 and 1920×1080. After the second season, the player can switch to Railway Terrace Group and see the newly admitted member on the Assembly roster. The headless flags and cards routes passed as well.
- Both 50-year live seeds produced two NPC admissions, 196 arrivals and 600 matches. Each repeated report matched byte for byte, and both actual v16 snapshots reloaded successfully at approximately 6.43 MB. Elapsed simulation time was about 1.9 seconds per seed on the baseline machine. The frozen month, season, year and 50-year outputs remained byte-identical.
- The current seeded admissions use existing supporters with known sponsors. Generated newcomers have no automatic entry or invented ties. Mentorship and handing over roles to later cohorts remain open.

## Accepted NPC leadership handover C-001b

The live pilot checks for a prepared successor when a sitting NPC leader reaches the existing age threshold of 65. The normal succession order must put a younger active member or organizer first. A pending leadership process takes precedence. The outgoing leader remains a veteran with their relationships and group memories, while the existing vacancy system fills the office. The group archive records the handover and the Assembly profile shows the date. Earlier saves without a handover field keep their leadership eligibility.

- The clean build had zero warnings or errors and **252 tests** passed. Tests cover a birthday between fixtures, player control, no ready successor, an existing leadership review, historical visibility and the retirement record after reload.
- The native route passed at 1280×720 and 1920×1080 with an isolated save fixture that places Pavel Morozov's 65th birthday at the opening of the second season. Assembly shows Elena Sokolova as leader, Pavel as a veteran and Dmitri Fedorov as an admitted regular member. The unmodified 50-year scenario puts Pavel's handover on 20 February 2060.
- Both 50-year live seeds produced two admissions, one handover and 600 matches. Both repeated reports matched byte for byte and the saved campaigns reloaded at about 6.30 MB. Both runs took about 2.0 seconds on the baseline machine. The frozen month, season, year and 50-year reports are unchanged.
- Starting a personal career as the former leader preserves the veteran role and its date. The Godot route follows Pavel from Assembly to Personal Career, mentors Dmitri, saves the commitment and shows its outcome in the diary. Reasons for disabled actions wrap underneath the buttons. Persistence coverage verifies the commitment after reload and the guard against resuming active duties.
- The scenario demonstrates handover to an existing active member. Long-run advancement from generated newcomer to organizer and broader mentorship remain open.

## Accepted English and Russian matchday route E-001-RU

The interface language can be selected in the campaign header. It is stored as a local preference outside the campaign. Switching languages keeps the current campaign and workspace. The same saved match can be opened in either language.

- The Godot route covers the Group Room, its paid decision, stadium ticket and attendance, travel shortfall or booking, and archive search back to the same fixture. Both scenarios passed in English and Russian. Windowed flags runs were inspected at 1280×720 and 1920×1080. The narrow fixture strip uses short local dates and venue labels.
- The archive renders solo display confirmations from persisted terms and searches both the translated and original text. Existing source descriptions, authored names and records without a structured translation retain their wording. Assembly, career, workshop, diplomacy and other routes require their own localization and layout review.
- The visual treatment follows the supplied reference sheet's two-column Group Room, clear cash and participant comparisons, stadium plan and date-stamped ticket. PT Sans and PT Serif are bundled with OFL notices and were checked with actual Cyrillic text in Godot. This route uses the repository type system. The alternate families in the art pack remain proposals.
- The route glossary uses **штаб** for Group Room, **оформление трибуны** for display, **выезд** for away travel, **кассовая книга** for cashbook and **взнос** for a group's contribution. Dates and amounts follow the interface locale. Positional quantities keep Russian UI labels readable without embedding case endings in generated names.
- The direct Claude app and browser callbacks both failed to start, and the plugin search returned no Claude Design connection. Claude Code implemented the Group Room catalog. Codex integrated the language switch, Matchday and archive, then independently rendered and exercised the route.

## Accepted generated supporter career scenario C-002

An unmodified pilot campaign produced a Red Stars supporter aged 18 on 10 July 2027. The test starts a career as that supporter, builds mutual familiarity over two days, obtains Mikhail Orlov's recommendation and saves the open bid. After reload, the group admits the candidate on 13 July. Two workshop shifts, three logistics lessons and attendance at two home matches unlock the organizer role on 21 August. Attempts to promote earlier are rejected. The role, attendance and decisions survive a second reload.

The full build passed **253 tests**, including the new scenario. The pathway uses existing gameplay commands and the actual generated schedule. Native admission for a generated player career and NPC progression from a generated cohort still need their own end-to-end coverage.

## Accepted native pilot atlas G-001a

World & calendar starts with a geographic view and an inspector for the selected city. The inspector uses the existing venues, clubs, groups and fixture data. It opens Matchday for a fixture that involves the selected group and the calendar entry for other fixtures. Locations outside the map keep their calendar entries. The map uses a reproducible regional crop of Natural Earth land and city points. The existing competition schedule, save format and chronological list are preserved.

- The Godot route checked all four focusable city controls. Kazan selected the Volga Rovers fixture in the calendar. Saint Petersburg opened the White Borough away match on 24 July. Both transitions passed in English and Russian at 1280×720 and 1920×1080 with windowed screenshots.
- The clean build passed 253 tests. The four localized matchday routes, multi-season route, both atlas routes and the deterministic 50-year reruns passed. Regenerating the map data from the checksum-pinned sources produced an identical file.
- The viewport is a regional pilot. Street-level locations, zoom and layers, expanded league schedules and larger-world performance remain open. No transport route is plotted. [Atlas provenance and regeneration](../research/RIGHTS_AND_LICENSING.md)

## Accepted private Windows export I-001

Godot 4.7.2 .NET with the official Windows x64 export templates produced `TERRACE.exe`, `TERRACE.pck` and the self-contained Windows x64 .NET runtime. The export script checks the PE architecture, the resource pack header, the packaged runtime and the project's managed assemblies. A separate Godot process mounted the exported resource pack and found the startup scene, both bundled fonts and both OFL notices.

```sh
GODOT_BIN=/absolute/path/to/Godot tools/qa/export_windows_qa.sh /absolute/path/to/new-output-directory
```

The build was exported and inspected on macOS with the existing local project settings. Actual launch, input, sound and save paths on Windows still require a Windows runtime. The executable is unsigned and intended for private QA. Steamworks, public distribution and commercial sign-off remain open. [Godot export documentation](https://docs.godotengine.org/en/4.7/tutorials/export/exporting_projects.html)

## Accepted NPC newcomer progression C-003

At a paid home fixture, a qualified member who actually attended can meet an unaffiliated supporter from the generated cohorts. A second meeting builds enough trust for the existing recommendation route. Meetings outside the ground never produce passport stamps. Once admitted, the member earns the active role after two recorded matchdays working alongside the sponsor and the organizer role after two further matchdays. The group archive retains the evidence. Only directly involved people receive the meeting and duty memories.

- The native route advanced the pilot, loaded the save, and displayed the earned organizer role in Railway Terrace's member profile. EN and RU passed in the full suite. Windowed evidence was inspected at 1280×720 and 1920×1080.
- The build passed **258 tests** with zero warnings. Both 50-year seeds repeated exactly and their snapshots reloaded. Each recorded 600 matches, 48 NPC admissions of all origins, 187 duties, 93 promotions and four leadership handovers. The frozen diagnostic modes were unchanged.
- The 50-year saves measured about 31.5 MB after limiting personal memories to involved people. Dues income reached 162,830 units under the expanded membership. The previous checkpoint produced 29,830 units. The resulting treasury and population balance remains open.

## Accepted Relationship Iceberg route E-003

The relationship screen now separates the tier and available actions from the public record and the observing group's own evidence. The reasons for a tier are expandable under the waterline. The interface and the three authored pilot claims have Russian text. Other authored and generated evidence remains available in its recorded wording.

The Godot route verifies that an inquiry costs 30 units and the second source costs 20. The unconfirmed claim leaves the seed's tier at C. Corroboration changes it to D. The two sources survive reload. Switching groups hides the first group's claim. The concealed reserve amount remains outside the observer view. Native EN and RU passed at 1280×720 and 1920×1080 with post-corroboration captures inspected.

## Accepted post-season gatherings H-001

After a pilot season, eligible autonomous groups can schedule a gathering from their ordinary treasury. The rules retain one month's dues as a reserve and check roster, venue availability and fixture conflicts. The player's groups retain control of the decision. Payment, outcome, collectible and tradition use the same persistent records as player activities.

- The persistence scenario reloads a paid gathering before the event, then verifies one charge and the saved item and source after completion. The native route switches the observer, reloads the campaign and follows an older event to its exact collectible in English and Russian. The full suite passed 267 tests.
- Two repeated 50-year seeds each completed 47 gatherings and produced 47 collectibles. Gathering costs totaled 2,362.50 units. A tradition began on 20 September 2028. Both runs completed 600 fixtures and reloaded a save of about 32.8 MB. Total dues reached 162,950 units, so long-run treasury balance remains open.

## Accepted native campaign entry F-001

The Godot startup screen offers a new campaign with an optional signed 32-bit seed and a Continue action when a saved campaign exists. It uses PT Serif and PT Sans from the installed game assets. The game receives the language selected at entry. Creating a campaign leaves the previous save intact until the player explicitly confirms replacement.

The native route uses the configured startup scene, rejects an out-of-range seed, saves a campaign with seed −72, resumes the next day and verifies both cancellation and confirmation of replacement. The scenario passed in English at 1280×720 and in Russian at 1920×1080 with windowed captures. The game still uses one save slot. Campaign presets and management of multiple saves remain open.

The local Windows x64 export contains the startup scene and campaign scene. The resource pack check passed on macOS. A Windows playthrough is still pending.

## Accepted museum collection route F-002a

The museum presents an accession register alongside the selected object. Community souvenirs retain their dated events, locations and outcomes. Banner records show the maker, purchase cost, condition and recorded appearances. The display uses the actual lettering and cloth colors from the saved banner. Empty collections tell the player how to earn an entry. Museum navigation draws no campaign identifiers and changes no save schema.

The archive route completed multiple gatherings, opened a specific older souvenir in the museum, reloaded its saved source and verified that switching affiliations hides the previous group's accession. Windowed Godot checks passed in English at 1920×1080 and Russian at 1280×720. The catalog currently covers banners and earned souvenirs. Exhibitions and other artifact types remain open.

## Accepted workshop and seasonal tables F-003 and G-002a

Claude Code Opus translated the designs, banner, and passport controls and fixed labels in the workshop. Codex localized the rehearsal and audio controls. The Godot route creates a paid banner, saves, reloads and inspects the actual museum record. English at 1920×1080 and Russian at 1280×720 passed. Descriptions and validation text originating in simulation history retain their recorded wording.

The calendar now has an EN/RU table for the selected competition and season. It defaults to the current club's competition, using the last completed table while the next season has played no games. The Godot continuation route completed two seasons and reopened the 2026 table by its saved ID. The 267 .NET tests, existing Godot routes, both workshop routes and the repeated 50-year pilot reports passed. The second competition still needs its own playable scenario.

## Accepted two-division campaign G-002b

The start menu offers the original pilot and an eight-club format. The existing seeds, saved canonical pilot and diagnostics retain their original format. An enrolled campaign schedules the Pilot League and Foundry Division together. One club moves each way when the second tier has a sole winner and the upper tier has a sole last-place club. Shared boundary positions keep the clubs in their divisions. Both schedules and the public decision commit together after validation. The next season generates eight new supporters across both divisions. Supporter introductions, admission and post-season gatherings follow the club into its division.

- Fable at max effort reviewed scheduling, save compatibility and the transition policy. Its later coding session timed out before writing. Opus at xhigh authored fictional clubs and venues. Codex implemented the planner, integration and checks.
- Godot verified the default seed's exchange of Red Stars and Drawbridge Mariners, retrieval from the bilingual archive, Continue from the main menu and Red Stars playing in the following lower-tier season. Windowed English at 1920×1080 and Russian at 1280×720 passed.
- Four persistence and scheduling tests check reloading before the final round, intake after the move, shared standings without an exchange, paired rejection and retry after an ID collision, and shared rescheduling after a fixture clash. Format v16 is preserved.
- The two 50-year seeds ran byte-identically on repeat. Each used two competitions, played 1,200 fixtures, completed 100 seasons, evaluated 50 boundaries and added 392 supporters. Both final snapshots reloaded at about 33.5 MB. Promotion and relegation are domestic and the new clubs do not yet have authored supporter groups. The underlying result model and long-run economy still need balance work.

```sh
dotnet run --project tools/Terrace.SimulationHarness -- --years 50 --seed 2026 --two-divisions --metrics
```

## Accepted playable club groups G-002c

The expanded format adds four fictional organizations with distinct governance, budgets, meeting places and 14 named members. The classic campaign and earlier saves retain their own rosters. Both Godot routes switched to Lamplight Corner Society, booked the train for 90 units, loaded the commitment and confirmed supporters attended the away fixture. The full suite passed 272 .NET tests. The 1920×1080 EN and 1280×720 RU workshop and division captures were inspected.

At 50 years, both repeated seeds still play 1,200 fixtures and add 392 generated supporters. The larger organizations brought the save to 154–156 MB and total dues income to 716,010–721,450 units. Most of the growth comes from personal memories (352,758 at seed 2026). This remains a scalability and balance gap.

## Accepted streamed save replacement I-002

The store writes compact JSON in a sibling temporary file and flushes it before replacing the current save. Reading common UTF-8 snapshots no longer uses a complete intermediate text string. Existing v16 snapshots still load, including UTF-8, UTF-16 and UTF-32 files with byte-order marks. An open reader keeps its previous snapshot during replacement. A blocked replacement cleans up its own staging file. The native succession fixture now reads the target date independently of JSON spacing.

The expanded 50-year saves fell from 154–156 MB to 124–125 MB and reloaded on the same path. Both reports match the earlier version byte for byte. The number of stored memories and the economic outcomes are unchanged by this storage change.

The final build passed 279 .NET tests, the full Godot regression and the repeatable pilot diagnostics. The current Windows x64 export passed its resource pack check on macOS. A Windows playthrough is pending.

## Accepted museum exhibitions F-002b

A group can select one to four banners or souvenirs and open one exhibition at a time. Opening and closure are separate internal history records. The register keeps their dates and the original order of objects. Acquisition dates distinguish objects with the same name. The exhibition survives a reload in v16 and stays visible only in its owning group's museum and archive. Opening does not charge the treasury.

The persistence test combines a banner and a souvenir, checks rejected ownership and duplicate selections without drawing identifiers, and reloads the exhibition before and after closure. The Godot route uses two actual event mementos, checks their ordered saved identifiers and follows the completed exhibition into the register after reload.

The .NET suite passed 280 tests. The Godot regression and live pilot diagnostics passed. Windowed exhibition checks passed at 1280×720 in Russian and 1920×1080 in English. Opus implemented the engine at high effort. The independent Fable review timed out and Codex completed the code review and runtime verification.

## Accepted operating ledger and relevant diary entries B-005

The expanded domestic campaign charges group operations monthly from ordinary cash. The first eight paying members fund the group's activities in full. Operating costs use 90% of additional dues. The budget displays the gross dues, expected charge and retained income at today's roster and rates. Group receipts and the ledger keep the amount and date. The campaign charges no debt and spends no restricted money on this rule.

Public scorelines and the dues entries stay in the campaign's shared records. New personal diary entries reflect attendance and involvement. Routine NPC dues reviews and match reflections keep memories for the members affected, the leader if eligible, and an eligible active player career. Player choices keep their existing diary coverage. Older snapshots retain all their prior entries.

- The two 50-year expanded reports repeated byte for byte. Each played 1,200 fixtures, completed 100 seasons and kept over 200 resolved community events. Final ordinary cash was about 38.3–38.6 thousand units, compared with about 468–472.5 thousand before the change.
- Both final snapshots reloaded at 71–72 MB, down from 124–125 MB. At seed 2026 personal diary entries fell from 352,758 to 138,633. Both 50-year classic reports match the earlier reports byte for byte.
- Godot selected a group with an actual recurring expense and verified the bilingual budget and receipt after reload. The full automated build passed 291 tests, including the content import checks below.

## Accepted geography import G-003a

The v1 JSON pack contains countries, cities, venues and clubs with explicit provenance and a source note. Links may refer to another entry in the pack or an existing world entry. Import validates all tables before publication and rejects duplicate identifiers, duplicate properties, unknown fields, missing references and reserved simulation identifiers. Provenance is supplied by the pack author. The importer validates its format and leaves factual verification to the research process.

The bundled Foundry pack now supplies its four clubs and grounds to the live campaign, while existing careers use the records already in their saves. The persistence test imports a fictional country and uses its club's ground for an away fixture before and after reload. A synthetic pack with 24 countries, 768 cities and 3,072 clubs and grounds validated in about 0.20 seconds including CLI startup. This measurement covers import, with larger simulated campaigns still to be verified.

```sh
dotnet run --project tools/Terrace.SimulationHarness -- --validate-content src/Terrace.Application/Content/foundry-2026.json
```

## Accepted supporter exchanges G-004a

Two-division campaigns can visit Northport in Norhaven or Breakwater in the fictional country of Veyland. Each group can arrange one visit and one hosted exchange per fixture calendar year across the two partners. A pending arrangement uses its slot until the fixture is played. Older two-division saves receive the reference geography when opened in Godot, with existing fixtures and ledger entries preserved. The classic campaign retains its original availability rules.

At ordinary rates, visiting Northport starts at 260 units with group travel, compared with 295 for Breakwater. The cheapest travel closes two and four days before kickoff respectively. With actual group attendance the organizer gains 5 or 10 trust toward the partner, subject to the relationship cap. Breakwater can also be hosted for 135 units including the standard preparation, with projected directional trust gains of 7 and 9. Arranging the event and confirming matchday participation remain separate payments.

The bilingual exchange dossier shows the costs against the group's ordinary cash, the date and deadlines, the matchday planning link, and the final receipts. The Godot route `international_exchange_route` verifies choosing Breakwater, booking rail, reloading, and recovering the attendance, trust and payment record. The persistence tests cover the competing choice, the missed booking, the hosted result, and a repeat in a later year.

## Veyland League and matchday handoff G-004b

The Veyland format in New Campaign starts at Breakwater. Stellbridge United, Greyfell Rovers and Oxholme Town join Breakwater Athletic in an independent home-and-away league. Each club starts with a named supporter group. Later seasons bring new supporters in each Veyland club. The two domestic divisions keep their own promotion boundary. Both calendars account for matches involving their clubs, including exchanges. The atlas has a Veyland city directory that opens the local clubs, groups and next match. Fictional cities are listed beside the map without assigning real coordinates.

The Group Room leads with its live choice. Links from the room and the matchday ticket open the specific exchange partner's relationship evidence. The ticket also carries the arrangement payment and the actual date of the travel booking. The existing display route still covers a shortfall and a partial display, and the international route checks the partner handoff before and after the game.

The `veyland_campaign_route` verifies the new format, an actual home match and display, keyboard activation of the startup menu, saving on the first round, Continue, and the first match of the next season. The Windows workflow selects the QA loop in a disposable export configuration and runs its prepare and Continue steps in separate Windows processes. Standard game packages open the usual start menu and leave the external QA script outside the resource pack.

## Season strategy comparison B-006

The diagnostic resets the world for each run, uses the same published campaign commands and compares the same fixture schedule. It runs seeds 2026 and 99 using the default group and the lowest starting treasury in each format. The three approaches prioritize home preparation and hospitality, travel and cross-border links when available, or recruitment and culture. An agenda-only control establishes the other costs. The report reconciles the ledger and records blocked actions and actual attendance. It is an automated playtest of those policies, with human playstyle variation still pending.

The original recruitment route let four North Stand candidates qualify using the same fixture even with no paid booking. In expanded campaigns a home booking with actual attendees now supplies one trial place. The admission record points to that fixture and consumes the place after reloading. Existing recommendation and waiver routes stay available. An old trial admission remains in history, and the existing classic policy is preserved.

In both seeds the North Stand culture run now finishes with five people on the roster and 585 ordinary cash, down from nine and 767 with the previous rule. The home approach ends with 665 and gains seven outgoing trust through its Breakwater exchange. The travel approach ends with 475 and gains ten from its visit. The low-cash Lamplight travel run has to skip one of its three domestic away games after booking its exchange. In Veyland, Breakwater and Brow End each draw nine booked match attendees in the travel and home approaches. The home strategy adds local trust through meetings, while the travel strategy keeps 120 and 70 more ordinary cash respectively. Veyland groups can participate in domestic-arranged exchanges and play a full local season. They have no outbound exchange invitation catalogue of their own yet.

Both 50-year runs in the three-league format played 1,800 matches and completed 150 seasons, with 50 of those in Veyland. Each report matched its repeat byte for byte and the saved world reloaded. These runs advance the autonomous world without issuing player commands. The separate strategy comparison measures player decisions.

```sh
dotnet run --project tools/Terrace.SimulationHarness -- --strategy-season
dotnet run --project tools/Terrace.SimulationHarness -- --strategy-season --veyland
dotnet run --project tools/Terrace.SimulationHarness -- --years 50 --seed 2026 --veyland --metrics
```

## Accepted phase 6 playthrough I-004

The [Windows game QA run](https://github.com/Konstantin-KKV/TERRACE/actions/runs/47220484155) built commit `33137b7` on Windows Server 2022 and ran the exported Windows x64 executable. Each locale used two Windows processes and one isolated campaign. The first process created the Veyland campaign, navigated from Breakwater's city to its home fixture, paid for the display, played the fixture and saved. The second started from the menu, reopened that save, and played into the next season with the display and history preserved. This was a headless runtime test. Keyboard activation and the two desktop resolutions were checked in windowed Godot on macOS.

The local regression run passed 300 .NET tests, 27 Godot routes, both seasonal strategy reports and the reproducible long-horizon checks. The final 50-year Veyland snapshots were 114.7–115.6 MB and reloaded. The ordinary Windows preset stays unsigned. Steam publication is paused.

## Matchday pointer check E-007

`matchday_pointer_route` uses viewport mouse events in the running Godot client. The Group Room payment, the ticket, the fixture picker and the cashbook are exercised through their visible controls. The ticket and detailed booking controls now share one fixture selection. Advancing to a result leaves that result at the top of Matchday, and a played fixture offers no booking for another date. The first-layer home booking carries its date and amount. The archive and cashbook distinguish the payment date from the fixture date.

The route pays 60 for flags and 80 for materials at the 10 July match, plays the fixture and verifies both actual attendees. It checks that advancing one day without a match preserves an explicitly selected later ticket. It then selects 24 July and books the 90-unit train. It checks the two dated plans in an isolated save and reopens the train's paid fixture from the cashbook after loading.

## Veyland exchanges and the opening rounds

The four playable Veyland groups can arrange visits to North Stand Collective in Moscow or Tidegate Rope Crew in Saint Petersburg and invite either group to their own ground. A visit costs 95 to arrange and requires a separate matchday booking at least four days before kickoff. A hosted exchange costs 55 to arrange. Both clubs' fixtures and both groups' scheduled community events constrain the dates. Attendance earns trust, and each group's records show its own payments. Existing campaigns keep their original exchange partners and national fixture rules.

`matchday_pointer_route --low-budget` takes Brow End through the first three league rounds. Its 370-unit treasury can cover the exchange arrangement and rail, while the charter is out of reach. The run lets the booking expire after 12 July, checks that the 16 July exchange closes with no Brow End attendees or fare, and pays 80 for materials for the 24 July home match. Three members attend that match. The Group Room puts the next fixture decision above the expired booking, which stays available for inspection.

`matchday_pointer_route --assembly` negotiates the stand-materials policy. The Relationships screen shows each member's declared position and any known current trust towards the group leader. Another group cannot see that record. The signed decision opens its exact archive entry and creates no ledger payment. The route reopens the decision after loading. Both pointer routes run in English and Russian. On macOS the Russian routes also ran in a 1280 × 720 Godot window with mouse and wheel events.

The [Windows check](https://github.com/Konstantin-KKV/TERRACE/actions/runs/47230775457) verified commit `f726962`. The exported Windows x64 game reopened the saved season in a separate process in both languages. The two Russian pointer routes passed in actual 1280 × 720 Godot windows using ANGLE on the hosted runner. The local suite also passed 305 .NET tests, 33 Godot routes, both strategy reports and the reproducible long-horizon runs.

## Accepted save selection I-003a

The start menu offers three separate saves and remembers the last chosen slot, including after a language change. Slot one opens the existing campaign file. Continue follows the current selection and is unavailable for empty slots. A new game only replaces an occupied slot after confirmation. Campaign navigation returns to the main menu after a separate confirmation about unsaved progress. The two Godot routes kept different seeds and dates in two slots, reloaded one, and explicitly replaced it while preserving the other slot and the empty legacy file.

The inspection covered English at 1920×1080 and Russian at 1280×720. The fresh Windows package passed its resource check on macOS, with a Windows playthrough still pending.
