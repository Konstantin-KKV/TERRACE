# Initial Domain Model

Stable typed identifiers are used for characters, organizations, clubs, fixtures, and historical events.

Initial entities:
- `WorldState`: campaign date, seed, authoritative collections
- `Character`: identity and club affinity
- `Organization`: name, associated club, governance, cash, and membership statuses
- `FootballClub`, `Fixture`: pilot football environment
- `Relationship`: directional character relationships
- `FinancialTransaction`: identifiable ledger entries
- `HistoricalEvent`: durable narrative history

## Phase 2 social foundation

- `Relationship` is a sparse directed edge (`From` -> `To`) with bounded trust and affinity plus an information-known flag. Missing reverse edges are not inferred as equal.
- `PersonalMemory` records a significant event for one character, its involved entities, significance, and the date it entered that character's history.
- `Organization` retains a stable identity through leadership changes and carries principles, current leader, and confidence in that leader.
- `MembershipStatus` includes candidate, regular, active, organizer, veteran, inactive, former, and expelled lifecycle states. Membership changes are explicit validated commands.
- `CharacterSkill` is source data for deriving informal organization factions together with membership role; faction groupings are projections, not UI-defined authoritative entities.
- `EventDefinition` describes a typed trigger, eligibility, available choices, and typed consequences. `TriggeredEvent` records the definition, eligible characters, selected choice (if any), and resolution date.
- `WorldState` retains relationships, memories, event definitions, triggered event instances, finance, and historical records. A persisted deterministic identifier sequence supports stable continuation.
- Content and historical records carry `DataProvenance` (`Verified`, `Fictional`, `Unverified`, or `Simulated`). The pilot seed is fictional; runtime outcomes are simulated. Missing provenance in older saves defaults to unverified for static content and simulated for history.

## Phase 1 matchday planning

- `MatchdayPlanOption` is catalog content (home preparation or away travel) with a cost and an optional seat limit; the pilot catalog is fictional.
- `MatchdayPlan` is an authoritative, paid commitment of one organization to one fixture (at most one per pair), identified by `MatchdayPlanId` and linked to its ledger transaction and confirmation history record. It copies cost and seat limit at confirmation.
- `MatchdayOutcome` is set once when the fixture resolves and lists attendees and members left behind, linked to a `MatchdayOutcome` historical event.

## Phase 1 choreography and organization relationships

- `ChoreographyLayout` is catalog content; `Choreography` (`ChoreographyId`) is a paid commitment to one home fixture that copies its layout, pattern, and terms, optionally with `ChoreographyPartnerTerms`, and receives one `ChoreographyOutcome` listing each side's actual participants.
- `ChoreographyProposal` (`ChoreographyProposalId`) durably records a proposal between two organizations and its answer.
- `OrganizationRelationship` is a sparse directed organization-to-organization edge with separate trust, affinity, and reliability. It is distinct from the individual `Relationship` and has no combined score. See `PHASE_1_VERTICAL_SLICE.md` for the rules.

## Phase 1 league season

- `LeagueSeason` (`SeasonId`, belonging to a competition identified by `CompetitionId`) lists its fixed participant clubs and the IDs of the fixtures that make up its schedule, plus its provenance. `CompletedOn` and `CompletionHistoryId` are set together, exactly once, through `WorldState.RecordSeasonCompletion`.
- `WorldState.Seasons` is read-only; `WorldState.AddSeason` enforces the invariants (distinct existing participants, existing fixtures between participants, no fixture in two seasons, complete exactly when every fixture is resolved, completion record present in history).
- Standings (`LeagueStandingRow`) and season progress (`LeagueSeasonStatus`) are projections computed in `Terrace.Simulation` from resolved fixtures. No ranking is stored.

## Phase 2 Relationship Iceberg

Truth and knowledge are separate types. Truth types describe what is the case; knowledge types describe what one organization has grounds to believe. See `PHASE_2_MECHANICS_FOUNDATION.md` for the rules.

- `RelationshipFact` (`RelationshipFactId`): a public statement, an obligation (debtor `From`, creditor `To`, or an outside party when `To` is null), or a grievance (holder `From` against `To`). It has a `FactVisibility` (`Public`, `Parties`, `Private`). Only `ResolvedOn` and `DefaultedOn` change after creation.
- `HiddenMotive` (`HiddenMotiveId`): a character's private motivation (`MotiveKind`), with a public stance and a private reality. It is never shown directly to another organization.
- `InformationLead` (`InformationLeadId`): a statement circulating about an organization, with two named sources and a basis (`HiddenMotive`, `RelationshipFact`, or `None`). The lead stores no truth flag. Its truth is read from the basis when someone checks it.
- `KnowledgeClaim` (`KnowledgeClaimId`): one observer organization's claim built from a lead, with a `ClaimStatus` (`Unconfirmed`, `Credible`, `Confirmed`, `Disputed`, `Outdated`) and appended `ClaimEvidence`. Claims belong to their observer only.
- `HistoricalEvent.RestrictedTo` optionally limits a record to named organizations. `TriggeredEvent.CounterpartOrganizationId` names the other organization in a cooperation request. `EventChoice.RequiresCorroboratedTopic` gates a choice on the decider's evidence.
- Tiers (`RelationshipTier`, `RelationshipTierPolicy`) and the `RelationshipIcebergView` are projections in `Terrace.Simulation`. Nothing about them is stored.

## Phase 2 regional branches and financial oversight

See `PHASE_2_MECHANICS_FOUNDATION.md` for the rules.

- A branch is an ordinary `Organization`, with its own roster, leader, cash, ledger entries, events, and history. A `RegionalBranch` (`RegionalBranchId`) links it to its founding organization, with site, locality, venue, `BranchAutonomy`, appended requests and refused proposals, and a `BranchSplit` set once. A split only closes the link, so no organization is copied, and IDs and records continue on both sides.
- `Organization.Locality` / `Seat` and `Character.Locality` place organizations and people. Null means the club's city.
- `RestrictedFund` (`RestrictedFundId`) holds restricted money outside `Organization.Cash`, either from an `Allocation` by a grantor organization or from `Fundraising`. It has appended `FundMovement`s and `FundRedesignation`s, and its balance is derived. `Cash` is therefore always ordinary, unrestricted money.
- `ExpensePayment` records a paid catalog expense, at most one per organization. `FinancialReview` (`FinancialReviewId`) records `ReviewFinding`s of off-purpose spending. A finding is established only when the review had a treasurer.
- `BranchFoundingAttempt` records a proposal that did not go ahead.

Fictional pilot content remains explicitly identified as fictional. This model is a first mechanics slice, not a final taxonomy for all relationship or faction types.
