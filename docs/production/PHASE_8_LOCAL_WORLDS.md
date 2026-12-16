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

Season and fixture IDs use the existing numeric league namespace. Country, competition, ground, club, group and character IDs use the versioned country number, object kind and stable end number. Renaming a draft keeps that identity. Combining two projects that reuse a country number requires a new number before building a new world. Cross-project merging and import into a running game are unavailable.

Opening data uses save v68. A missing country entry must fail even if all its old seasons and clubs are still present. The load checks registrations, ground links and actual club rosters. Editable names are not used to reconstruct these IDs. New entrants belong to each club and use the fictional cohort as a name source. The directory uses dated fixtures and ground information. No fictional latitude or longitude is projected onto the real map.

## Tests and open scope

Run `dotnet test tests/Terrace.Persistence.Tests --filter FullyQualifiedName~SandboxTests`. The two independent openings use seeds 99 and 2026. Each test advances through December 2028 and reloads at each year, both plain and compressed. Both local schedules complete three seasons and prepare the fourth. Beginning in 2027, each of the eight clubs receives one new supporter per opening with a corresponding historical event. The previous ordinary save stays byte-identical. Negative cases cover an incomplete register, field omissions, mismatched versions, duplicate IDs, out-of-range money or costs, an unavailable parent and an invalid schedule.

Run the native `phase8_sandbox_route.gd` with a private capture path in RU 1280×720 and EN 1920×1080. The route edits both countries, checks a rejected rate, goes back, reopens, exports, protects a draft, imports, launches, saves, tests an occupied slot, reloads, advances and visits the opponent. Early integration showed pilot geography for a custom start and emitted an empty circuit field on old saves. Both have dedicated regression checks. Continue to verify user-created outbound media, different league sizes, event frequency, world depth, automation, independently switched modules and migration tooling. Those features are not covered by this schema.
