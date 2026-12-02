# Campaign Save Format

## Current format

`JsonCampaignStore` writes format version 2. Version 2 preserves the Phase 1 campaign data and additionally persists:

- Organization principles, leader identity, and leadership confidence.
- Character skills and sparse directional relationships.
- Content provenance labels for clubs, organizations, characters, fixtures, and historical events.
- Personal memories and their historical-event references.
- Event definitions and triggered event instances, including eligibility and choice resolution.
- The deterministic world identifier sequence used for simulation-generated IDs.

## Compatibility

Version 1 saves remain readable. Fields introduced in version 2 are optional at deserialization:

- Missing organization principles become empty; missing leader remains unset; missing confidence becomes 100.
- Missing character skills, memories, event definitions, and triggered events become empty.
- Missing provenance on static content defaults to `Unverified`; missing historical-event provenance defaults to `Simulated`.
- Missing identifier sequence initializes to zero.

Existing membership, finance, fixture, relationship, and historical records are retained. The loader rejects unknown format versions with `InvalidDataException`; it does not pretend an unsupported save loaded successfully.

## Deterministic continuation

The campaign seed and identifier sequence are authoritative save state. Generated simulation records and transactions draw IDs from this sequence. The current fixture score generator remains keyed by campaign seed and fixture ID. Tests compare uninterrupted and save/load-continuation histories, transactions, memories, relationships, events, balances, and fixture results.

## Limitations

Version 2 is an early JSON snapshot schema, not a general migration framework. It has no content-version fingerprint, corruption checksum, slots, autosave policy, or migration chain beyond the explicit version 1 defaults described above.
