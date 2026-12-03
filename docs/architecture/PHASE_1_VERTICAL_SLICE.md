# Phase 1 Vertical Slice: Architecture Decisions

## Scope

The first playable foundation is intentionally limited to one seeded campaign with:

- A daily calendar and one-day/seven-day advance commands.
- Selection between two organizations associated with a fictional pilot club.
- Member lists, profile inspection, and explicit member recruitment.
- A governance choice among the three structures supported by the current domain model.
- Monthly membership dues, explicit expenses, a transaction ledger, and an organization balance.
- Persistent historical records for campaign start, recruitment, governance decisions, income, expenses, and fixture results.
- JSON save/load through Godot's per-user `user://campaign-save.json` path.

This is not a claim that the full Phase 1 feature list in the master specification is complete. A matchday planning loop (home preparation and away travel) and a completable pilot league season (both described below) now exist. Simple choreography and interaction with another organization remain open Phase 1 gates.

## Pilot season milestone (master specification sections 7, 11, 12, 108, 124)

Scope: one finite, fictional league season that can be played to its end with the existing campaign controls, and a persisted conclusion. Excluded: further seasons, promotion and relegation, cups, external or verified fixture data, attendance and emotion effects of results, and a match engine beyond the existing seeded score.

Competition and schedule (fictional, provenance `Fictional`):

- `Pilot League` (`CompetitionId` 50000000-...-0001), season `2026` (`SeasonId` 51000000-...-0001). There are four clubs: Red Stars (Moscow) and White Borough (Saint Petersburg) as before, plus the new Volga Rovers (Kazan, club ...-0003) and Ural Foundry (Yekaterinburg, club ...-0004). Club names are fictional; the cities are only placeholder locations.
- Format: a paired-leg double round robin. The single round-robin pairings are taken in circle order (RS-WB, VR-UF | RS-VR, WB-UF | RS-UF, WB-VR), and each pairing's return leg is played in the round after its first leg. That gives six fortnightly Friday rounds: 10 July, 24 July, 7 August, 21 August, 4 September, and 18 September 2026. Each round has two fixtures, and each club plays once per round, three times at home and three away.
- Fixture IDs are `40000000-0000-0000-0000-0000000000NN`, numbered by pairing and then leg. Fixture 01 (Red Stars v White Borough, 10 July) and fixture 02 (the return on 24 July) keep their IDs, dates, and scores. Scores are still derived from the campaign seed and fixture ID, so the established home/away planning flow is unchanged. Adding the season draws no simulation identifiers.
- The season is deliberately compressed into the opening weeks of the 2026/27 calendar so that it can be played through within the pilot. It is not a claim about real league calendars.

Standings (projection only; `LeagueTable.Project` in `Terrace.Simulation/LeagueSeasons.cs`):

- A win is worth 3 points, a draw 1, and a loss 0. Only resolved fixtures of the season count.
- Ranking order: 1. points, 2. goal difference, 3. goals scored. Clubs still level on all three are compared among themselves in a head-to-head mini-table of resolved fixtures between them, by 4. head-to-head points, 5. head-to-head goal difference, and 6. head-to-head goals scored. The mini-table is computed once for the whole level group, not recursively.
- Clubs level on all six criteria share the position. A shared first place is a shared title, with no play-off or random draw. Within a shared position, rows are listed by ascending stable club ID for display only.
- Each row reports the first criterion that separates it from the next row, so the history and UI can say how a title was decided.

Completion (exactly once):

- Daily order on a fixture day is unchanged up to the fixture records: each fixture is resolved, its `FixtureResult` is recorded, its matchday plans are settled, and its fixture events are triggered. Once all of the day's fixtures are in, any season touched by today's results whose fixtures are now all resolved is completed. Membership income, leadership checks, and NPC event resolution follow, as before.
- Completion appends one `SeasonCompleted` historical record (provenance `Simulated`). It names the champion, or the clubs sharing the title, with points, goal difference, the deciding criterion if a tie-break was needed, and the runner-up. The record links the season, the competition, the champion club(s), each of the final day's season fixtures, and their `FixtureResult` records. Current members of organizations supporting participating clubs receive a memory: significance 4 for supporters of the champion(s), 2 for others.
- `WorldState.RecordSeasonCompletion` sets `CompletedOn` and `CompletionHistoryId` and refuses a second completion. Both recording and loading require the final fixture date and a matching dated history record linked to the season and competition. After the final round, time keeps advancing (dues, events, leadership) with no new fixtures and no new season.

Presentation (`Terrace.Client/MainScene.cs`; no rules in Godot):

- A single "League season" section in the right column, shown only when the campaign has a season, so legacy saves show no empty panel. While the season runs it shows rounds and fixtures played, the next and final round dates, the ranking rule, and the projected standings (shared positions are prefixed with `=`, and the player's club is marked). Once complete it shows `FINAL RESULT` with the persisted `SeasonCompleted` text, and Champion or Co-champion beside the winning row(s). This is derived from saved state, so it is still shown after save/load.
- A "To next fixture" header button advances day by day to the next unplayed fixture date (`CampaignSimulator.NextFixtureDate`). It is disabled with a tooltip once no fixtures remain. Calendar rows now show `Pilot League R<n>`. The status line reports fixtures played and announces the season's completion.
- The campaign body scrolls vertically so that matchday planning, finance, and history remain reachable when the added season section fills the viewport.

Harness: `dotnet run --project tools/Terrace.SimulationHarness -- --season` runs the pilot campaign to the final round date and prints the fixtures with rounds, the standings, and the `SeasonCompleted` record. `--month` and `--year` remain. The run logic is `Terrace.Application.HeadlessCampaignRun`, so `LeagueSeasonTests` can check that every mode gives identical output on repeat. The test also asserts that `--season` and `--year` complete the season exactly once and `--month` does not.

Verification status (this change):

- `dotnet build Terrace.sln --no-restore` succeeded with 0 warnings and 0 errors, including `Terrace.Client`. `dotnet test Terrace.sln --no-build --no-restore` passed 71 tests (55 simulation, 16 persistence).
- Two independent executable runs per harness mode (`--month`, `--year`, and `--season`) gave identical output. The seeded pilot finished on 18 September 2026 after 12 fixtures, with White Borough on 12 points and one completion record.
- A headless Godot check used the next-fixture and weekly controls, saved and reloaded midseason, verified the displayed result and champion, then reloaded the completed season and advanced beyond it. The matchday workflow also passed again, and the 1280×720 check verified that history and matchday controls can scroll into view. Visual art direction remains pending.

## Matchday planning milestone (master specification sections 40-41)

Scope: a home preparation -> fixture outcome loop and an away travel -> fixture outcome loop for the selected organization, playable on the pilot fixtures of 10 July (home) and 24 July (away). The same rules now apply to every Red Stars fixture of the pilot league season. Explicitly excluded: a choreography editor, fan passport, travel diplomacy, and external fixture data.

Domain:

- `MatchdayPlanOption` (catalog entry), `MatchdayPlan` (confirmed commitment keyed by `OrganizationId` + `FixtureId`, with its own `MatchdayPlanId`, the ledger `TransactionId`, and the confirmation `HistoricalEvent` ID), and `MatchdayOutcome` (attendees, members left behind, eligible roster size, outcome history ID). `WorldState.MatchdayPlans` holds them.
- Rules live in `Terrace.Simulation` (`MatchdayPlanning.cs`, a partial of `CampaignSimulator`). The client calls `UpcomingMatchdays`, `PreviewMatchdayOptions`, `MatchdayPlanFor`, and submits `ConfirmMatchdayPlanCommand`; availability reasons come from the same validation the command uses.

Fictional, reversible pilot balance (`MatchdayPlanCatalog`, provenance `Fictional`; not researched prices or capacities):

| Option | Venue | Cost | Seat limit |
|---|---|---|---|
| Banner and stand materials | Home | 80 | none |
| Group rail tickets | Away | 90 | 3 |
| Chartered coach | Away | 280 | 8 |

Confirmation policy (the smallest coherent one):

- Only the currently selected (player-controlled) organization can confirm plans; NPC organizations do not plan in this slice.
- The fixture must involve the organization's club, the option's venue must match (home option for home fixtures, travel for away fixtures), the fixture must be unplayed and dated after the current day, the organization must not already have a plan for that fixture, and the cost must not exceed its balance.
- All checks run before any mutation. A valid plan is paid immediately and exactly once through the ledger (`Matchday preparation` / `Away travel` category), recorded as a `MatchdayPlanConfirmed` historical event with member memories, and cannot be changed, cancelled, or refunded.
- On the fixture's resolution day, after the existing `FixtureResult` record, each pending plan for that fixture receives a deterministic outcome (no random draws). The matchday roster is current new/regular/active/organizer/veteran members (not candidates or inactive members) on matchday, ordered leader first, then role seniority, then stable ID. Attendance is `min(seat limit, roster)`; members beyond the limit are left behind. A `MatchdayOutcome` historical event links plan, organization, fixture, and fixture-result history; attendees and members left behind receive different memories. If no eligible member remains on matchday, the outcome records zero attendance and says so (the banner was not raised / the booking went unused) with no attendance memories; the confirmation payment stands and is not refunded.
- Fixture scores are unchanged (still keyed by seed and fixture ID). Fixtures without plans consume no extra identifiers, so plans-free progression, NPC events, and leadership behavior are unchanged.

Observable distinction in the pilot: the selected North Stand Collective starts with two eligible members, so rail and charter differ only in cost until the roster grows. Recruit two unaffiliated supporters before 24 July: rail then carries 3 of 4 (one member stays home, with a distinct memory), charter carries all 4 for 190 more units. Preview text shows cost, seat limit, projected attendance, and balance after before confirmation. Once a fixture has a confirmed plan, the panel shows only the paid confirmation for it (no option prices, balance-after, or confirm buttons).

Verification status:

- Independently verified with `dotnet build Terrace.sln --no-restore` (0 warnings and 0 errors) and `dotnet test Terrace.sln --no-build --no-restore` (53 passing, including home and away zero-attendance outcomes). The month and year harness repeats produced the same output as the prior baseline with no plans.
- A headless Godot check recruited two supporters, compared 3/4 for rail with 4/4 for charter, confirmed the home and rail plans, and checked that a paid fixture shows its confirmation without the other options. The check saved and reloaded before matchday, advanced both fixtures, and verified the displayed outcome, history, and absence of a second debit.
- Visual assessment of the Godot panel layout remains pending.

## Boundaries

- `Terrace.Core` owns campaign state and the selected organization.
- `Terrace.Simulation` owns date progression, recruitment validation, governance decisions, fixture resolution, membership income, spending, and historical/financial records.
- `Terrace.Application` seeds the deterministic pilot campaign.
- `Terrace.Persistence` serializes campaign state, including the selected organization.
- `Terrace.Client` builds the Godot controls and translates user input into application/simulation calls. It does not own gameplay rules.

## Reversible MVP rules

- The campaign starts on July 1, 2026 with seed `2026`, as a provisional date in the master specification.
- Data shown in the pilot (clubs, organizations, characters, and fixtures) is fictional placeholder content. It must not be presented as verified historical research.
- Eligible regular, active, and organizer members generate 10 abstract currency units each on the first day of a month. The income is credited to the organization balance and recorded as a transaction and a historical event.
- Recruitment is explicit: a character must not already belong to the selected organization and must share its club affinity. The new member begins as a regular member.
- A governance decision records the chosen structure as a historical event. This thin slice does not simulate voting or legitimacy.
- Spending requires a positive amount, a non-empty purpose, and sufficient organizational cash. It cannot overdraw the balance.
- An advance from date A through date B processes each date after A and including B. It does not automatically recruit members.
- Save format version 1 gains an optional selected-organization identifier, so existing version-1 saves without that field remain loadable.
- Save format version 3 adds optional matchday plans; versions 1 and 2 without them load with no plans.
- Save format version 4 adds league seasons. Versions 1-3 load with no season and keep exactly the fixtures and results they were saved with; no season or fixtures are injected (see `SAVE_FORMAT.md`).

## Presentation

The Godot client uses native controls with no final art-direction choices. This is a functional interaction surface, not a visual approval milestone.
