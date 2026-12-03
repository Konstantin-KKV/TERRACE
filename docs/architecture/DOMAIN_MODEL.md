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

Fictional pilot content remains explicitly identified as fictional. This model is a first mechanics slice, not a final taxonomy for all relationship or faction types.
