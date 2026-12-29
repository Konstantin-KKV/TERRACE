# Which editions can I play?

P9-R019, C01.01 and F01.01. The game now offers a country index inside the existing new-campaign setup. The original format menu, seed, format numbers, saved origins and paths into group or personal play remain in place. Start with Regions, read the limits of an entry and choose a real group. The research plan and offline grounds have no campaign identifier. Selecting or filtering a reference will never switch the format.

## Source boundaries

- 18 playable choices on this shelf. The Moscow pilot, [16 standalone editions](PHASE_9_READINESS.md) and the existing linked season. The linked season reuses both countries. These are choices, not 18 distinct countries. Fictional settings, stories, the local editor and specialist scenarios remain available through their existing routes.
- Every playable entry discloses limited coverage. Geography is separate from invented clubs and matches. Each local sheet uses the registered divisions, opening affiliation counts, home cities and calendar span. The linked entry describes both leagues and 67 existing starts. Scotland and Northern Ireland retain their distinct football regions and shared country label. A single mapping is used by this index, the city shortlist and the world factory.
- Nine browsable background grounds from [the existing directory](../../src/Terrace.Application/Content/verified-ground-directory.json) retain the original local club and stadium names and [publisher links](../../src/Terrace.Application/Content/verified-ground-sources.json). Search accepts either city and country spelling, including Ливерпуль. A reference can coexist with a fictional league. Anfield has no simulated Liverpool FC campaign.
- Eighteen further names from [the earlier plan](../production/PHASE_8_TASK_TRACKER.md), P8-011–014, have neither a start nor a ground on this shelf. These are research targets without dates. The list is deliberately scoped to named targets and existing entries. Existing reference-only countries remain discoverable as references. No new source or rights clearance, territorial policy or geographic expansion.

## Checks on the Intel Mac

The original driver delivered Escape to the input control and could leave the old query in place. fit416 and fit417 are excluded. The test now delivers Escape through the root viewport and requires the old window to be gone, the focus back on Regions and no file created. fit418 confirmed two starts before the additional localized aliases.

Build 419, no warnings. RegionalEditionTests covers all 16 opening rosters and calendars plus four invalid identifiers. 102 focused persistence tests and 501 simulation tests passed. No save format change.

Run tools/qa/phase9_regions.gd through the normal Godot client with an empty private profile. Six final runs, 36 captures under fit419. Each traversed all 45 entries using the keyboard, checked the state and geometry of the available actions, searched for Ливерпуль, Anfield and Portugal across languages, tried to activate a reference, emptied the list, cancelled and reopened. Each selected a group with seed 99, advanced from July 1 to 8, 2026, resumed from the menu and compared the full saved state.

| Opening | Russian | English | Verified selection |
|---|---|---|---|
| Serbia | 1920×1080 | 2560×1440 at 125% | Peta skela, single Danube |
| --brasil | 2560×1440 | 1280×720 at 125% | Second São Paulo group Trama Livre, single Várzea |
| --combined | 1280×720 at 125% | 1920×1080 | Hausanteil in Rhine, linked Danube |

These checks cover availability and a week of play. A full local season from every entrance and human comprehension remain separate.

The prior routes also passed in fit420. The full phase9_directory.gd sweep at 125% retained 401 entries in each language, seven holds and a minimum 50-pixel margin. The earlier English shortlist still supports a reversible random preview. The earlier German historical source in Russian still led to one paid evening for 35, with reload.
