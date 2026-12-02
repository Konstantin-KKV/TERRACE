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

This is not a claim that the full Phase 1 feature list in the master specification is complete. Matchday preparation, away travel, choreography, relationships, and full-season completion remain out of scope until this core loop is established.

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

## Presentation

The Godot client uses native controls with no final art-direction choices. This is a functional interaction surface, not a visual approval milestone.
