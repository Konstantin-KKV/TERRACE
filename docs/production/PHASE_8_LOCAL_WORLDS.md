# Local worlds · editor and save contract

The first local editor in c812086 uses the pilot's football importer, seasonal scheduler, supporter groups, matchday, personal career, market and save store. Start at **World editor** or **Редактор мира**. The project is local fictional data. A local campaign does not establish a normal balance score.

## Use

Choose one of two independent four-club leagues. Club selection is also the starting group. Edit the country, league, city, home ground, club, group, organizer and artist. The council rule, group funds and price level are actual game inputs. At 115%, the standard collective away train in the tested region cost 103.50 against 90 at baseline. The opening quote for the coach was 322. The pilot continues its own season alongside the two leagues.

Use Preview for the first opponent, date and cash. Save a copy before exiting the start scene. Back retains the current editor fields in the same start scene, including incomplete numeric input. Return after choosing a free campaign slot. An occupied slot cannot be launched from the editor. Opening another file over edits requires a second press. Export always creates a new file. Starting or loading an ordinary campaign ends the in-memory draft. Store an export first.

Under Godot's user data folder place JSON copies in `worlds/`. The menu lists the 100 most recently changed JSON files. Select one and open it to validate the draft and construct a separate candidate world. A failed parse or invalid country does not replace the previous draft. The local project never resolves external modules or scripts. A save embeds a frozen copy of its own opening register. It does not read later package revisions.

## Version 1

Use **Save a copy** on the supplied fictional example to obtain a complete valid template. UTF-8 JSON, 64 KiB maximum, no comments, duplicate or unrecognized keys. Field names are case-sensitive. The first version has no earlier world-editor schema. An old geography-only pack cannot establish a full league or founding roster. Existing geography imports remain independent.

| Field | Contract |
|---|---|
| Version, Parent, Rights | 1, `pilot-2026`, `fictional-local` |
| StartCountry, StartEnd | Reference a declared Number at both levels |
| Countries | One or two. Each Number is unique from 9001 through 9099. Names and League are fictional. Rounds must be six, CostPercent 75 to 150 |
| Ends | Four per country, Number 1 through 4, each once. Order establishes the opening draw |
| City, Ground, Club, Group, Founder, Partner | Unique within category, single-line names of up to 36 UTF-16 code units. Use fictional names and avoid the pilot's places. Founder is the organizer and Partner supplies cultural work |
| Treasury, Governance | Whole amount 0 through 5,000. Governance uses 0 for single leader, 1 for collective council, 2 for democratic vote |

Season and fixture IDs use the existing numeric league namespace. Country, competition, ground, club, group and character IDs use the versioned country number, object kind and stable end number. Renaming a draft keeps that identity. A local number identifies the same league across revisions. The editor refuses to merge two instances of that number or import a league into a running campaign.

Opening data uses save v68. A missing country entry must fail even if all its old seasons and clubs are still present. The load checks registrations, ground links and actual club rosters. Editable names are not used to reconstruct these IDs. New entrants belong to each club and use the fictional cohort as a name source. The directory uses dated fixtures and ground information. No fictional latitude or longitude is projected onto the real map.

## Version 1 tests

Run `dotnet test tests/Terrace.Persistence.Tests --filter FullyQualifiedName~SandboxTests`. The two independent openings use seeds 99 and 2026. Each test advances through December 2028 and reloads at each year, both plain and compressed. Both local schedules complete three seasons and prepare the fourth. Beginning in 2027, each of the eight clubs receives one new supporter per opening with a corresponding historical event. The previous ordinary save stays byte-identical. Negative cases cover an incomplete register, field omissions, mismatched versions, duplicate IDs, out-of-range money or costs, an unavailable parent and an invalid schedule.

Run the native `phase8_sandbox_route.gd` with a private capture path in RU 1280×720 and EN 1920×1080. The route edits both countries, checks a rejected rate, goes back, reopens, exports, protects a draft, imports, launches, saves, tests an occupied slot, reloads, advances and visits the opponent. Early integration showed pilot geography for a custom start and emitted an empty circuit field on old saves. Both have dedicated regression checks. The version 1 schema has no independent rules or publication settings.

## Version 2 and local league copies

Open [a two-league v1 draft](../examples/local-worlds/opening-v1.json) in the editor. Use **Save a copy** to convert it. **Copy league** writes just the selected country, its four teams and the selected opening seat. Both commands validate before creating a new file. The editor uses a fresh filename and refuses to overwrite an existing one. Older campaign saves load their original founding data without a migration step. World project versions are separate from save format numbers.

Each v2 country has a required Register object. The v1 reader rejects a non-null register. The editor creates the following fields from the original draft.

| Field | Contract |
|---|---|
| Namespace | Exact value `terrace.local/1/<Number>` with the decimal country number |
| Version | Integer 1 for the league register |
| Requires | Exact parent key `pilot-2026` |
| Competition | The GUID computed by `SandboxCountry.Key("competition")` for this number. Use Copy league to generate it |
| FoundingTitle | First registered league name, retained through renames and assembly. Same length and character limits as the display name |

### Combine two packs

1. Put [Aldern](../examples/local-worlds/aldern-v2.json) and [Soltria](../examples/local-worlds/soltria-v2.json) under `user://worlds`. Select Aldern and use **Open file**. The first team selection controls the opening seat.
2. Select Soltria in the file list and use **Add league**. This changes the editor draft only. Check both countries. Save a new copy to keep the assembly.
3. Preview, start in a free slot, play and save. No source JSON files are required for later play. A campaign carries its own opening register and subsequent match and organization history. This tool composes founding data only. It never imports played seasons or rewrites any save.

### Errors

A collision means both inputs claim the same country number. Use a distinct authored league. The editor never renumbers an incoming league. **One league** means the incoming file must first be split with Copy league. A full two-league world cannot accept a third. An invalid namespace, version, dependency or competition fails register validation. Unknown fields, duplicate keys and content over 64 KiB fail before application. There are no external scripts, content paths or network calls.

Use `dotnet test tests/Terrace.Persistence.Tests --filter FullyQualifiedName~Sandbox`. The two assembly cases exercise migration and unchanged source bytes, identical identifiers and opening fixtures, lost references, invalid names, a duplicate import and a three-season round trip.

### Optional local publication

One country can have one fictional newspaper. Its optional v2 field `Publication` has the shape `{"English":"North Lock Bulletin","Russian":"Вестник шлюза","EditorEnd":1}`. The titles use the league name limits and must each be unique in their language. The editor number refers to the founding artist of the numbered club. Leave all three form fields blank to omit the publication.

The fixed publication ID comes from the country's local key for `publication`. Names can be edited without changing that key. The editorial choice determines which club's result leads each issue. Open the newspaper from the records desk for a group in the league. Choose an earlier issue to read both scores or open their dated fixture reports. A round missing a public record cannot publish. The issue index is reconstructed from the registered competition and its own dated results.

### Campaign rules

All three selectors in the top row apply to this sandbox, including the pilot league in the same save. The price field below remains per country and changes actual travel and material costs. These settings are fixed at launch. When adding a league the host retains its own rules.

The optional top-level v2 object `Rules` defaults to `{"Version":1,"GatheringInterval":1,"AnnualIntake":true,"AutomaticMatchdays":true}`. Each field is required when the object is present.

- GatheringInterval accepts 1, 2 or 3. Other groups can schedule a season-end community gathering every year, every second year or every third year from the opening year 2026. A permitted year still requires suitable staff, dates and money. Previously paid plans settle on the agreed day.
- With AnnualIntake disabled the existing population continues to play and change roles, without a new intake of adults at the opening of each league season.
- With AutomaticMatchdays disabled other groups no longer initiate their routine domestic match bookings. Player bookings and the match calendar continue. No action gives the simulator control of player funds.
- Projects without explicit rules retain the original behavior. A missing boolean, unknown rule version or invalid interval rejects the draft.

For the comparison tests use `dotnet test tests/Terrace.Persistence.Tests --filter FullyQualifiedName~Sandbox_rules`. These tests run multiple settings with one fixed opening seed and reload before and after the first season.
