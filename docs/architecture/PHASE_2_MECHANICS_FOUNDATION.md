# Phase 2 Mechanics Foundation

## Scope

This milestone extends the Phase 1 playable/simulated loop with a small but connected social model. It is not an implementation of all Phase 2 product ideas.

### Included

- Sparse, directional, bounded trust and affinity relationships, including whether the relationship is known.
- Per-character memories linked to significant world history.
- Organization identity independent of its leader; leadership confidence and explicit succession.
- Candidate, regular, active, organizer, veteran, inactive, former, and expelled membership states.
- Factions derived from current member roles and character skills.
- Validated simulation commands used by both explicit callers and deterministic NPC event decisions.
- Typed event triggers, eligibility, choices, consequences, pending/recorded event instances, and historical outcomes.
- Event triggers for fixture results, dues, and leadership crises.
- Optional save additions, a version-1 reader, and persisted deterministic identifier sequencing.
- A headless harness with named one-month and one-year runs.

### Deferred

Full election negotiation, coalition politics, influence modeling, hidden information/rumors, faction splits, relationship decay, personal career mode, localization, and all later master-specification systems remain out of scope.

## Decisions and invariants

1. A relationship edge is directed. Updating A -> B never creates or edits B -> A.
2. Memories are appended, not replaced. Each record refers to a character and a durable historical event.
3. Members have at most one current organization in this pilot model. Former and expelled members remain represented in that organization's membership history/status map and cannot silently rejoin.
4. An organization with a leader must have that leader in its membership map. Succession selects an eligible current member; changing the leader never changes organization identity or finances.
5. Factions are derived from skill and membership role, so they cannot become stale persisted copies of the roster.
6. Event triggers are evaluated from simulation outcomes, not random popup rolls. Triggered event IDs are unique; NPC resolution is deterministic and uses the same validated event-choice command as a player.
7. Financial consequences are ledgered as equal-and-opposite organization balance changes and transactions; spending cannot overdraw.
8. Format version 2 is written. Version 1 remains readable, with absent social and event fields defaulting to empty and deterministic sequencing initialized to zero.

## Simulation ordering

For each elapsed date: advance date; resolve fixtures and record their results/memories; evaluate fixture-triggered events; credit eligible monthly dues and record transactions/history/memories; evaluate dues-triggered events; check leadership retirement/confidence conditions; then apply deterministic NPC choices to eligible pending events. All events and consequences are processed in the Simulation assembly.
