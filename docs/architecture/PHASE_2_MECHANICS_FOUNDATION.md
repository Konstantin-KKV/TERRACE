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

Coalition politics, faction splits, relationship decay, personal career mode, localization, and all later master-specification systems remain out of scope. A first slice of hidden information and rumours was added later; see [Relationship Iceberg](#relationship-iceberg-first-playable-milestone).

## Decisions and invariants

1. A relationship edge is directed. Updating A -> B never creates or edits B -> A.
2. Memories are appended, not replaced. Each record refers to a character and a durable historical event.
3. Members have at most one current organization in this pilot model. Former and expelled members remain represented in that organization's membership history/status map and cannot silently rejoin.
4. An organization with a leader must have that leader in its membership map. Succession selects an eligible current member; changing the leader never changes organization identity or finances.
5. Factions are derived from skill and membership role, so they cannot become stale persisted copies of the roster. These are working groups, not political consensus; political factions are derived separately from declared stances and authority (see [Recruitment, authority, factions, and a leadership decision](#recruitment-authority-factions-and-a-leadership-decision)).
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

## Leadership vacancies and succession

Verified by `LeadershipSuccessionTests` (11 cases) and `JsonCampaignStoreTests.Pending_player_vacancy_survives_save_reload_and_resolves_identically`:

- **One eligibility rule.** `CampaignSimulator.IsEligibleLeader` is the only leadership eligibility check: the character exists, supports the organization's club, and is a Regular, Active, Organizer, or Veteran member. Candidates and Inactive, Former, or Expelled members cannot lead.
- **One appointment path.** `SetLeaderCommand` and the `LeadershipSuccession` event consequence both call the same validated appointment. It sets leadership confidence to 70 and appends one `LeadershipSuccession` history record. The record links the successor and organization. Every current member and the successor get a memory of it. The event path also appends its usual `EventResolved` record. Organization ID and cash are unchanged.
- **Vacating office.** When a `ChangeMembershipStatusCommand` makes the current leader ineligible (Inactive, Former, Expelled), the `MembershipChanged` record is appended first. Then the office is vacated (leader cleared, confidence 0) with a `LeadershipVacated` record and memories. A state that already holds an ineligible leader (older save or state edited outside commands) is vacated the same way at the next daily leadership check. Earlier history is never edited.
- **Vacancy events.** On each simulated day, a vacant organization gets a `LeadershipVacancyDetected` history record and a `leadership-crisis` event only if (a) at least one eligible successor exists and (b) no leadership-crisis event is pending for it. Vacancies can recur after earlier crises were resolved. The one-time gate for confidence/retirement crises in organizations that still have a leader is unchanged. If no member is eligible, nothing is emitted, and the next eligible member triggers the vacancy event.
- **Choice availability.** `ChoiceUnavailableReason(eventId, choiceId)` returns null or a player-facing reason. Unavailable cases are: overdraw, a confidence consequence with no leader, and succession with no eligible candidate. `ResolveEvent` rejects an unavailable choice before any mutation (event, history, memories, cash, leader, and identifier sequence unchanged). The successor comes from the *current* eligible members (rank Organizer > Veteran > Active > Regular, then ID), not the trigger-time participant list. So a stale offer becomes valid again once someone is eligible.
- **NPC policy.** The NPC policy picks only from available choices and prefers `elect-successor` for leadership-crisis events. With no available choice, the event stays pending and suppresses duplicates. If an earlier appointment closes another vacancy in the same pass, the NPC policy skips the closed event.
- **Client.** The pending-decisions panel disables an unavailable choice and provides a reason in its tooltip. A headless Godot smoke test loaded a save with an inactive leader, advanced time, checked the disabled confidence choice and its tooltip text, then submitted `ResolveEventCommand` through the successor button and verified the saved appointment. Visual layout remains unverified.
- **Saves.** No persisted-format change. Pending vacancy events, vacant leadership, and the identifier sequence survive save/load, and play continues identically after a reload.

- **Composite choices.** The availability check walks a choice's effects in application order and tracks the projected cash and leader. Each succession picks the first candidate other than the projected leader, exactly as it is applied. A confidence effect is valid after an earlier succession in the same choice. If any step would fail, the whole choice is rejected before any mutation.
- **Stale vacancy events.** Any appointment (direct or event-driven) closes the organization's still-pending events whose `TriggeringHistoryId` is a `LeadershipVacancyDetected` record. Each closed event gets `ResolvedOn` set and `SelectedChoiceId` left null, with no other field changed. An `EventSuperseded` history record links the event, the organization, the original vacancy cause, and the appointment, and the event's participants get a memory of it. Closed events cannot be resolved later, they no longer block new vacancies, and the persisted format is unchanged.
- **Repeat override scope.** Only the built-in `leadership-crisis` definition can repeat after an earlier instance was resolved. Custom non-repeatable definitions with the leadership trigger keep their one-time behavior.

Not covered here: elections or negotiated succession, a player-chosen specific successor, crisis cooldown tuning, and the one-time gate for crises in led organizations. Pending leadership events not caused by a vacancy are not closed by an appointment.

## Fixture event targeting

Fixture-triggered events are evaluated only for organizations whose club is the fixture's home or away club, in ascending organization-ID order. Fixture-result memories already went only to members of those organizations. Dues events still target the credited organization, and leadership-crisis events target the affected organization. Verified by `SocialMechanicsTests.Fixture_events_and_memories_target_only_home_and_away_supporter_organizations` (home, away, and an unrelated club, each with an eligible organization).

Known limitations (separate tasks): `fixture-reflection` only changes a relationship when at least two active-or-higher members are eligible (in the pilot, North Stand Collective has one, Railway Terrace Group has two); the NPC policy now skips unavailable (including unaffordable) choices, so an overdrawing preferred choice no longer fails the advance (covered by the shared availability check, not by a dedicated finance test); balancing is unchanged.

## Relationship Iceberg: first playable milestone

This milestone covers master specification sections 29 (tiers), 30 (iceberg), 33 (fog of information), and 34 (hidden motives), within the Phase 2 scope of section 125. It extends the existing organization relationship, choreography, memory, history, and event systems. It does not replace them.

### Truth and knowledge

Two layers are kept apart in `Terrace.Core` (`RelationshipIceberg.cs`):

- **Truth.** `RelationshipFact` holds public statements, obligations, and grievances, each with a visibility (`Public`, `Parties`, `Private`). `HiddenMotive` holds a character's private motivation. `InformationLead` holds talk that circulates about an organization. A lead names two sources and a basis: a motive, a fact, or `None` for unfounded talk. A lead never stores whether it is true.
- **Knowledge.** `KnowledgeClaim` holds what one observer has grounds to believe. It records its source, status, and appended evidence. Claims belong to their observer and are never shown to, or used for, any other organization.

Corroboration reads the truth from the basis at the moment of the check. It does not copy truth into the claim. A basis that existed but has ended (a motive with `EndedOn`, a resolved fact) makes the claim `Outdated`.

### Tier policy (`RelationshipTierPolicy`, configurable)

The visible tier describes the observer's side, from what the observer knows. Inputs are kept separate and never merged into one score:

- the observer's own trust, affinity, and reliability toward the subject;
- completed joint displays in which both sides took part;
- known open grievances, with severity and age;
- missed repayments owed to the observer;
- corroborated claims, which shift the dimensions by the lead's implied amounts;
- an evidence count.

Rules are applied in order, and the first match wins. The thresholds are defaults and can be replaced through `CampaignSimulator.TierPolicy`.

| Tier | Rule (defaults) |
|---|---|
| Unknown | fewer than 2 pieces of evidence |
| F - Historical hostility | known open grievance of severity >= 50 that is at least 365 days old |
| E - Active conflict | trust <= -40, or known open grievance of severity >= 50 |
| D - Antipathy | any dimension <= -15, any known open grievance, or a missed repayment |
| S - Brotherhood | trust >= 70, affinity >= 70, reliability >= 60, and >= 3 partnerships |
| A - Strong alliance | trust >= 40, affinity >= 30, reliability >= 30, and >= 1 partnership |
| B - Sympathy | trust >= 5 and affinity >= 3 |
| C - Neutrality | otherwise |

Evidence: a shared home stand, the subject's known public statements, our own edge, each joint display, each visible declined proposal and open meeting, each known fact between the two, and each corroborated claim. Confidence is low without dealings of our own or with fewer than 4 pieces of evidence, moderate below 7, and high from 7.

**Why a tier can be uncertain.** The subject's own view of us (its edge toward us) is never an input, because it is private. Unconfirmed claims do not change the visible tier. Instead, the view reports which tier would apply if they held (`IfOpenClaimsHold`). A second source turns a true claim `Credible`, which then counts toward the tier. A contradiction makes it `Disputed`, and it then counts for nothing. Evidence therefore moves the tier in both directions, and the panel explains each move in `Reasons` and `Uncertainty`.

### Player actions

Only the selected organization can act. Every command validates in full and throws before any change, so a rejection leaves cash, ledger, history, claims, and the identifier sequence unchanged. Costs are fictional placeholders (`RelationshipIcebergPolicy`).

| Action | Cost / trade-off | Effect |
|---|---|---|
| Discreet inquiries | 30 units; once per subject per 7 days; private | Turns the next lead about the subject into an `Unconfirmed` claim naming its source. The `InquiryMade` record is restricted to the observer. Rejected when the contacts have nothing new. |
| Open meeting (trust building) | 50 units; once per pair per 14 days; public | Guest's trust/affinity toward host +6/+3; host's toward guest +2/+1. The `OpenMeetingHeld` record is public. It may provoke a request (see below). |
| Second source | 20 units; once per claim | A basis that holds gives `Credible`. No basis gives `Disputed`. An ended basis gives `Outdated`. |
| Ask directly | free; once per claim per 14 days | If the subject's trust in the observer is >= 10, it answers truthfully: `Confirmed`, `Disputed`, or `Outdated`. Otherwise it evades (`Inconclusive`), the claim does not change, and its trust in the observer falls by 3. Both sides see that the question was asked. |

The only way to reach `Confirmed` is a frank answer about a basis that currently holds. `Credible` requires agreement from an independent second source. `Disputed` requires a basis that does not exist. Settled claims (`Confirmed`, `Disputed`, `Outdated`) cannot be checked again.

### Hidden motive and the follow-up decision

The fictional pilot (`CampaignFactory.AddPilotIceberg`, fixed IDs, `Fictional` provenance) gives Railway Terrace Group's leader, Pavel Morozov, a `FinancialPressure` motive. The group also has a `Private` commitment of 700 units to an outside party. Its public statement says its treasury is healthy. The motive has two simulation effects:

1. **Request.** When an organization hosts Railway Terrace at an open meeting while the motive is active (the motive's holder is the current leader and an open private commitment exists), Railway Terrace asks the host for a 150-unit advance, repayable in 28 days. This happens once per pair. The request becomes an `advance-request` event for the host, with `CounterpartOrganizationId` set. Without the motive, no request is made.
2. **Repayment.** On the due date, the debtor repays if it can spare the amount. A debtor whose leader holds an active `FinancialPressure` motive can spare only its cash minus its open private commitments. Any other debtor can spare all its cash. In the pilot, Railway Terrace therefore misses the repayment. The obligation stays open with `DefaultedOn` set, the creditor records a grievance (severity 30), and the creditor's trust and reliability toward the debtor fall by 8 and 15, so the creditor's visible tier becomes D. If the motive has ended, the same advance is repaid, and the creditor's trust and reliability rise by 2 and 5. Each due obligation is processed once.

The decision offers *Decline* (their trust -2) and *Advance 150 units* (ledgered transfer, a `Parties` obligation, their trust/affinity +4/+2). *Provide 40 units of materials instead* (no debt, their trust/affinity +6/+4) is offered only when the decider holds a `Credible` or `Confirmed` claim on the `Finances` topic about the requester. The gate checks the decider's evidence, never the hidden truth. The decision panel shows the decider's own claims about the requester (`DecisionGrounds`). NPC organizations take the first offered choice, so they decline.

The pilot also seeds two unfounded leads. One is a merger rumour about Railway Terrace. The other, about North Stand Collective, is the claim a player controlling Railway Terrace can investigate. Both can stay unconfirmed or be disputed.

### Viewpoints and history visibility

- `ViewIceberg(observer, subject)` is a read-only projection. It covers public items above the surface (shared stand, principles, leader, public statements, joint displays, declined proposals, open meetings). It covers the observer's own items below the surface (its own edge, the facts it is party to, its claims with evidence and available checks). It also describes the subject's view of us using only observable behaviour (accepted or declined proposals, frank or evasive answers, repaid or missed debts).
- Switching the selected organization changes the observer. Claims, private records, and decision grounds of one organization never reach another. Public records (open meetings, displays, fixtures) are shared.
- `IsHistoryVisibleTo` applies explicit `RestrictedTo` first. Otherwise, public types (`CampaignStarted`, `FixtureResult`, `SeasonCompleted`, `ChoreographyOutcome`, `LeadershipSuccession`, `OpenMeetingHeld`) are visible to all. Every other record is visible only to the organizations it names or whose members it names. This applies unchanged to older saves.
- `OrganizationRelationshipChanged` records state both sides' values. They are never rewritten, but they are rendered by their cause only (`HistoryTextFor`).

### Client leak audit

- The *Organization relations* panel used to print "They regard us: trust/affinity/reliability", the other organization's private edge. It has been replaced by the *Relationship Iceberg* panel, which renders only `ViewIceberg`.
- *Historical records* used to list every record in the world, including other organizations' dues, internal decisions, and both sides' relationship values. It now lists `VisibleHistory(selected)`. Choreography and proposal texts go through the same filter (`HistoryText`).
- *Pending decisions* lists only offered choices and the decider's own grounds. Unavailable-choice tooltips and status/error messages come from validation that reads only the decider's state or public rules. The evasion message does not reveal the trust value.
- *Member and candidate profiles* show name, age, club, and membership status only. Motives are never rendered.
- The finance list shows only the selected organization's ledger entries. Transfers are recorded as one entry per side.
- The harness is a developer tool and remains omniscient. Its output is unchanged.

### Verification

The solution builds with zero warnings and errors, and all 111 automated tests pass. Coverage includes 16 `RelationshipIcebergTests`, four persistence tests, and three no-action harness comparisons with the pre-milestone baseline. Independent executable month, year, and season runs also matched the original outputs.

Independent headless Godot checks exercised the pilot through its regular controls. Inquiries surfaced an unconfirmed claim, corroboration changed the tier and unlocked material support, and a second organization's viewport, chronicle, and tooltips omitted the first organization's private evidence. An advance survived reload as a pending decision and then as a ledgered debt. Its missed repayment produced a grievance. A separate campaign chose materials instead and paid 40 units without taking on debt. A second-source check disputed the false rumor, and reloading preserved both claim statuses. Regression runs verified home and away controls at 1280 × 720, choreography cooperation and refusal, and pilot season completion. Final visual assessment remains pending.

### Known limitations

- One motive kind (`FinancialPressure`) has effects. The other `MotiveKind` values are declared for content, but no rules use them yet.
- Personal connections, cultural and ideological compatibility, and mutual interests (section 29) are not yet tier inputs. Character relationships stay separate from organization ties.
- There are no "deliberately misleading" sources and no decay of knowledge over time, other than `Outdated` found on checking.
- Repayment is automatic, including when the debtor is player-controlled. A missed debt is never retried or forgiven in this slice.
- An organization's own private commitments are not yet shown in its own panels.

## Recruitment, authority, factions, and a leadership decision

The second playable Phase 2 milestone. Rules live in `Terrace.Core/Governance.cs` (state) and `Terrace.Simulation/RecruitmentGovernance.cs` (a partial of `CampaignSimulator`; all numbers are constants in `GovernancePolicy`). The client only renders the simulation's views. Regional operations, splits, and expanded finance are later Phase 2 tasks.

### Truth and knowledge

- `SupporterBackground` gives an unaffiliated supporter a recruitment source, a public record, a stated motivation, and `BackgroundTie`s to members. A tie is marked known or unknown. Ties are not relationship edges until the supporter is nominated, so an untouched campaign is unchanged.
- `CharacterBelief` is a private view on one `BeliefDimension` (−100..100) with an `IsDeclared` flag. Only declared views, and stances given on record, are visible.
- A `HiddenMotive` of kind `PersonalAmbition` now has an effect: its holder secretly favours themself in leadership matters and stays "undecided" when consulted.
- Player-facing views (`ViewCandidacy`, `ViewGovernance`, `ViewLeadership`, `PreviewLeadershipVote`, `PreviewLeadershipSettlement`) use only known ties, declared stances, and the organization's own records. Real votes and real consent use the truth. A projection can therefore be wrong, and it says what it is based on.

### Candidate recruitment

1. **Learn.** `ViewCandidacy` states the admission rule for the organization's governance, the grounds the organization could plausibly know (source, public record, stated motivation, known ties, declared views relevant to an open dispute), and how each route stands.
2. **Nominate.** `NominateCandidateCommand` makes the supporter a `Candidate` and opens a `MembershipCandidacy`. Background ties become relationship edges at this point.
3. **Qualify** by one of three routes:

| Route | Requirement | Tradeoff |
|---|---|---|
| Recommendation | A member entitled to recommend must personally trust the candidate at 20 or more (their true tie). `SeekRecommendation` returns whether they agreed; a refusal is recorded and that member is not asked again. | On admission the recruit gains a gratitude tie (+25 trust, +10 affinity) to the sponsor, which counts toward the sponsor's authority and support. If the bid is later declined, the sponsor's trust in the leader falls by 8. |
| Trial matchday | A fixture of the organization's club is played after the nomination date. | Time, and an open bid in the meantime. |
| Waiver | A leader in office sets the rule aside. | Leadership confidence −10, and the leader's "Consistency with the rules" authority component falls by 3 per waiver. |

4. **Decide.** `AdmitCandidateCommand` is rejected until one route is satisfied. `DeclineCandidateCommand` is always available for an open bid and makes the supporter a former member, kept on record.

Who may recommend depends on governance: single leader, the leader only; collective council, the leader, organizers, and veterans; democratic, any regular member or above. On admission, a recruit with a declared view on the open dispute joins it on record, so admissions change the factions.

### Authority

`AuthorityOf` returns, for each voting member, a total and its labelled components: Standing (membership status), Participation (recorded matchday attendance), Achievements (significant memories), Regard of members (known ties toward them), Mentorship (recruits who owe them), Leadership ability (skills), and Consistency with the rules (waivers). Money and holding office are not components. Authority gives each member a voice weight (base 10) used where the governance model weighs voices.

### Policy disputes and dynamic factions

- `RaisePolicyQuestionCommand` opens one `PolicyDispute` at a time from `GovernancePolicy.PilotPolicies` (club-funded materials; open terrace admission). Members whose view is declared and at least 25 from neutral are put on record.
- `ConsultMembersCommand` (seven-day cooldown) asks the rest. A member who distrusts the leader stays silent; a privately ambitious member says "undecided"; others declare.
- A political faction is a group of members with the same declared position on the open dispute: two or more members, or a lone voice holding at least 25% of total authority weight. Each faction lists members, combined weight, figurehead (highest authority), and whether it includes the leader. With no open dispute there are no political factions.
- `WorldState.DeriveFactions` (skill and role groups) is unchanged and shown as "working groups". Each carries a note with how its members actually stand on the open question; it is never counted as a bloc.

### Leadership decision

A `LeadershipDecision` opens in one of two ways, both reachable through ordinary actions:

- **Challenge.** Each day, if the declared blocs opposing the leader's side outweigh the leader's side, the opposing figurehead challenges. This happens at most once per dispute.
- **Review.** `CallLeadershipReviewCommand` (28-day cooldown after a conclusion).

Eligible candidates are the eligible incumbent and the members the vacancy system would consider. The player then chooses an approach:

| Governance | Decide by office | Negotiate | Vote |
|---|---|---|---|
| Single leader | The leader names the outcome alone. | Members holding at least half of total authority weight must consent. | Not available while the office is filled; with a vacant office, senior members vote weighted by authority. |
| Collective council | Not available. | Two thirds of council seats (leader, organizers, veterans). | One vote per council seat. |
| Democratic | Not available. | A strict majority of voting members. | One member, one vote. |

- **Support** of a member for a candidate adds: standing for oneself (25, plus 35 if privately ambitious); half of trust and a quarter of affinity toward the candidate; the candidate's authority above base; ±30 for agreement or disagreement between the member's stance and the candidate's declared or committed position; and a share of confidence in a sitting leader.
- **Negotiation** offers `LeadershipSettlementTerms`: who leads, an optional commitment on the open dispute, and an optional organizer's role for an active member (+40 support from that member, +10 from members who trust them). A decider consents if the offer is at least as good as their best alternative contender. A refused settlement is recorded as a `LeadershipAttempt`, costs 5 confidence, and the same terms cannot be put again on the same day.
- **Vote** takes a ballot of at least two eligible candidates. Ties break by authority, then ID.
- Every approach ends in `Conclude`, which applies concessions (role, then policy: the dispute is settled and its principle added), then either appoints the winner through the existing `AppointLeader` (a real succession, recorded as `LeadershipSuccession`) or retains the leader. Legitimacy is the share of authority weight that backed the outcome, plus 10 for a vote or 5 for a negotiation; resulting leadership confidence is legitimacy clamped to 20..95. The outcome stores approach, governance, ballots, terms, legitimacy, and each `LeadershipDisagreement` with whether it was voiced. Members receive memories according to how they stood. Unvoiced dissent creates an unknown memory and an unknown −8 trust tie; voiced dissent is known. A member strongly opposed to a committed policy remains a recorded disagreement even after backing the leader.

A decision by office with little backing leaves low confidence, which the existing leadership-crisis trigger can pick up on a later day. Outcomes are computed from current state; no outcome is authored.

### Vacancy system, ordering, and identifiers

- Daily order is now: … leadership retirement/confidence checks; leadership challenges; NPC event choices; NPC leadership decisions.
- While a decision is open it owns the office: `SetLeader`, the `LeadershipSuccession` event effect, and the automatic vacancy check are rejected or skipped for that organization. If the leader becomes ineligible during an open decision, the office is vacant, "decide by office" becomes unavailable, and the decision concludes by negotiation or vote. Without an open decision the vacancy system behaves exactly as before.
- Organizations the player does not control conclude an open decision themselves (single leader keeps the office; otherwise up to three eligible candidates are put to a vote). They do not process candidacies in this slice.
- Identifiers are drawn only when something is recorded: nomination record and memories, then the candidacy ID; refusals and failed attempts draw only their history IDs. Rejected commands and previews draw nothing. Pilot society data uses fixed IDs and adds no members, edges, or history, so the three no-action harness baselines are byte-identical.

### Compatibility with Phase 1

- `RecruitMemberCommand` is unchanged and remains the Phase 1 direct path; existing Phase 1 tests and scenarios that use it still pass.
- **Incompatible, documented:** the client's "Recruit selected supporter" button is replaced by the candidacy controls. `NominateCandidateCommand` now also opens a bid. `ChangeMembershipStatusCommand` rejects `Candidate` → `RegularMember` while a bid is open (use admission), and closes the bid as declined on `FormerMember`/`Expelled`. A candidate from an older save with no bid can still be admitted or declined, through the same commands, without a route.
- All new commands act only for the selected organization.

### Client and leak audit

`MainScene.Governance.cs` adds three sections: Recruitment (list of open bids and prospects, grounds, routes, and Nominate / Ask to vouch / Set the rule aside / Admit / Decline), Authority & factions (authority with components, dispute and stances, blocs, working groups, raise and consult), and Leadership decision (review, candidates, approach tradeoffs, settlement terms and ballot with live projections, record). Unavailable actions are disabled with the simulation's reason as tooltip.

- The client reads no beliefs, motives, or relationship edges for these sections; it shows only view records.
- Outcome records are restricted to the organization; public history shows only the `LeadershipSuccession` itself. Unvoiced disagreements are stored in the outcome but never rendered, and switching the selected organization shows neither another organization's bids, stances, projections, nor records.

### Verification

The solution builds with zero warnings and errors, and all 132 automated tests pass (105 simulation, 27 persistence). Coverage includes 18 `RecruitmentGovernanceTests`, three `RecruitmentGovernancePersistenceTests`, and the original no-action harness baselines. The nomination privacy test follows a candidate after moving to another organization. Independent executable month, year, and season runs matched the original outputs.

Independent Godot runs exercised nomination, blocked premature admission, recorded recommendations, and reloaded a pending bid. The resulting membership supported opposing factions, a consultation, and a leadership challenge. Separate runs resolved the challenge by a ballot and by a negotiated succession. The winner took office with the persisted legitimacy score. Reload preserved the ballot or settlement and the internal record, and switching organizations preserved the privacy of the tally and dissent. Regression checks passed for the Relationship Iceberg, home and away controls at 1280 × 720, and completion and reload of the pilot season. Final visual assessment remains pending.

### Known limitations

- Two pilot policies; one dispute at a time; a challenge fires at most once per dispute.
- Only the selected organization nominates and admits. NPC organizations do not recruit.
- A settlement can concede one policy position and one role. There are no multi-round counter-offers, coalitions between blocs, or splits.
- Beliefs do not drift, and authority has no decay.

## Regional branches, a split, and financial oversight (final scoped milestone)

### Scope

This milestone covers one fictional site, Kalinovka (venue: "the rail depot social club"), a locality distinct from the club's city. Three fictional local supporters are added to the pilot. Vera Antonova is the leader candidate, and she holds a declared independence belief of 55. Yuri Gromov holds a private independence belief of 15 and a tradition belief of 20. Timur Rakhimov holds a declared independence belief of -30 and has the Finance skill. The pilot adds no identifiers or records until the player acts, so the no-action harness baselines are unchanged.

### Founding

- `FoundBranchCommand` (selected organization only) needs:
  - at least 3 willing local founders, meaning local supporters with trust of at least 0 toward the proposed leader;
  - a proposed leader who is an eligible local founder;
  - consent from headquarters under its governance rule;
  - no existing branch of the same founder at that site.
- A failed proposal is recorded as a `BranchFoundingAttempt` and as a restricted history entry.
- When the founding succeeds:
  - The branch is a new ordinary `Organization` with a Democratic structure, its own `Locality` and `Seat`, and the same football club. A branch never changes club loyalty.
  - The leader becomes Organizer and is appointed through the existing leadership rules (confidence 70).
  - Any founders who were members of headquarters become `FormerMember` there, so the roster stays unique.
  - A public `BranchFounded` record is written.

### Autonomy and money

- Autonomy is either Supervised or SelfGoverning. Only headquarters can change it, and each change is recorded.
- Monthly remittance to headquarters is 50% of a supervised branch's monthly dues and 20% of a self-governing branch's. It is ledgered under "Branch remittance". If the branch's cash is short, the remittance is skipped.
- `AllocateBranchBudgetCommand` gives one of two choices, up to 1000:
  - an ordinary cash grant, ledgered under "Branch grant (ordinary cash)";
  - a restricted allocation to a purpose (away travel or local banner), held in a `RestrictedFund` outside `Cash`.
  A second allocation for the original purpose on the same day is rejected, including after re-designation and reload.
- `HoldFundraiserCommand` raises 15 per member into a restricted fundraising fund. An organization can run one fundraiser every 28 days.
- `PayBudgetExpenseCommand` pays a catalog expense (away coach 150, banner 80) either from cash or from a fund. Each organization can pay each expense only once. Fundraised money is always bound to its purpose. A supervised branch cannot spend an allocation for any other purpose. A self-governing branch can, and that spend is recorded only internally.

### Internal review

- `ConductFinancialReviewCommand` can be run once every 28 days.
- An off-purpose spend is established only if the reviewing organization has a member with the Finance skill to act as treasurer. Each spend is established only once.
- When headquarters establishes a branch's misuse, headquarters records a grievance of 25 and the organization relationship shifts. The branch leader's confidence falls by 10. Only the affected branch and headquarters see the specific finding. The reviewing organization keeps the complete report in its own records.
- When a branch establishes its own misuse, its leader's confidence falls by 5.

### Disagreement and split

- `RequestFundRedesignationCommand` asks headquarters to re-purpose an allocation. Headquarters members refuse if their tradition belief is 25 or higher and their trust in the branch leader is below 40. The refusal is recorded on the branch link.
- `ProposeBranchIndependenceCommand` chooses a settlement for unspent restricted money: `ReturnUnspent`, `RepayLater` (a 28-day obligation, settled by existing obligation repayment), or `KeepAsFinalGrant`.
  - The branch members back the proposal if their independence belief is at least 25, or at least 0 after a refused request.
  - Without that backing, the attempt is recorded and the leader's confidence falls by 10.
  - If headquarters consents to the terms, the split is **Negotiated**, with a positive relationship shift.
  - Otherwise it is **Contested**. Headquarters records a grievance of 30, plus 20 if the funds were kept, and the relationship worsens.
- In either case, a public `OrganizationSplit` record is written, and the branch is renamed "Kalinovka Supporters' Union". It keeps the same organization ID, roster, ledger, history, and club. Headquarters retains its own identity and records, and any settlement is entered in both books. The link closes and `BranchSplit` is set once, and play continues as either organization in the same world.

### Client

- The `MainScene.Branches.cs` file adds a "Regional branches" section with these controls:
  - founding: site, leader, and autonomy, with a live projection;
  - headquarters: autonomy and allocation, choosing ordinary cash or a restricted purpose;
  - branch: re-designation requests and a break-away proposal with the settlement choice and a projection.
- It also adds a "Budget & oversight" section with funds, commitments, reviews, payment-source buttons for each expense, fundraisers, and the review button.
- The balance label now reads "Ordinary cash".
- Unavailable actions are disabled, with the simulation's reason as a tooltip. The client reads only view records.

### Verification

The solution builds with zero warnings and errors, and all 148 automated tests pass (116 simulation, 32 persistence). Tests cover remittances, the two types of split, repayment, older saves, duplicate allocation after re-designation, and rejection of movements that lack a matching ledger entry. Independent executable month, year, and season runs matched the original outputs.

Independent headless Godot runs exercised founding, local leadership, HQ grants and restricted allocations, a rejected request, changing autonomy, using funds, an internal review with a treasurer, and both forms of independence. A negotiated split returned unspent allocations. A contested split released the unspent allocation, preserved restricted donations, and caused a grievance. Both organizations remained selectable after separation, and save/reload preserved each outcome exactly. The Phase 1 season, relationship inquiry and payment decisions, and the contested leadership vote passed again in Godot.

The fictional campaign satisfies the playable Phase 2 gate in section 125 of the master specification. Its working scenarios cover directed relationships and scoped knowledge, personal memories, authority, faction politics, candidate admission, a leadership decision, a branch and split, and traceable financial decisions. Final visual assessment remains pending.

### Known limitations and remaining Phase 2 depth

- There is one catalog site, and a founder can have only one branch there. Branches cannot merge or rejoin.
- NPC organizations never found branches, request re-designation, or propose independence.
- Headquarters answers through its members' consent rules; the player does not answer requests as headquarters.
- A remittance is skipped silently when cash is short. Donations are not drawn from members' personal money, because personal finances belong to Phase 5.
- Budgets are not planned across periods, and there is a single review per 28 days without sampling.
- Later phases: city infrastructure and locations, as well as macroeconomics, belong to Phase 4. Personal money and career belong to Phase 5.
