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

This is not a claim that the full Phase 1 feature list in the master specification is complete. A first matchday planning loop (home preparation and away travel, see below) now exists; choreography, interaction with another organization, and full-season completion remain open Phase 1 gates.

## Matchday planning milestone (master specification sections 40-41)

Scope: a home preparation -> fixture outcome loop and an away travel -> fixture outcome loop for the selected organization, playable on the pilot fixtures of 10 July (home) and 24 July (away). Explicitly excluded: a choreography editor, fan passport, travel diplomacy, external fixture data, and season generation.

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

## Presentation

The Godot client uses native controls with no final art-direction choices. This is a functional interaction surface, not a visual approval milestone.
