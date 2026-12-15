# Campaign Save Format

## Phase 7.1 compatibility

The existing envelope carries additional event definitions and private history types. Event trigger values for returning supporters and group service append to the existing enum. Assembly minutes use the original organization and historical IDs. No imported roster, prior fixture, paid order or saved illustration is rewritten. Loading an older slot does not trigger a retrospective milestone. Old clients are not certified to load new event types.

[Return validation](../../src/Terrace.Persistence/JsonCampaignStore.StandReturn.cs) checks the source pair, previous answer, paid visits and consequence. [Service validation](../../src/Terrace.Persistence/JsonCampaignStore.GroupService.cs) reconstructs annual evidence and checks that charges and lessons match their receipts. [Private minutes](../../src/Terrace.Persistence/JsonCampaignStore.AssociationMinutes.cs) check ownership and chronology before UI indexing. Historical roster ranks are not fully reconstructible after subsequent changes. Both decision paths recheck current eligibility at selection.

## Current format

`JsonCampaignStore` currently reads versions 1 through 39. The writer picks the lowest applicable format for the data it must preserve. The outer slot may be JSON or gzip, and the loader detects the encoding from the file header.

| Format | Data requiring this version |
|---:|---|
| 39 | Explicit depot placement or work-and-care opening, including private member assessments when applicable |
| 38 | Personal away-day response and its settled consequences |
| 37 | Teaching from a witnessed historical match |
| 36 | Lapsed policy dispute |
| 35 | Personal post-match debrief |
| 34 | Vouching for a trainee |
| 33 | The first household bill has a date |
| 32 | Dated employment changes |
| 31 | Withdrawal of a solo display |
| 30 | Mirrored design layer |
| 29 | Identified or hidden layer |
| 28 | Personal group duties, including attributed away bookings, signed issues, council business and recorded member ballots |
| 27 | The two-tier Serrandia campaign, opted into its paired calendars by the founding inland season |
| 26 | Supporter identity, personal keepsake or a fan publication with a named editor |
| 25 | Explicit simulated country economy or a history record using the regional rules |
| 24 | A stand design layer with non-default rotation or transparency |
| 23 | A cancelled away matchday plan and its settlement |
| 22 | A headquarters fit-out |
| 21 | A recorded return to personal career activity |
| 20 | Banner restoration history |
| 19 | A headquarters decision |
| 18 | A printed fan publication |

The earlier rule selects version 17 when a group has arranged more than one visit or more than one hosted exchange over its career. These records must fall in different fixture calendar years, and at most one exchange of each kind per group may be pending. National friendlies retain their previous limits. Snapshots within the original lifetime limits continue to use version 16.

Version 16 adds `PersonalCareer.Commitments` for the dated effort and history of supporter relationships, applications, workshops, roles, assemblies, leadership bids and veteran mentoring. Personal Fan ID uses a credential with a personal-ledger payment and no sponsoring group. Version 15 careers have no recorded progression commitments when first loaded in version 16.

New saves use compact UTF-8 JSON. The writer streams to a separate file beside the requested destination and flushes it before replacement. The previous file stays readable while the new snapshot is being written. The loader also accepts existing indented JSON and Unicode byte-order marks.

Version 15 adds the individual supporter mode. Optional `PersonalCareer` stores the selected character, mode, life circumstances, activities and trip records. The existing ledger stores personal outgoings and pay against the character ID. A personal passport stamp references a completed `PersonalTripId`. Group stamps keep their original organization and matchday plan references. Earlier campaigns have no personal career until one begins.

Version 14 adds a regional economy. Optional `EconomicCrises` store the depot funding dispute, locality, staged dates and historical records, response, hearing result, and recovery. The loader verifies the chronology and links, including the mutual aid transaction. Older saves have ordinary economic rates until a scenario starts. Existing paid plans retain their original amounts.

Version 13 adds club institutions. Optional `ClubTransitions` store the ownership timeline, supporter credentials, separate federation review, and boycott decisions with their results. The loader validates referenced clubs, organizers, characters, fixtures, dates, fees and historical records. Earlier saves load with no active ownership or regulatory case.

Version 12 adds world geography. `Countries`, `Cities`, and `Venues` store geographic identities and links. Clubs can name their home venue. Fixtures can name a location and a special fixture kind. Passport stamps copy the country at the time of attendance. `InternationalPrograms` connects the organizer, optional foreign partner, fixture, payment, and resolved attendance. Earlier saves retain their old location labels and passport details. The original fixture JSON omits new fields when they have their defaults.

Version 11 adds supporter community events. `CommunityEvents` stores the commitments, their ordinary or restricted payment links, date, place, actual participants, and outcome. `Collectibles` links the earned asset to its resolved event and acquisition record. `PlayerTierEntries` stores the selected tier separately from authoritative records and ratings. Earlier saves load without community events, collectibles, or authored tier entries.

Version 10 adds chants. `ChantPlans` links each paid rehearsal to a fixture and attendance plan. It stores the chosen motif, copied cost, rehearsal window and voice requirement, payment and confirmation records, and the resolved performance with its roster, crowd intensity, and any tradition record. The loader checks the payment, attendance, and history links. Earlier saves preserve their existing attendance and gain no retroactive performances.

Version 9 adds three lists and optional club grounds. `StandDesigns` stores the owner and an ordered set of revisions with their copied sector, geometry, layers, and historical records. A designed choreography carries its revision and the terms copied on confirmation, including the projected quality at that point. Its outcome includes the actual quality. `Banners` records fixed creation details with their ledger link, status, bookings, wear, appearances, and provenance. `PassportStamps` links the supporter, organization, fixture, and ground to the matchday plan and its attendance record.

Design references, banner provenance, and passport attendance links are validated on load. Versions 1–8 remain readable without new assets or retroactive stamps. Older plans still earn stamps when they resolve in this version. A missing ground uses the host club's ground label and city.

Version 8 is version 7 plus regional branches and financial oversight:

- Optional fields on existing records: `Organizations[].Locality` and `Organizations[].Seat`, and `Characters[].Locality`. A missing locality means the club's city.
- `RegionalBranches`: ID, founding organization (`ParentId`), branch organization, site ID, locality, venue, founding date and history ID, autonomy, autonomy changes, re-designation requests (fund, from/to purpose, granted, consent, required, withheld, history ID), refused independence proposals, the split once it happened (date, kind, settlement, former name, local support and requirement, headquarters' consent and requirement, settled amount, repayment obligation ID, history ID), and provenance. The branch itself is an ordinary entry in `Organizations`.
- `BranchFoundingAttempts`: proposals that did not go ahead (founding organization, site, proposed leader, autonomy, date, founders and requirement, consent and requirement, history ID).
- `RestrictedFunds`: ID, holder, purpose, source (`Allocation` or `Fundraising`), grantor, creation date, movements (date, kind, positive amount, description, ledger transaction ID, history ID, expense ID, original purpose on credits), re-designations, and closing date. Restricted balances are not part of `Cash`.
- `ExpensePayments`: organization, catalog expense, date, amount, source, fund, off-purpose flag, transaction ID, history ID.
- `FinancialReviews`: ID, reviewing organization, date, treasurer, findings (fund, holder, transaction ID, amount, established), history ID.

Version 8 load rules (any violation rejects the whole load with `InvalidDataException`):

- A branch link must have a unique ID; join two different existing organizations that support the same club; be the only link of its branch organization and the only link of its founder at that site; use known autonomy and settlement values; and record each request and refused proposal with an answer that matches its counts. A split requires the branch members' backing, a kind that matches headquarters' consent, and a repayment obligation exactly when unspent money was kept to be repaid. That obligation must exist as an `Obligation` from the branch to its founder.
- A fund must have a unique ID and an existing holder. It has a grantor exactly when it is an allocation, and that grantor must be a different existing organization. Movements must have known kinds and positive amounts, match their ledger entries, and use unique transaction IDs. Credits retain their original purpose. A fund's balance must not be negative, and a closed fund must be empty.
- An organization pays each catalog expense at most once. A payment from a fund must match a movement of that fund.
- A review must have a unique ID and an existing organization and treasurer. Each finding must match an off-purpose movement. A finding is established exactly when a treasurer was present. An organization cannot establish the same spend twice.
- A file declaring version 1-7 that contains any of these lists non-empty is rejected. Versions 1-7 load with none of them. Localities fall back to the club's city. No branch, fund, or Kalinovka pilot supporter is added to an older campaign. Re-saving writes version 8 with empty lists.

A branch in mid-disagreement (allocation, off-purpose spend, refused request) resumes after load with the same availability reasons and projections. Repeating a founding, allocation, payment, or request that is already recorded is rejected without drawing identifiers. A split reloads with both organizations, their records, and any open repayment obligation, and continues identically.

Version 7 is version 6 plus recruitment and governance state:

- `SupporterBackgrounds`: character, recruitment source, public record, stated motivation, background ties (`From`, `To`, trust, affinity, known flag), and provenance.
- `CharacterBeliefs`: character, dimension, value (−100..100), and whether it is declared.
- `MembershipCandidacies`: ID, organization, character, nomination date and history ID, the recorded recommendation (sponsor, date, history ID), refusals, waiver, status (`Open`, `Admitted`, `Declined`), who admitted, and the resolution date and history ID.
- `PolicyDisputes`: ID, organization, policy ID, title, labels and principles for both positions, belief dimension, raised date and history ID, declared stances (member, position, date), last consultation date, status, and the settled position, date, and history ID.
- `LeadershipDecisions`: ID, organization, cause, opened date and history ID, incumbent at opening, challenger, related dispute, failed attempts (approach, terms, date, history ID), and, once concluded, the outcome (kind, leader, approach, governance used, legitimacy, ballots, terms, disagreements with their voiced flag, date, history ID, and succession history ID).

The version number was raised so that builds which only read version 6 reject a version 7 save instead of silently dropping open bids, recorded sponsorship, stances, or an open leadership choice.

Version 7 load rules (any violation rejects the whole load with `InvalidDataException`):

- Backgrounds and beliefs must refer to existing characters; a character has at most one background and one belief per dimension; values stay within range and enums must be known.
- A candidacy must have a unique ID and refer to an existing organization and character. At most one bid per organization and character may be open, and an open bid requires that character to be a `Candidate` of that organization. A sponsor, waiving leader, or refusing member must be an existing character, and a member's refusal is recorded at most once. A resolved bid must have a resolution date consistent with the roster.
- A dispute must have a unique ID, an existing organization, known positions, and stances by existing characters, at most one per member. An organization has at most one open dispute and at most one dispute per policy. A dispute has a settled position and date exactly when it is settled.
- A leadership decision must have a unique ID and an existing organization; an organization has at most one open decision. An outcome's leader, ballots, terms, and disagreements must refer to existing characters, and its legitimacy must be within 0..100.
- A file declaring version 1-6 that contains any of these lists non-empty is rejected.
- Versions 1-6 load with none of them. Nothing is invented: roster, effective leader, pending events, dates, and ledger are kept exactly as saved, no backgrounds, beliefs, or ambition motive are added, and a saved `Candidate` without a bid can still be admitted or declined. Re-saving writes version 7 with empty lists.

Pending candidacies, recorded sponsorship and refusals, dispute stances, failed settlements, and an open leadership decision resume after load with the same availability reasons; repeating an already-recorded step after reload is rejected and adds no history.

Version 6 is version 5 plus the Relationship Iceberg:

- `RelationshipFacts`: statements, obligations, and grievances, each with ID, kind, `From`, optional `To`, description, recorded date, visibility (`Public`, `Parties`, `Private`), amount, due date, severity, source history ID, resolved and defaulted dates, and provenance.
- `HiddenMotives`: ID, holder character, organization, kind, public stance, private reality, start date, end date, and provenance.
- `InformationLeads`: ID, subject organization, topic, statement, basis kind and basis ID, both sources and their channels, surfacing order, implied trust/reliability/affinity, and provenance.
- `KnowledgeClaims`: ID, observer, subject, lead ID, topic, statement, learned date, status, and the ordered evidence list (date, method, finding, source, summary, history ID).
- Optional fields on existing records: `History[].RestrictedTo` (organization IDs), `TriggeredEvents[].CounterpartOrganizationId`, `EventDefinitions[].Choices[].RequiresCorroboratedTopic`, and `...Effects[].Days`.

The version number was raised so that builds which only read version 5 reject a version 6 save instead of silently dropping private knowledge, hidden state, or open debts.

Version 6 load rules (any violation rejects the whole load with `InvalidDataException`):

- A fact must have a unique ID, a known kind and visibility, an existing `From`, a `To` that is either absent or a different existing organization, a non-negative amount, a severity within 0..100, and a description. A grievance must have a `To`.
- A motive must have a unique ID and a known kind, and refer to an existing character and organization.
- A lead must have a unique ID, a known topic and basis, an existing subject and existing sources. Its basis ID must refer to an existing motive or fact, or be absent for basis `None`.
- A claim must have a unique ID, an existing observer and a different existing subject, and a lead about that same subject. It must have a known status, topic, and evidence. An observer holds at most one claim per lead.
- A triggered event's counterpart must be an existing organization other than the event's own.
- A file declaring version 1-5 that contains a non-empty `RelationshipFacts`, `HiddenMotives`, `InformationLeads`, or `KnowledgeClaims` list is rejected.
- Versions 1-5 load with none of them. Nothing is invented: no motives, leads, statements, or claims are added to an older campaign, and its history and organization edges are kept exactly as saved. Older `OrganizationRelationshipChanged` records state both sides' values. They are preserved, but rendered to players by their cause only, and each organization sees only its own edge. Re-saving writes version 6 with empty lists.

Version 5 is version 4 plus three lists:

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

Versions 1–11 remain readable. Missing geography and international programs load as empty. Missing community and chant lists load as empty. Missing branch, fund, payment, and review lists load as empty, and missing localities and seats as absent. Missing recruitment and governance lists load as empty. Missing iceberg lists load as empty, missing `RestrictedTo` as unrestricted (the type-based visibility policy applies), and missing counterparts, choice gates, and effect durations as absent. Missing `Choreographies`, `ChoreographyProposals`, and `OrganizationRelationships` fields load as empty. A missing `Seasons` field loads as no seasons. A missing `MatchdayPlans` field loads as no plans. Fields introduced in version 2 are optional at deserialization:

- Missing organization principles become empty; missing leader remains unset; missing confidence becomes 100.
- Missing character skills, memories, event definitions, and triggered events become empty.
- Missing provenance on static content defaults to `Unverified`; missing historical-event provenance defaults to `Simulated`.
- Missing identifier sequence initializes to zero.

Existing membership, finance, fixture, relationship, and historical records are retained. The loader rejects unknown format versions with `InvalidDataException`; it does not pretend an unsupported save loaded successfully.

## Deterministic continuation

The campaign seed and identifier sequence are authoritative save state. Generated simulation records and transactions draw IDs from this sequence. The current fixture score generator remains keyed by campaign seed and fixture ID. Tests compare uninterrupted and save/load-continuation histories, transactions, memories, relationships, events, balances, and fixture results. They also compare season state and projected standings, from a midseason save through to a single identical season completion. A save taken between an accepted joint choreography and its fixture continues to the same outcome, the same organization-relationship edges, and the same history, ledger, and identifier sequence as the uninterrupted campaign; a retried proposal or confirmation after reload is rejected without charging anyone. A save with corroborated claims, an evaded direct question, and an open advance continues after reload to the same missed repayment, grievance, ledger, relationship edges, and identifier sequence. A save with a pending advance request keeps its counterpart and its knowledge-gated choice.

## Historical limitations of version 2

Version 2 is an early JSON snapshot schema, not a general migration framework. It has no content-version fingerprint, corruption checksum, slots, autosave policy, or migration chain beyond the explicit version 1 defaults described above.

## Phase 7 · reading older careers

The current reader accepts older opening terms. A missing opening means the original part-time contract. The two optional contracts require format 39 and a valid initial deposit. A dated job change affects only subsequent work. Recalculate placement wages against the historical shift and date of qualification. A newly purchased household service has a private activation event. Earlier household budgets never acquire retroactive charges.

New openings record assessments on the first of a month only for paying roles. A statement stores the group, date, paying headcount and actual share. Reconcile it with that day's personal funds after wages, essential bills, outside help and any station shift. Verify the one combined organization payment at the dated local rate. A waiver has no debit. Branch transfers read the actual payment. Validation checks the saved statement and receipt pair. The pilot has no complete independent census of every past membership roster.

Debits for outside help and individual contributions have dated identifiers derived from the private career. They do not consume the public sequence. Event definitions embedded in saves must have distinct IDs and known triggers and effects. The tradition project must agree with the versioned content catalogue and with its restricted source, decision, payment, booking and outcome. Readers from older releases cannot be assumed to understand new event types even if an older writer format applies. Keep a pre-upgrade backup.

### Shift weeks and archive custody · 2c11fb7

The maximum supported format remains 39. `PersonalCareer.ShiftWeeksFrom` is omitted when null. Settlement sets it once on the first eligible household Monday from the first career anniversary onward. An older career starts at its next eligible settlement. The reader requires an eligible Monday between the first household bill and the current date. Reconstruct bills before this boundary without the prepared meal. A forecast may show the upcoming charge before the marker exists.

A branch reference derives from the existing resignation, service, affiliation and sponsor relationship. The saved recommendation and membership records remain authoritative. There is no transferable office or independent reference token.

`ValidateArchiveCustody` checks the versioned definition, one offer per owner, the original collectible, both gatherings and the ordered witness and learner IDs. Trigger, decision and outcome records are private to the owner. A facsimile requires one matching debit of 35 on the decision date. A lesson due 21 days later requires a dated success or loss. Success requires the corresponding skill. Filing and expiry have no lesson or charge. Missing, duplicate or orphaned custody evidence fails validation. Preserve earlier saves separately for older clients.

### Optional handouts and prepaid visits · f84ceb1, 8c6b4d1

* `FanzineIssue.Handout` is an optional fixture ID omitted when null. Older issues and archive-only runs have no scheduled audience. [LoadFanzines](../../src/Terrace.Persistence/JsonCampaignStore.Fanzines.cs) checks a unique appointment per organization and club fixture, 1–28 days after publication, linked to the printing record. Once due, it requires a result and exactly one group-private `FanzineDistributed` record on that date. Ordered references must match the issue, group, publication, fixture, relevant prior and current evidence and individual readers. An empty handout still needs its receipt. Extra or premature records fail validation.
* `FamilySundays` appends an activity kind. The one-hour booking carries a single personal debit of 20 and a private record. [ValidateFamilySundays](../../src/Terrace.Persistence/JsonCampaignStore.PersonalCareer.cs) rebuilds the next four Sunday dates, rejecting overlaps, unmatched charges and bookings before the first household bill. Each due date requires one three-hour `Family` activity with a deterministic record ID, private booking link and no payment ID. Ordinary family visits retain their individual debit of 5.

Neither change adds a separate save version. Older saves acquire no retroactive handouts or visits. Keep an earlier slot for older clients that may ignore handouts or reject the new activity kind.

### Private travel mandates · d3df976

The existing history stores optional `NpcRenewalBallot` and `NpcTravelBallot` records. [ValidateTravelMandates](../../src/Terrace.Persistence/JsonCampaignStore.TravelMandates.cs) checks the sole owning group, participating club, season close date, ordered references and election result. Unique voters each cast one vote and the winner must have a leading tally. Each election and its supporting evidence, either a prior renewal of confidence or two distinct departures over away places, can support only one mandate.

At most one `NpcTravelPledgeKept` or `NpcTravelPledgeMissed` record may refer to a ballot. It must name the same group and leader at a later season close in the same or following calendar year. Success requires a matching paid trip, result and full attendance with nobody left behind. A qualifying trip by the review date rules out a missed pledge. No new save version, stored reserve or retroactive ballot is required.

### Joint hosting

The existing private booking history stores ten references in order. These are meeting, organization, payment, season, learner, regular, away outcome and three previous story outcomes from most recent to oldest. The [loader](../../src/Terrace.Persistence/JsonCampaignStore.CommunityHosts.cs) checks the private owner, same season and group, paid visit, both travellers, mentor’s skill and the previous attendance pattern. A separate private NpcCommunityHostTrained record links the completed result and the two participants. A person cannot earn that skill twice through this route. Ordinary older bookings need no synthetic evidence. This change uses existing records and leaves the version negotiation intact.
