# Save compatibility

Standard and extended campaigns retain their earlier formats where their state permits it. Campaigns with printed issues use v18 and preserve the organization, publication date, text, run, payment and linked internal history. Loading validates the identity, audience, related payment and minimum issue interval. A legacy campaign starts with no printed issues.

Campaigns with recorded headquarters decisions use v19. The loader checks active and closed tenancies, dated charges, matching internal records and cash entries. Older campaigns stay informal and accrue no room charges until a lease is signed.

The slot screen can read a bounded sidecar only when it matches the main save file. Missing, stale or corrupt summaries fall back to the slot file timestamp. The authoritative campaign stays in the primary JSON. Presentation preferences live separately.


Campaigns with a restored banner use v20. The restored condition, appearance history, expense and private restoration receipt survive reopening. The loader rejects missing or mismatched receipts.

Campaigns with a supporter returning from voluntary retirement use v21. The loader requires an earlier retirement, a seven-day break and a matching dated commitment. A campaign that has only recorded a retirement retains its earlier snapshot version.

Campaigns with a room fit-out use v22. The loader verifies the tenancy, dated private receipt and matching one-time charge. Campaigns without an improvement keep the earlier format allowed by their state. The room's extra capacity and cultural benefit are derived from the project and apply only while its original lease is active.

A cancelled away booking uses v23. The original payment and receipt stay in place. The cancellation adds a dated event and, if cancelled at least two calendar days before the fixture, a separate half refund. The loader checks the dates, amount, owner and links of both payments and the cancellation record, and rejects duplicate or orphan refund entries. A save without an away cancellation retains the earliest permitted version.

Large slots can store that same JSON snapshot in a gzip stream. Current builds detect the encoding from the file header. Smaller slots and existing files continue to use JSON. Builds predating gzip support can open plain saves from a supported snapshot version. They cannot open a gzip slot, even if its snapshot uses an older version.


A combined regression opens a compact Norhaven slot with a rented room, printed issue and restored banner. Both the original and reopened worlds advance for four years and serialize to identical snapshots.

Snapshots with broken organization structures (including empty references in rosters, duplicate organization IDs and null lists) are rejected before the active world changes. Files of at least 1 MiB are decoded and validated in a background task while Godot renders a loading screen. The active campaign is kept when preparation fails. A successful load applies the prepared world on the Godot thread.

## Directive 4 replay

Use `dotnet run --project tools/Terrace.SimulationHarness -- --replay-save <path>` with a dedicated fixture. The command opens the input, writes a temporary compact snapshot, reopens it, advances both copies by one day through the live simulator and compares the SHA-256 digests of the resulting full snapshots. The original slot stays untouched. `TERRACE_LOAD_TIMINGS=1` reports stored/decoded bytes, file reading, gzip inflation, deserialization and validation/materialization. `TERRACE_VALIDATION_TIMINGS=1` further breaks down record validation.

All three dated baseline fixtures passed the next-day equivalence check. The compact 2076 Northern Circuit fixture had 57,582 history records, 56,966 passport stamps, 2,448 fixtures and 3,600 matchday plans. Both resulting snapshots had digest `ED9F9AF797317BB388D5274FDA85A07079C636D633B4211BE61706DE3BE39FDD`. Passport restoration validates the same site, attendance, owner, receipt and uniqueness rules against pre-indexed records. A rejected batch cannot partially populate the passport collection.

A layered tifo uses the versioned workshop snapshot. Regional economic profiles and group closure/refounding use versioned continuity records. Loading an older campaign preserves its historical prices and ledgers. The packaged two-process route saves a paid booking and home result, exits, then opens Continue and advances into the next season in each interface language. [Gameplay cases](GAMEPLAY_SCENARIOS.md) · [Platform records](PLATFORM_VERIFICATION.md)
