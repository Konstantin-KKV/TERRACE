# Architecture Overview

TERRACE uses a platform-independent C# simulation core. Godot provides rendering, input, UI, audio, and scene management only.

## Assemblies
- `Terrace.Core`: domain types and stable identifiers
- `Terrace.Simulation`: deterministic scheduling and match simulation
- `Terrace.Persistence`: JSON campaign persistence
- `Terrace.Application`: future commands and use cases
- `Terrace.Client`: Godot .NET presentation

## Live pilot

The [Phase 7 scheduler and authority boundaries](../production/PHASE_7_SIMULATION_DESIGN.md) describe the active simulation. The [slot specification](SAVE_FORMAT.md) documents the current version selection and private records. The following order describes the initial slice.

## Initial daily order
For each calendar date crossed by an advance command, including the target date:
1. Advance the campaign date.
2. Resolve scheduled fixtures and record their historical results.
3. On the first day of a month, credit membership dues and record the ledger and history entries.

Recruitment and governance changes are explicit player commands in the first playable slice. Time advancement does not silently recruit members. Simulation rules and balance updates live in `Terrace.Simulation`; Godot only presents commands and state.

## Phase 2 mechanics foundation

The social-depth foundation remains in the existing Core and Simulation assemblies:

- Core stores sparse directional relationships, personal memories, organizational identity, leadership state, and historical event definitions/instances.
- Simulation owns validated commands and date-driven event triggers. Player-facing calls and autonomous NPC choices use the same command validation.
- Factions are derived from member roles and declared character skills; they are not authored UI categories or authoritative duplicate membership data.
- Event definitions are data-shaped domain records. Trigger rules and consequences are typed, deterministic simulation behavior; triggered instances and choices are retained in campaign state and persistence.
- New save fields are optional when reading format version 1. Format version 2 writes them, and loading older saves supplies documented defaults rather than discarding existing records.
- Generated simulation identifiers use a persisted world sequence combined with the campaign seed so save/load does not change future identifiers.
- Save compatibility and version-1 defaults are specified in [SAVE_FORMAT.md](./SAVE_FORMAT.md).

This milestone deliberately does not implement the full relationship iceberg, factional splits, hidden motives, or every governance model in the master specification.

## Relationship Iceberg and information visibility

- Core separates truth (`RelationshipFact`, `HiddenMotive`, `InformationLead`) from knowledge (`KnowledgeClaim`, which is owned by one observer organization).
- Simulation owns every rule: tier evaluation (`RelationshipTierPolicy`), the observer projection (`ViewIceberg`), history visibility (`IsHistoryVisibleTo`, `VisibleHistory`, `HistoryTextFor`), commands (inquiry, open meeting, corroboration), knowledge-gated event choices (`OfferedChoices`, `DecisionGrounds`), and the daily obligation settlement.
- The client renders only these observer projections. It does not read `OrganizationRelationships`, `HiddenMotives`, `InformationLeads`, `RelationshipFacts`, or raw `History` descriptions to build player-facing text. `OrganizationRelationshipBetween` remains a simulation and test API.
- The daily order gains one step after monthly dues and before leadership checks: settle inter-organization obligations that have fallen due. It draws no identifiers when nothing is due.
- The headless harness is a developer tool. It stays omniscient and its output is unchanged.

Details: [PHASE_2_MECHANICS_FOUNDATION.md](./PHASE_2_MECHANICS_FOUNDATION.md#relationship-iceberg-first-playable-milestone).

## Phase 7 · personal work and institutional memory

The rules through `2c11fb7` use the existing campaign clock. `PersonalCareer` calculates shift costs and recovery from dated activity. `CampaignSimulator` settles the bill, evaluates service references at the receiving group and schedules archive lessons after community events and before leadership checks. Commands and automatic choices use the same event records. The journal uses the restricted custody history to open the original museum accession by ID. Following the link has no financial or skill effect.

Season review builds a directed relationship index and orders the visiting groups once per season. New relationships append during the pass. The index expires with the review. The persistence reader separately reuses per-load lookups for trips, personal debits and history references. Neither index contributes to saved state or the identifier sequence.

See [simulation rules](../production/PHASE_7_SIMULATION_DESIGN.md), [save validation](SAVE_FORMAT.md) and [season measurements](../production/PHASE_7_SCALE.md).
