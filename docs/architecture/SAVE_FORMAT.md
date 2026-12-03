# Campaign Save Format

## Current format

`JsonCampaignStore` writes format version 5. Version 5 is version 4 plus three lists:

- `Choreographies`: each confirmed choreography with its stable ID, organizing organization and fixture IDs, the copied layout ID, label, pattern rows, participant minimum and cost, confirmation date, ledger transaction ID, and confirmation history ID. A joint display also has `Partner` (partner organization ID, accepted proposal ID, partner cost, partner ledger transaction ID). Once the fixture is resolved it has `Outcome` (date, result, organizer participant IDs, partner participant IDs, outcome history ID, and the relationship history ID if one was caused).
- `ChoreographyProposals`: every proposal, accepted or declined, with fixture, proposer, partner, layout, offered costs, date, response, decline reason, and history ID.
- `OrganizationRelationships`: directed organization-to-organization edges with trust, affinity, reliability, and the date and history ID of the latest change. Individual relationships stay in `Relationships`.

The version number was raised so that builds which only read version 4 reject a version 5 save instead of silently dropping paid commitments or relationship state.

Version 5 load rules (any violation rejects the whole load with `InvalidDataException`; nothing is partially applied, and the client keeps its current campaign):

- Proposals are restored first. A proposal must refer to two different existing organizations and an existing fixture, and have a unique ID, a layout, and a known response.
- A choreography must refer to an existing organization and a fixture at which that organization's club is at home, and have a layout, pattern, a participant minimum of at least 1, and a non-negative cost. A partner must be a different existing organization supporting the home club and must be backed by an accepted proposal for the same fixture, proposer, and partner.
- No organization may be involved (as organizer or partner) in two choreographies at one fixture, so nobody can be counted or charged twice after a reload.
- An outcome requires a resolved fixture and a known result, must not list any participant twice, and must not list partner participants without a partner.
- A relationship edge must join two different existing organizations, be unique per direction, and keep each value within -100..100.
- A file declaring version 1-4 that contains a non-empty `Choreographies`, `ChoreographyProposals`, or `OrganizationRelationships` list is rejected, because no older writer could have produced it.
- Versions 1-4 load with none of the three. Re-saving writes version 5 with empty lists.

Version 4 is version 3 plus a `Seasons` list. Each entry holds the season ID, competition ID, competition and season names, participant club IDs, the ordered fixture IDs of its schedule, provenance, and, once complete, `CompletedOn` and `CompletionHistoryId`. Standings and champions are not saved: they are projected from fixture results, and the persisted `SeasonCompleted` history record is the evidence of the result. The version number was raised so that builds which only read version 3 reject a version 4 save instead of silently dropping season state.

Version 4 load rules:

- A season is restored through `WorldState.AddSeason` after fixtures and history. A season that refers to a missing club or fixture, has a fixture outside its participants, shares a fixture with another season, is marked complete with unresolved fixtures, has every fixture resolved but no completion, or points to a missing or non-`SeasonCompleted` record is rejected with `InvalidDataException`.
- A file declaring version 1-3 that contains a non-empty `Seasons` list is rejected, because no older writer could have produced it.
- Versions 1-3 load with no season. Their fixtures and results are kept exactly as saved, and no league fixtures, clubs, or seasons are added. Re-saving such a campaign writes version 4 with an empty `Seasons` list.

Version 3 is version 2 plus an optional `MatchdayPlans` list: each confirmed plan with its stable plan ID, organization and fixture IDs, option ID, venue, copied cost and seat limit, confirmation date, ledger transaction ID, confirmation history ID, and (once the fixture is resolved) its outcome with attendee and left-behind character IDs and outcome history ID. The version number was raised so that older builds reject a save containing plans instead of silently dropping already-paid commitments. On load, a plan referring to a missing organization or fixture, or duplicating another plan for the same organization and fixture, is rejected with `InvalidDataException`.

Version 2 preserves the Phase 1 campaign data and additionally persists:

- Organization principles, leader identity, and leadership confidence.
- Character skills and sparse directional relationships.
- Content provenance labels for clubs, organizations, characters, fixtures, and historical events.
- Personal memories and their historical-event references.
- Event definitions and triggered event instances, including eligibility and choice resolution.
- The deterministic world identifier sequence used for simulation-generated IDs.

## Compatibility

Version 1, 2, 3, and 4 saves remain readable. Missing `Choreographies`, `ChoreographyProposals`, and `OrganizationRelationships` fields load as empty. A missing `Seasons` field loads as no seasons. A missing `MatchdayPlans` field loads as no plans. Fields introduced in version 2 are optional at deserialization:

- Missing organization principles become empty; missing leader remains unset; missing confidence becomes 100.
- Missing character skills, memories, event definitions, and triggered events become empty.
- Missing provenance on static content defaults to `Unverified`; missing historical-event provenance defaults to `Simulated`.
- Missing identifier sequence initializes to zero.

Existing membership, finance, fixture, relationship, and historical records are retained. The loader rejects unknown format versions with `InvalidDataException`; it does not pretend an unsupported save loaded successfully.

## Deterministic continuation

The campaign seed and identifier sequence are authoritative save state. Generated simulation records and transactions draw IDs from this sequence. The current fixture score generator remains keyed by campaign seed and fixture ID. Tests compare uninterrupted and save/load-continuation histories, transactions, memories, relationships, events, balances, and fixture results. They also compare season state and projected standings, from a midseason save through to a single identical season completion. A save taken between an accepted joint choreography and its fixture continues to the same outcome, the same organization-relationship edges, and the same history, ledger, and identifier sequence as the uninterrupted campaign; a retried proposal or confirmation after reload is rejected without charging anyone.

## Limitations

Version 2 is an early JSON snapshot schema, not a general migration framework. It has no content-version fingerprint, corruption checksum, slots, autosave policy, or migration chain beyond the explicit version 1 defaults described above.
