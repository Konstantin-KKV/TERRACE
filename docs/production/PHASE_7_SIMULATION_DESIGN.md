# Phase 7 · authoritative simulation design

At de413da the opening example in the architecture overview is historical. CampaignSimulator.AdvanceTo is authoritative. Terrace.Core stores IDs, world records and immutable terms. Terrace.Application creates campaigns and connects use cases. Terrace.Simulation executes player and NPC rules. Terrace.Persistence validates linked JSON receipts. Terrace.Client supplies Godot input, localization, projections and rendering. Both modes use one clock. Scenario inputs and names are fictional.

## Ordered dispatch

1. Set the date. On the first crossed day resume eligible older calendars. Admit scheduled intakes before recruitment, institutions and regional adjustments. Review applications. On Monday process wages for actual days served, then household obligations.
2. Resolve fixtures for that date. File results, group allocations, introductions and duties, personal tickets and reserved away days, choreography, banners, chants, international programs, boycotts and fixture triggers. Use the same on-day eligibility for previews and paid settlement.
3. After the last fixture, close eligible seasons, review witnessed meetings and capacity exclusions, generate calendars, then schedule exchanges and gatherings. Scheduled participation and actual attendance are separate records.
4. On day one of a month, process groups by stable ID, dues, operating costs and due-related events before branch remittance and split consideration. Settle dated inter-group obligations, rent, gatherings and museum correspondence.
5. Check leadership crises and challenges, resolve autonomous agendas and succession, process continuity and plan NPC matchdays. An interrupt may return only a completely settled date. Explicit advance stays available.
6. A query consumes no IDs, mutates no history and exposes only observer-visible information. Use exact source records and the existing deterministic generator. Never reconstruct former terms from a current tariff or skill. Add one idempotent entry for a real consequence. Bound decision inputs by relevant member, trigger and time window. Preserve the full history on disk.

Nearby participants can be evaluated on their due fixture. Monthly and seasonal systems own infrequent review. Distant regions currently share the scheduler. Reduced-detail promotion must retain identity, obligations, pending decisions and immutable outcomes. No arbitrary resampling when the player opens a map.

## Decisions and migration

Use stable IDs, check requirements and commitments on command, then settle once. On load validate identity, dates, source visibility, account, terms and outcome. Missing optional fields in older formats mean the feature was absent. Reject unknown critical content explicitly. Change the schema when prior clients would lose meaningful state. Preserve old event definition snapshots. Provide both locales and negative tests for authoring changes.

**Product decision pending.** The original specification §§5–6 and 81 allows retirement, mentoring and continuing a world. No compulsory death, automatic transfer of the controlled person or irreversible campaign end is approved. Keep existing voluntary retirement and return. A future successor needs explicit consent, a dated identity boundary, separate earnings, no private knowledge transfer by default and continuity of the old career journal.

For new content use a stable, unique definition, a real domain trigger, eligibility and cooldown, replay-safe funding and documented follow-up. Supply localized text, source links, a negative condition, an unresolved save and a completed save. New organizations need a fictional or sourced provenance, valid club and location references, opening memberships and a balanced ledger. A tradition needs dated successful precedents. Validate links before adding a campaign to the playable catalogue.
