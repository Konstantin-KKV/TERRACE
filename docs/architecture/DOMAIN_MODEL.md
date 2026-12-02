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

Fictional pilot content remains explicitly identified as fictional. This model is a first mechanics slice, not a final taxonomy for all relationship or faction types.
