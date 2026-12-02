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
- Player event decisions: pending events for the selected (player) organization wait for an explicit choice; all other organizations resolve deterministically.
- A minimal "Pending decisions" panel in the Godot client that submits choices through `ResolveEventCommand`.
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
6. Event triggers are evaluated from simulation outcomes, not random popup rolls. Triggered event IDs are unique; NPC resolution is deterministic and uses the same validated event-choice command as a player. The organization in `WorldState.SelectedOrganizationId` is player-controlled: its pending events are never auto-resolved. A world without a selection is entirely NPC-controlled.
7. Financial consequences are ledgered as equal-and-opposite organization balance changes and transactions; spending cannot overdraw.
8. Format version 2 is written. Version 1 remains readable, with absent social and event fields defaulting to empty and deterministic sequencing initialized to zero.

## Simulation ordering

For each elapsed date: advance date; resolve fixtures and record their results/memories; evaluate fixture-triggered events; credit eligible monthly dues and record transactions/history/memories; evaluate dues-triggered events; check leadership retirement/confidence conditions; then apply deterministic NPC choices to pending events of every organization except the selected player organization. All events and consequences are processed in the Simulation assembly.

## Player event decisions

Verified by automated tests (`PlayerEventDecisionTests`, `JsonCampaignStoreTests.Player_fixture_reflection_choice_survives_save_reload_and_deterministic_continuation`):

- `CampaignSimulator.PendingPlayerEvents()` lists the selected organization's unresolved events, oldest first; `IsPlayerControlled` reports whether an organization is the player's.
- Pending player events persist across any number of advanced days and across save/load (selection, triggered events, and the identifier sequence are already in the version 2 save).
- The player resolves an event with `ResolveEventCommand`. A resolution records the choice and date, applies consequences, appends an `EventResolved` history record linked to the event, organization, and triggering history, and adds memories for the eligible characters.
- A rejected choice (unknown choice, or a finance consequence that would overdraw funds) throws before any mutation: the event stays pending and cash, confidence, ledger, history, memories, relationships, and the identifier sequence are unchanged.
- Switching the selected organization transfers control: the previously selected organization's still-pending events are resolved by the NPC policy on the next advanced day, and the newly selected organization's future events wait for the player.
- Saving after a player choice and continuing from the loaded save produces the same event IDs, history, memories, ledger, and relationships as continuing in memory.

The headless harness makes no player decisions, so its output lists the selected organization's events as `(pending player decision)` and reports the pending count.

Godot client: a "Pending decisions" panel lists the selected organization's pending events, their involved characters, and one button per choice showing only the choice label (consequence rules stay in the simulation, so the client does not preview effects). Choices go through `ResolveEventCommand`. The panel refreshes after advancing time, switching organization, resolving a choice, and loading. A rejected command shows a red error message in the panel, and the event stays listed.

An independent headless Godot smoke test drove the UI signals for organization selection, time advancement, a fixture-event choice, saving, and loading. It checked the resulting relationship and history records. An isolated test save with an unaffordable choice also verified that the panel shows the error, keeps the decision available, and preserves the save state. Visual layout remains unverified.

## Fixture event targeting

Fixture-triggered events are evaluated only for organizations whose club is the fixture's home or away club, in ascending organization-ID order. Fixture-result memories already went only to members of those organizations. Dues events still target the credited organization, and leadership-crisis events target the affected organization. Verified by `SocialMechanicsTests.Fixture_events_and_memories_target_only_home_and_away_supporter_organizations` (home, away, and an unrelated club, each with an eligible organization).

Known limitations (separate tasks): `fixture-reflection` only changes a relationship when at least two active-or-higher members are eligible (in the pilot, North Stand Collective has one, Railway Terrace Group has two); the NPC policy picks a fixed choice without checking affordability, so a definition whose NPC-preferred choice overdraws funds would make the advance fail (found by reading the code; no pilot definition has finance consequences, and this was not reproduced); leadership changes and balancing are unchanged.
