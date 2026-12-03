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

The fictional pilot satisfies the playable Phase 1 gate in section 124 of the master specification. The gate was verified through a single Godot campaign from startup and organization selection to the league's conclusion and an exact save/reload round trip.

## Choreography and inter-organization milestone (master specification sections 28-29, 40, 43-44, 124)

Scope: for any home fixture of the selected organization's club, prepare a simple choreography alone or propose it as a joint display to another organization on the same home stand; carry it out on matchday from the members who are actually available; and record a persisted organization-to-organization relationship change after a joint display. Explicitly excluded: the Phase 3 choreography editor and reusable banner art, final art direction, the relationship iceberg and visible tiers, the full Phase 2 diplomacy system (alliances, obligations, club-level supporter relations), NPC-initiated proposals, internationals, and abstract conflicts.

Domain (`Terrace.Core`):

- `ChoreographyLayout` is catalog content: label, solo cost, joint cost split, minimum participants, and a `Pattern` (rows of cells: `R` primary colour, `W` secondary colour, `.` empty).
- `Choreography` is a confirmed, paid commitment of one organizing organization to one home fixture, with its own `ChoreographyId`. It copies the layout ID, label, pattern, participant minimum, and cost at confirmation, so the confirmed design is a persistent asset that later catalog changes do not rewrite. It links its ledger transaction and confirmation history record. For a joint display, `Partner` holds the partner organization, the accepted proposal's ID, the partner's cost, and the partner's ledger transaction. `Outcome` is set once.
- `ChoreographyProposal` is the durable record of one proposal and its answer (`Accepted` or `Declined` with the reason given), with the terms offered and its history record. Declined proposals are kept.
- `ChoreographyOutcome` lists the organizer's and the partner's actual participants separately, the result (`Complete`, `Partial`, `NotDisplayed`), its history record, and the relationship history record it caused, if any.
- `OrganizationRelationship` is a sparse, directed edge between two organizations in `WorldState.OrganizationRelationships`, separate from individual `Relationship` edges. It keeps three dimensions apart (trust, affinity, reliability; each -100..100) plus the date and history record of the latest change. There is no combined score and no tier. A missing edge means no recorded dealings.

Rules (`Terrace.Simulation/Choreography.cs`, a partial of `CampaignSimulator`; no rules in Godot):

- The client calls `PreviewChoreographyOptions`, `ChoreographyPartnerCandidates`, `ChoreographyFor`, `ChoreographyProposalsFor`, and `OrganizationRelationshipBetween`, and submits `ConfirmChoreographyCommand` (alone) or `ProposeJointChoreographyCommand` (joint).
- Validity (checked in full before any mutation; a failure throws and changes nothing, including the identifier sequence): only the selected organization; a home fixture of its club; unplayed and dated after today; the organization is not already organizing or partnering a choreography at that fixture; its own cost does not exceed its balance. A proposal additionally needs a partner that is another organization supporting the home club, and must not repeat a proposal that the same partner declined on the same day for the same fixture and layout.
- Independent preparation is paid immediately and exactly once (`Choreography` ledger category) and recorded as `ChoreographyConfirmed`.
- A valid proposal is always answered on the spot and always recorded (`ChoreographyProposalAccepted` or `ChoreographyProposalDeclined`, with memories for both organizations' members). Declined: no funds move, no choreography exists, and the organization can still prepare alone, change the layout, or ask again on another day. Accepted: the joint choreography is confirmed in the same step, and each side pays its own share exactly once through its own ledger entry. A retry after acceptance is rejected as a duplicate, so nobody is charged twice.
- The choreography is independent of the older `Banner and stand materials` home plan. Both can be confirmed for the same fixture; the home banner and away plans behave exactly as before.

Fictional, reversible pilot balance (`ChoreographyCatalog`, provenance `Fictional`; not researched prices):

| Layout | Alone | Joint: organizer + partner | Minimum participants |
|---|---|---|---|
| Coordinated flags | 60 | 40 + 20 | 2 |
| Card stripes | 140 | 90 + 50 | 4 |

Partner (NPC) answer policy, deterministic and checked in this order. The partner declines when:

1. it is already committed (as organizer or partner) to another display at that fixture;
2. it is asked fewer than 3 days before the fixture (`PartnerNoticeDays`);
3. it has no eligible members today;
4. paying its share would leave it below 100 units (`PartnerReserve`).

Otherwise it accepts. In the ordinary pilot, North Stand Collective can ask Railway Terrace Group (620 units, two eligible members) for the 10 July fixture: any day up to 7 July is accepted, and 8 or 9 July is declined for lack of notice. The same holds for the 7 August and 4 September home fixtures. The client shows this policy text next to a joint option; the answer itself is given only when the partner is asked.

Matchday resolution (deterministic; no random draws):

- On the fixture's resolution day, after the `FixtureResult` record and the settlement of matchday plans, each pending choreography of that fixture is settled in ID order. Participants are the organizer's and the partner's matchday rosters on that day (the same eligibility rule as matchday plans: new, regular, active, organizer, and veteran members). A character is counted at most once, across sides and across displays of the same fixture.
- Result: no participants gives `NotDisplayed`; at least the copied minimum gives `Complete`; fewer gives `Partial`. Previews use the same rule with today's rosters, so the projection can differ from the outcome if availability changes.
- One `ChoreographyOutcome` history record states what happened, linked to the choreography, organizer, fixture, fixture-result record, and partner. It distinguishes: carried out alone; carried out together with each side's head count; a partner that agreed but had nobody available, so the organizer carried it out alone; the reverse; and nobody present, so the display was not shown. Only participants receive a memory of it. Payments are never refunded or repeated.
- Organization relationship after a joint display (one `OrganizationRelationshipChanged` record linked to both organizations, the choreography, and the outcome record, with memories for both organizations' members):

| What happened | Change (trust, affinity, reliability) |
|---|---|
| Both sides present, complete display | +6, +4, +5 in each direction |
| Both sides present, incomplete display | +2, +2, +3 in each direction |
| One side brought nobody | -5, 0, -10 on the edge from the side that turned up to the absent side only |
| Nobody present, or a display prepared alone | no change and no record |

- Agreeing to a proposal changes no relationship; only what happens on the day does. Individual character relationships are not changed by any of this.
- Fixture scores are unchanged. Fixtures without a choreography consume no extra identifiers, so choreography-free progression (and the harness baselines) are unchanged.

Observable distinction in the pilot: North Stand Collective starts with two eligible members. Alone, coordinated flags are projected complete (2 of 2) for 60 units, while card stripes are projected incomplete (2 of 4) for 140. Jointly with Railway Terrace Group, card stripes are projected complete (2 + 2 of 4) for a 90-unit share, at the price of depending on the partner's notice period and on its members turning up. Recruiting two supporters makes card stripes reachable alone.

Reversible pilot policy choices (each is a constant or a single rule, chosen as the smallest coherent option):

- Layout prices, cost splits, participant minimums, the notice period, the reserve, and the relationship changes are placeholder values in `ChoreographyCatalog`.
- A proposal is answered immediately rather than after a waiting period, and an accepted proposal confirms the display at once (no separate player confirmation step afterwards). The player compares terms in the preview before proposing.
- The partner's answer does not yet depend on the organization relationship. A relationship-based refusal was left out so that one failed display cannot lock the player out of cooperation with no way to repair it; that belongs with the Phase 2 diplomacy work.
- Only organizations supporting the home club can be asked, one partner per display, and NPC organizations never propose.
- No cancellation, change, or refund after confirmation, matching matchday plans.
- A choreography and a home banner plan are separate commitments attended by the same members.

Presentation (`Terrace.Client/MainScene.cs`; functional native controls only, no art direction):

- Inside "Matchday planning", under the existing plan controls, a "Home-stand choreography" block applies to the fixture selected in the matchday list. For a home fixture without a choreography it offers a layout selector, a "Prepared" selector (`On our own` or `Jointly with <organization>`), a grid of coloured rectangles drawn from the layout's pattern (dimmed when the projection is incomplete), one line per way of preparing the chosen layout (cost or cost split, each side's projected participants, minimum, projected result, balance after), the partner policy text for a joint option, and one commit button whose label names the action and the cost. An invalid option disables the button with the simulation's reason as tooltip. A refusal is shown in red and stays listed for the fixture.
- Once confirmed, the block shows the stored layout, pattern, who pays what, and the proposals exchanged, with no further action.
- "Choreography record" lists every choreography involving the selected organization with the persisted outcome text, and refused proposals. A new "Organization relations" section lists, for each other organization, both directed edges with the three dimensions separately and the latest change's history text. Both are read from saved state.

Verification status (this change):

- `dotnet test Terrace.sln --no-restore` passed 88 tests (68 simulation, 20 persistence), up from 71. `dotnet build Terrace.sln --no-restore` succeeded with 0 warnings and 0 errors, including `Terrace.Client`.
- Covered by `ChoreographyTests` and `ChoreographyPersistenceTests`: previews; solo complete and solo incomplete outcomes; an accepted joint display with exact balances on both sides and both relationship edges; accumulation over a second joint display; refusals for late notice, reserve, and an already committed partner; identical same-day retries; invalid and duplicate commands with no mutation; a partner or an organizer unavailable on the day; nobody present; save/load continuation to the same outcome and relationship; reload of a settled outcome; version 4 upgrade; and rejection of inconsistent saved data.
- Independent headless Godot run: start a campaign, select the pilot organization, inspect a member, recruit two supporters, adopt a council, record an expense, fund the home banner, compare choreography layouts and preparation terms, and submit an accepted proposal. Reload before matchday, advance to the fixture, and verify both payments, the display, both relationship directions, and the historical record in the UI and save. Book away rail travel, receive membership dues, complete all twelve fixtures, and reload the final campaign without changing its state.
- A second Godot run submitted a late proposal, verified that the refusal was recorded without a charge and that an identical retry was disabled, then completed the solo fallback. Regression runs also exercised the separate home and away controls at 1280 × 720, and the league's standings and completion independently.
- Independent executable harness runs for a month, a year, and the season produced identical output on repeat and matched the pre-choreography baseline. Final visual assessment remains pending.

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
- Save format version 5 adds choreographies, choreography proposals, and organization relationships. Versions 1-4 load with none of them.

## Presentation

The Godot client uses native controls with no final art-direction choices. This is a functional interaction surface, not a visual approval milestone.
