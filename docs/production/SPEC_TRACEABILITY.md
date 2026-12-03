# Specification Traceability Matrix (A-002)

Initial audit of every numbered section 1–143 in `docs/product/MASTER_SPECIFICATION.md` (section 0, the operating brief, is out of scope). One row per section.

- **Baseline:** commit 145db1c, inherited by codex/directive-2-baseline. Subsequent accepted deltas are in [development state](DEVELOPMENT_STATE.md).
- **Evidence:** Claude Code inspected the original specification, source, screens, tests and accepted phase records. Codex rechecked the matrix against numbered requirements and independently obtained the validation results in [development state](DEVELOPMENT_STATE.md). Test and Godot references elsewhere in the table identify available repository evidence. The checks were not repeated for each individual row.
- **Scope:** current gameplay centers on a fictional four-club pilot with two initial selectable supporter organizations. Pilot verification covers specific implemented routes.

## Legends

### Classification
| Code | Meaning |
|---|---|
| **VP** | Verified pilot. The pilot implements the behaviour, the repo has automated tests, and FEATURE_MATRIX records an independent Godot check. A Godot interaction check does not imply a visual review. |
| **PI** | Pilot implemented. The behaviour is playable or simulated for the pilot. Test evidence is thinner (for example, persistence tests only) or covers only part of the section. |
| **PA** | Partial. Some sub-requirements exist and others are missing. |
| **FD** | Foundation or infrastructure. The architectural requirement is met but carries no gameplay. |
| **DS** | Design only. Docs or concepts exist but nothing is implemented. |
| **AB** | Absent. |
| **PR** | Process or guardrail requirement. Evidence is docs or conduct. |
| **CN** | Constraint, met so far. A prohibition holds because the forbidden thing is absent. |
| **EX** | External. Depends on the owner, third parties, rights or the platform. |
| **DN** | Done. A one-off task is complete. |

### Maturity

M0 absent · M1 technical foundation · M2 functional isolated mechanic · M3 integrated pilot · M4 robust interconnected system · M5 content-complete and balanced production feature · M6 release quality with verified UX, performance, localization and applicable rights. A dash means gameplay maturity does not apply to the operating requirement.

### Next milestone

| Letter | Directive 2.0 milestone |
|---|---|
| A | Recovery and audit |
| B | Simulation hardening |
| C | Strategic depth |
| D | Art direction and visual foundation |
| E | Core interface production |
| F | Expanded interface production |
| G | Geographic and global expansion |
| H | Supporter culture expansion |
| I | Production readiness |
| J | Commercial release preparation |

### Evidence keys
**Docs**
- `D-GDD` = `docs/product/GAME_DESIGN_DOCUMENT.md`
- `D-FM` = `docs/product/FEATURE_MATRIX.md`
- `D-RM` = `docs/product/DEVELOPMENT_ROADMAP.md`
- `D-ODD` = `docs/product/OPEN_DESIGN_DECISIONS.md`
- `D-ARCH` = `docs/architecture/ARCHITECTURE.md` and `DOMAIN_MODEL.md`
- `D-SAVE` = `docs/architecture/SAVE_FORMAT.md`
- `D-P1`…`D-P5` = `docs/architecture/PHASE_1_VERTICAL_SLICE.md`, `PHASE_2_MECHANICS_FOUNDATION.md`, `PHASE_3_TERRACE_CULTURE.md`, `PHASE_4_WORLD_AND_INSTITUTIONS.md`, `PHASE_5_PERSONAL_CAREER.md`
- `D-ART` = `docs/design/ART_DIRECTION.md`, `REFERENCE_NOTES.md`, `FIRST_SCREEN_BRIEF.md`, `SCREEN_STRUCTURE.md`, `CAMPAIGN_SCREEN_PLAN.md`, `CONCEPT_06_REVIEW.md`
- `D-CON` = `docs/design/concepts/01-world-table`, `02-illustrated-city`, `03-character-table` (`.html` and `.png`), plus `04-relationship-tiers-iceberg.html`, `05-group-room-minutes.html`, `06-group-room-stand-plan.html`, `07-matchday-plan.html`
- `D-RIGHTS` = `docs/research/RIGHTS_AND_LICENSING.md`
- `D-QA` = `docs/qa/TEST_STRATEGY.md`
- `CL` = `CLAUDE.md`

**Source.** Folders: `src/Terrace.Core` = `Core/`, `src/Terrace.Simulation` = `Sim/`, `src/Terrace.Persistence` = `Per/`, `src/Terrace.Application` = `App/`.
| Key | Files |
|---|---|
| C-DOM | `Core/Domain.cs`, `Core/Identifiers.cs`, `Core/WorldState.cs` |
| C-SIM | `Sim/CampaignSimulator.cs`, `Sim/CampaignCommands.cs` |
| C-LG | `Sim/LeagueSeasons.cs` |
| C-MD | `Sim/MatchdayPlanning.cs` |
| C-GOV | `Core/Governance.cs`, `Sim/RecruitmentGovernance.cs` |
| C-ICE | `Core/RelationshipIceberg.cs`, `Sim/RelationshipIceberg.cs` |
| C-BR | `Core/Branches.cs`, `Sim/BranchesFinance.cs` |
| C-CHO | `Core/TerraceCulture.cs`, `Sim/Choreography.cs`, `Sim/StandDesigns.cs` |
| C-BAN | `Sim/Banners.cs` (types in `Core/TerraceCulture.cs`) |
| C-PP | `Sim/Passports.cs` |
| C-CH | `Core/SupporterChants.cs`, `Sim/SupporterChants.cs` |
| C-COM | `Core/SupporterCommunity.cs`, `Sim/SupporterCommunity.cs` |
| C-GEO | `Core/WorldGeography.cs`, `Sim/InternationalPrograms.cs` |
| C-INST | `Core/ClubInstitutions.cs`, `Sim/ClubInstitutions.cs` |
| C-ECO | `Core/RegionalEconomy.cs`, `Sim/RegionalEconomy.cs` |
| C-PC | `Core/PersonalCareer.cs`, `Sim/PersonalCareer.cs`, `Sim/PersonalProgression.cs` |
| C-APP | `App/CampaignFactory.cs` (pilot content, start 2026-07-01), `App/HeadlessCampaignRun.cs` |
| C-HAR | `tools/Terrace.SimulationHarness/Program.cs` (`--month`, `--year`, `--season`) |
| C-PER | `Per/JsonCampaignStore.cs` (format v16, reads v1–v15) and its partials `.Chants`, `.Community`, `.Geography`, `.TerraceCulture`, `.ClubInstitutions`, `.RegionalEconomy`, `.PersonalCareer` |

**Godot screens.** All are under `src/Terrace.Client/`. The shell is `MainScene.tscn` plus `MainScene.cs`, which handles time advance, save and load.
| Key | Files |
|---|---|
| S-GR | `MainScene.GroupRoom.cs` (Group Room / headquarters) |
| S-MP | `MainScene.MatchdayPlan.cs`, `TerracePlanView.cs` (matchday and ground plan) |
| S-GOV | `MainScene.Governance.cs` |
| S-REL | `MainScene.RelationshipDesign.cs` (Iceberg, relationships) |
| S-BR | `MainScene.Branches.cs` |
| S-TC | `MainScene.TerraceCulture.cs` (designs, banners, passports) |
| S-CH | `MainScene.Chants.cs` (includes generated audio) |
| S-COM | `MainScene.Community.cs` (events, collectibles, tier lists) |
| S-GEO | `MainScene.Geography.cs` |
| S-INST | `MainScene.Institutions.cs` |
| S-ECO | `MainScene.RegionalEconomy.cs` |
| S-PC | `MainScene.PersonalCareer.cs` |
| S-REC | `MainScene.CampaignRecords.cs` (history, evidence) |
| S-DES | `MainScene.CampaignDesign.cs` (workspace documents) |

**Tests.** Folders: `tests/Terrace.Simulation.Tests` = `ST/`, `tests/Terrace.Persistence.Tests` = `PT/`.
| Key | Files |
|---|---|
| T-SIM | `ST/CampaignSimulatorTests.cs`, `ST/SocialMechanicsTests.cs`, `ST/PlayerEventDecisionTests.cs` |
| T-LG | `ST/LeagueSeasonTests.cs`, `PT/SeasonPersistenceTests.cs` |
| T-MD | `ST/MatchdayPlanningTests.cs`, `PT/MatchdayPlanPersistenceTests.cs` |
| T-GOV | `ST/RecruitmentGovernanceTests.cs`, `ST/LeadershipSuccessionTests.cs`, `PT/RecruitmentGovernancePersistenceTests.cs` |
| T-ICE | `ST/RelationshipIcebergTests.cs`, `PT/RelationshipIcebergPersistenceTests.cs` |
| T-BR | `ST/BranchesFinanceTests.cs`, `PT/BranchesFinancePersistenceTests.cs` |
| T-CHO | `ST/ChoreographyTests.cs`, `ST/StandDesignReviewTests.cs`, `PT/ChoreographyPersistenceTests.cs`, `PT/TerraceCulturePersistenceTests.cs` |
| T-CH | `PT/ChantPersistenceTests.cs` |
| T-COM | `PT/CommunityEventPersistenceTests.cs` |
| T-GEO | `PT/GeographyPersistenceTests.cs` |
| T-INST | `PT/ClubInstitutionsPersistenceTests.cs` |
| T-ECO | `PT/RegionalEconomyPersistenceTests.cs` |
| T-PC | `PT/PersonalCareerPersistenceTests.cs`, `PT/PersonalProgressionPersistenceTests.cs` |
| T-SAVE | `PT/JsonCampaignStoreTests.cs`, `PT/LegacySaveShape.cs` |
| T-BASE | `ST/HarnessBaselineTests.cs` with `ST/Baselines/harness{month,year,season}.txt` |

**Externally reported evidence**
- `X-GODOT`: independent headless Godot checks recorded in D-FM. The repo contains no Godot test scripts, scenes or result logs for them.
- `X-VIS`: the historical feature matrix marks many visual checks pending. The Directive 2.0 intake includes the supplied eight-screen contact sheet and freshly reproduced Group Room and Matchday captures. See [development state](DEVELOPMENT_STATE.md).

**Test-placement note.** T-CH, T-COM, T-GEO, T-INST, T-ECO and T-PC (Phases 3–5) have no dedicated `Terrace.Simulation.Tests` file. Their behaviour assertions sit inside persistence test files. Coverage depth should be confirmed when Codex reviews the test run.

## Matrix

| § | Section | Class | Mat | Repository evidence | Outstanding acceptance gap | Next |
|---|---|---|---|---|---|---|
| 1 | Fundamental game concept | PA | M3 | D-GDD; the whole pilot (C-SIM, S-GR); no victory condition in code | Generational play, a legacy that outlives its founder, and open-ended multi-season play are not shown. The game is proven only for one fictional season | B |
| 2 | Product positioning | PA/CN | — | `CL` (Windows first, Linux where practical); no monetization code (met) | No Windows/Linux export preset or build verification in the repo; Steam is absent | J |
| 3 | Game design pillars | PR | — | D-GDD | FEATURE_MATRIX does not map features to pillars | A |
| 4 | Organization mode | PA | M3 | Org selection in C-APP and S-GR; leadership change in C-GOV, T-GOV (F-020); split-born movement in C-BR, T-BR (F-022) | No create, rebuild-dissolved or assume-another-org paths. No leadership change through retirement, legal or generational causes | C |
| 5 | Personal career mode | PI | M3 | C-PC, S-PC, T-PC (F-012); shared simulator | Start archetypes are limited. Education, family, health and reputation are shallow. Long-term career (retirement, leadership) is not run over years | C |
| 6 | Campaign continuity | PA | M2 | Append-only history (C-DOM); branch split keeps both orgs (T-BR); succession (T-GOV) | No dissolution, relegation or bankruptcy continuity. No switching organizations in org mode. No observer mode | B |
| 7 | Starting date and calendar | PA | M3 | Start 2026-07-01 (C-APP, D-ODD OD-03); daily stepping in C-SIM; `MainScene.cs` advances by days, to the next fixture or to a date; pending decisions halt advance (F-013) | No "next important event" control in the UI. Only one season is proven, not indefinite multi-season | B |
| 8 | Autonomous world | PA | M2 | Deterministic NPC event resolution (T-SIM `PlayerEventDecisionTests`); NPC leadership resolution (T-GOV) | NPC organizations do not recruit, split, merge, dissolve, reappear or branch ("NPC branches do not initiate", D-FM F-022). NPCs have no goals. No observer mode. No unattended 1–50-year runs | B |
| 9 | Simulation fidelity levels | AB | M0 | None | Fidelity tiers, dynamic promotion of relevant entities, profiling | B |
| 10 | Geographic scope | PA | M2 | C-GEO (countries, cities, venues with `DataProvenance`), T-GEO, S-GEO (F-029) | All content is fictional and hard-coded in C-APP. No real regions or divisions, and no content extensibility without engine changes | G |
| 11 | Football entities | PA | M2 | Typed IDs (`Core/Identifiers.cs`); club, fixture, season, country, city, venue and club-transition records | No region, association, cup, national-team entity, administration or historical supporter entity. No renames, relocations, mergers or stadium-change history | G |
| 12 | Football match simulation | PA | M3 | Seeded scores, standings and tie-breaks in C-LG and T-LG (F-003, F-015) | No promotion or relegation, cups, qualification, sporting crises, attendance modelling or procedural future seasons | G |
| 13 | Organization types | AB | M1 | Only the regional branch exists (C-BR) | No organization identity or type model, and identity cannot change over time | C |
| 14 | Organization creation | AB | M0 | Selection only (C-APP) | Creation flow with its fields and consequences (no instant prestige) | C |
| 15 | Organizational attributes | PA | M2 | Cash and governance in `Domain.cs`; legitimacy in C-GOV; organization relationships; no power score (met) | Most listed attributes are absent | C |
| 16 | Internal influence within a football club | PA | M2 | Several organizations share a stand (F-017, C-MD); boycott influence in `BoycottResult.Influence` (C-INST) | No veteran, youth, unaffiliated or official influence sources. No supporter elections | G |
| 17 | Individual characters | PA | M2 | `Character(BirthDate, ClubAffinity)`, localities (v8), backgrounds and beliefs (C-GOV), personal employment (C-PC) | No aging effects, nationality, languages, education, family or health for NPCs. Club and organization loyalty are not modelled. Characters cannot leave or return | C |
| 18 | Skills and personality | PA | M2 | `CharacterSkill` (6 values); skill factions (`OrganizationFactionKind`) | No category taxonomy and no personality traits. Qualities cannot be hidden until experienced | C |
| 19 | Individual relationships | PI | M3 | Directional `Relationship` trust and affinity, `BackgroundTie`, T-SIM (F-006 "Foundation only") | No relationship kinds (family, mentorship, obligation and so on). Ties do not survive organizational conflict | C |
| 20 | Personal memory | PI | M3 | `PersonalMemory` (C-DOM), T-SIM `SocialMechanicsTests` | Memories do not decay or strengthen, have limited influence on decisions, and are not promoted into collective history | C |
| 21 | Governance systems | PA | M3 | `GovernanceKind` covers 3 of 8: SingleLeader, CollectiveCouncil, Democratic. Office is separate from authority (F-019) | Missing: elders, informal hierarchy, coalition, founder-led, decentralized | C |
| 22 | Authority and legitimacy | VP | M3 | Authority from recorded conduct (C-GOV), T-GOV, S-GOV (F-019, F-020), X-GODOT | Only some of the listed sources are modelled. No cross-system proof that authority cannot be bought | C |
| 23 | Major decisions | PA | M3 | Leadership by office, negotiation or vote; policy disputes; branch founding (C-GOV, C-BR) | No general consult, coalition, delay or reconsider flow. Members cannot refuse on principle across decisions. No expulsions or mergers | C |
| 24 | Internal factions | VP | M3 | Stance-based blocs in C-GOV, T-GOV, S-GOV (F-019) | Only two pilot policies and one dispute per organization. Fragmentation and reform outcomes are missing | C |
| 25 | Recruitment | VP | M3 | `RecruitmentSource`, candidacy and routes in C-GOV, T-GOV (F-018), X-GODOT | Not every source is exercised. NPC organizations do not recruit | C |
| 26 | Membership lifecycle | PI | M3 | `MembershipStatus` has 9 of the listed 10 (C-DOM); transitions in T-SIM | The Returning status is missing. No evidence of non-linear role choice | C |
| 27 | Movement between organizations | PA | M3 | Group transfer in personal career (C-PC); collective split (C-BR) | NPC transfers, leaving culture, relocation and club changes are missing. Club loyalty is not separated from organization loyalty | C |
| 28 | Multilevel diplomacy | PA | M2 | Character `Relationship` plus `OrganizationRelationship` (C-DOM) | No club-wide supporter level, and the levels do not influence one another | C |
| 29 | Relationship tiers | VP | M3 | Configurable S–F/Unknown tiers from trust, affinity, reliability, obligations and grievances (C-ICE, T-ICE, F-010) | No cultural or ideological compatibility, mutual interests or personal-connection dimensions | C |
| 30 | Relationship iceberg | VP | M3 | C-ICE, T-ICE, S-REL, D-CON 04, X-GODOT | Visible tier and public/private split exist; full production evidence interaction remains open. Below-surface categories are limited | C |
| 31 | International cooperation | PI | M3 | Joint choreography proposals (F-017); exchange and visits (C-GEO, F-029); shared transport deal (C-ECO, F-031) | Most cooperation forms are missing. Cooperation does not decay when one-sided or after a broken promise | G |
| 32 | Historical rivalries | AB | M1 | Grievance fact kind only (C-ICE) | Persistent rivalries, generational transmission, reconciliation | C |
| 33 | Fog of information | PA | M3 | Claims, sources and evidence (C-ICE); T-ICE checks for hidden-truth leaks (D-QA) | No Outdated or Deliberately misleading states (deferred, D-RM) | C |
| 34 | Hidden motives | PI | M3 | `MotiveKind` and `HiddenMotive` (C-ICE); one financial-pressure motive has effects (T-ICE) | The other motive kinds have no effects | C |
| 35 | Betrayal and information conflicts | PA | M2 | Treasurer-led financial review (C-BR, F-023); contradicting evidence (C-ICE) | No leaks, false accusations or misconduct events. No suspension, mediation or expulsion responses | C |
| 36 | Multidimensional beliefs | PA | M2 | `BeliefDimension` (4 values), declared or hidden (C-GOV) | Most dimensions are missing. Official organizational positions are not separate from individual beliefs | C |
| 37 | Cultural authenticity | CN/AB | M1 | No protected-characteristic attributes in C-DOM (met, by static inspection) | No variation of culture by country, city or generation | C |
| 38 | Evolution of beliefs | AB | M0 | None | Belief change driven by events and relationships | C |
| 39 | Organizational principles | PA | M1 | Policy disputes stand in for principles (C-GOV) | No principle entity, violations or evolution | C |
| 40 | Matchday lifecycle | VP | M3 | C-MD, C-CHO, C-CH, C-BAN, T-MD, S-MP (F-014, F-016), X-GODOT | No ticket availability, media coverage, fatigue or reputation effects | E |
| 41 | Away travel | PA | M3 | Rail and charter travel (C-MD); international options (C-GEO); personal trips (C-PC) | No distance, visa, border, weather or accommodation factors. Travel achievements are tracked only through passports | H |
| 42 | Fan passport | VP | M3 | C-PP, S-TC, T-CHO (F-025), X-GODOT | No golden seasons or achievements. The artifact look is not visually verified | H |
| 43 | Choreography editor | PI | M3 | Layered elements, materials, revisions and estimates (C-CHO); S-TC, `TerracePlanView.cs`; T-CHO (F-011) | Sector geometry is still a grid. Preview polish and import of user graphics with moderation are missing. Not visually verified | H |
| 44 | Choreography quality | PI | M3 | Estimated quality feeds the matchday result (C-CHO, T-CHO) | Historical context and creative-skill factors are missing. The rule that a small display can matter more is not tested | H |
| 45 | Banner artifacts | VP | M3 | `BannerArtifact` with provenance (C-BAN), S-TC (F-024) | No damage, loss, restore or inherit states. No storage location. No disputed-possession events | H |
| 46 | Chants and music | VP | M3 | C-CH, S-CH (F-026); audio is game-generated, so licensing is met | Repertoire types are missing. No chant-leader or musician roles. Chants do not spread or revive | H |
| 47 | Stadium atmosphere | PA | M2 | Chant performance outcome plus synthesized audio (C-CH, S-CH) | No layered atmosphere model (acoustics, boycotts, away presence). No listening check | H |
| 48 | Financial realism | VP | M3 | `FinancialTransaction(Source, Destination)` (C-DOM); separate personal wallet (C-PC); F-007 | No explicit financial-conservation invariant test identified | C |
| 49 | Organizational income | PA | M3 | Dues, restricted fundraising, events (C-SIM, C-BR, C-COM) | No merchandise, publications, donations, infrastructure income or institutional income | C |
| 50 | Organizational expenses | PA | M3 | Travel, materials, banners, events, budget expenses (C-MD, C-BAN, C-BR) | No storage, infrastructure, legal or insurance costs | C |
| 51 | Personal finances | PI | M3 | Wallet and employment in C-PC, T-PC | NPC members' personal money does not affect participation | C |
| 52 | Accounting | PA | M3 | Ledger, categories, restricted funds, treasurer review (C-BR, T-BR, F-023) | No multi-period budget planning, cash-flow or historical reports, or misconduct with uncertainty | C |
| 53 | Macroeconomic environment | PI | M3 | Regional prices, dues and household income (C-ECO, T-ECO, S-ECO, F-031) | No inflation, exchange rates or configurable parameter files | C |
| 54 | City simulation | AB | M1 | Venues and the depot city exist only as data (C-GEO, C-ECO) | No city locations with gameplay functions | G |
| 55 | Organization-owned infrastructure | AB | M0 | None | Owned or rented assets with costs and benefits | C |
| 56 | Regional branches | VP | M3 | C-BR, S-BR, T-BR (F-021, F-022), X-GODOT | One fictional site only. No diaspora, multiple branches, mergers or NPC branches | C |
| 57 | Charity | PI | M3 | Charity events (C-COM, T-COM, S-COM, F-027) | Few categories. Reputation is not differentiated by audience. No evidence against a charity exploit | C |
| 58 | Cultural events | PI | M3 | Cultural events and collectibles (C-COM, F-027) | Event breadth is limited. Traditions do not grow out of events | C |
| 59 | Sports and training | PA | M1 | Supporter tournament only (C-COM) | No training, fatigue, injury, age or sports teams | C |
| 60 | Multisport supporter culture | AB | M0 | None | Fixtures and clubs are football-only | G |
| 61 | Club administrations | PA | M2 | Club response to boycott; licensing (C-INST) | Clubs are not autonomous actors. No negotiation over tickets, prices or permissions | G |
| 62 | Ownership changes | PI | M3 | Dated `ClubTransition` (C-INST, T-INST, S-INST, F-030) | No bankruptcy, rebranding, relocation, merger or restructuring | G |
| 63 | Boycotts and peaceful collective action | PI | M3 | `SupporterBoycott` and `BoycottResult` (C-INST, F-030) | No petitions or demonstrations. Duration, cooperation with other movements and member dissent are not modelled | G |
| 64 | Dynamic regulations | PA | M3 | ID eligibility and licence review (C-INST) | No data-driven, country-specific or historical regulation catalogue | G |
| 65 | Russian Fan ID | PI | M3 | Fictional identification rule and personal Fan ID (C-INST, C-PC; F-030, F-012) | The policy cannot evolve (reform, suspension, repeal). Real starting conditions need research | G |
| 66 | International football restrictions | PI | M2 | International licence independent of ID (C-INST) | No development paths. Starting conditions are not verified | G |
| 67 | National team supporter culture | PI | M3 | National match and country passports (C-GEO, T-GEO, F-029) | No national associations, tournaments or cross-club cooperation dynamics | G |
| 68 | Fan-owned football clubs | AB | M0 | None (the spec marks this late) | Whole feature | G |
| 69 | Abstract conflict simulation | AB/CN | M0 | No violence mechanics (met) | Abstract risk and consequence system | C |
| 70 | Legal status | AB | M0 | None | Legal state machine | C |
| 71 | Support and rehabilitation | AB | M0 | None | Funded support actions | C |
| 72 | Major world crises | PI | M3 | Depot crisis affects several systems (C-ECO, T-ECO, F-031) | One crisis type only | G |
| 73 | Media ecosystem | AB | M0 | None | Sources with credibility and audiences | H |
| 74 | Public communication | AB | M0 | None | Statements and audience reactions | H |
| 75 | Multidimensional reputation | AB | M1 | None | Reputation by audience | H |
| 76 | Tier-list framework | PI | M3 | `PlayerRankingKind` (2 kinds) (C-COM), S-COM (F-028) | No other categories or per-category semantic scales | H |
| 77 | Football player reputation | PA | M3 | `PlayerTier` has only S, A, B, C, D (C-COM); tiers owned by the organization | E, F and Unrated are missing. The one-tier-per-date rule and history preservation are not verified | H |
| 78 | Historical player reputation | AB | M0 | Fictional players only | No factors. Real assessments need research (J) | H |
| 79 | Ranking presentation | PA | M2 | Tier board in S-COM | No portraits, search, filter, annotations or archive view. X-VIS | D |
| 80 | Historical archive | VP | M3 | Append-only `HistoricalEvent` (C-DOM), S-REC (F-008) | No per-organization archive structure with filters. Growth is uncontrolled | B |
| 81 | Generational change | PA | M1 | Veteran mentoring in personal career (C-PC) | No generational modelling | C |
| 82 | Dynamic traditions | PI | M3 | Chant traditions (C-CH, F-026) | Only one kind of tradition. Traditions cannot disappear or be revived | H |
| 83 | Historical artifacts and collecting | PI | M3 | `SupporterCollectible` (C-COM); banner provenance (C-BAN) | No authenticity confidence, acquisition, museums or exhibitions | H |
| 84 | Historical eras | AB | M0 | None | Era-driven change | B |
| 85 | Critical visual requirement | DS | M1 | D-ART, `CONCEPT_06_REVIEW.md`; Godot screens exist (S-*) | The existing layouts and prototype need broader native production review against the exclusions | D |
| 86 | Creative references | PR | M1 | `REFERENCE_NOTES.md` | Principles are not yet traceable into screens | D |
| 87 | Three spatial layers | PA | M2 | D-CON 01–03; the headquarters layer is the Group Room in S-GR | The world and city layers do not exist as game spaces | D |
| 88 | Visual personality | DS | M1 | D-ART, D-CON | No approved style. Original portraits are missing | D |
| 89 | Anti-AI-slop requirements | DS | M1 | D-ART, `CONCEPT_06_REVIEW.md` | Some prior visual review, with production-wide acceptance outstanding | D |
| 90 | Visual hierarchy | DS | M1 | `SCREEN_STRUCTURE.md`, `CAMPAIGN_SCREEN_PLAN.md` | Not verified in-engine | D |
| 91 | Color and typography | DS | M1 | D-ART | No bundled fonts. Licences and Cyrillic support are unverified | D |
| 92 | Photography and illustration | AB | M0 | D-RIGHTS policy only | No assets. The four-way provenance distinction is not enforced | J |
| 93 | Figma | EX | — | No repo record that Figma access was checked | Record whether Figma access is available or not, as the spec requires | A |
| 94 | Visual concept approval | PA/EX | M2 | D-CON 01–03 (rendered PNGs), 04–07; `CONCEPT_06_REVIEW.md` | No recorded owner approval. The final direction is deferred (D-RM) | D |
| 95 | UI implementation requirements | PA | M2 | Real Godot controls (S-*); `project.godot` | Resolution checks at 1920×1080 and 1280×720 and UI scaling are missing. Search, filter and tooltips are sparse. Layouts are not localization-safe | E |
| 96 | Audio direction | PA | M1 | Synthesized chant audio (S-CH) | No ambient, UI or music categories | H |
| 97 | Dynamic stadium audio | PA | M2 | Generated audio reacts to chant outcome and tradition (S-CH) | No layered home, away and reaction architecture | H |
| 98 | Audio asset sources | CN | — | No external audio; zero budget (met) | Per-asset licence records when audio is added | J |
| 99 | Real-world football data | EX/AB | M0 | `DataProvenance` enum; all data fictional; D-RIGHTS | No rights review process has been run | J |
| 100 | Real organizations and fictional simulation | CN | — | Only fictional organizations (C-APP) | Verified-versus-fiction labelling in the UI | J |
| 101 | Real football players | CN | — | Only fictional players | Commercial rights review | J |
| 102 | Asset registry | AB | M0 | D-RIGHTS policy only; no registry file | Registry with all the fields the spec lists. Release gate | J |
| 103 | Technology stack | FD | M4 | `CL` (Godot 4.7.2 .NET, .NET 8.0.134), `Terrace.sln`, xUnit, C-HAR; SQLite deferred (D-ODD OD-05) | Document dependencies and setup in a root README | A |
| 104 | Architecture principles | FD | M4 | Godot-free Core and Simulation; headless C-HAR; D-ARCH | No automated check that the client holds no rules | A |
| 105 | Proposed repository structure | PA | M3 | Core, Simulation, Persistence, Application, Client; 2 test projects; harness | No root `README.md`, `content/`, `assets/` or `Terrace.Content`. Deviations are undocumented | A |
| 106 | Domain modules | PA | M2 | Modules exist as files across the assemblies | Boundaries are not explicit. Media, Infrastructure and Modding are absent | A |
| 107 | Domain identifiers | FD | M3 | `Core/Identifiers.cs` (F-001 "Not yet tested") | Transactions use `Guid` instead of a typed ID. No ID tests. No lifecycle rules | A |
| 108 | Simulation scheduling | PA | M3 | Daily loop in C-SIM; deterministic baselines (T-BASE) | The documented order is not tested. No invariant-check step. No selective subsystem updates | B |
| 109 | Decision architecture | FD | M3 | Command validation (C-SIM `CampaignCommands.cs`); bypass rejection (T-GOV) | NPC rule parity across all systems is not shown | A |
| 110 | Randomness and reproducibility | FD | M3 | Seeded world (C-APP); T-BASE; two identical harness runs (F-015) | The determinism scope (content and simulation versions) is not documented or saved | A |
| 111 | Social graph architecture | PA | M2 | Sparse relationship lists (C-DOM, C-ICE) | No group-level edges, history of changes or measurements | B |
| 112 | Event system | PA | M3 | `EventDefinition`, triggers, choices and effects in code (C-DOM, T-SIM) | Not data-driven. No localization keys, cooldown or recurrence | B |
| 113 | Historical storage | FD | M3 | Append-only events in the save (C-PER) | Growth is unmeasured and there is no growth policy | B |
| 114 | Persistence | PA | M3 | C-PER v16 reading v1–v15; version and reference checks raise `InvalidDataException`; T-SAVE, D-SAVE; save and load in `MainScene.cs` | No autosave, slots, metadata, content version or checksum corruption detection | I |
| 115 | Database architecture | PA | M1 | JSON saves; static content lives in C-APP code; D-ODD OD-05 | Reference, start, runtime, mod and asset data are not separated | G |
| 116 | Localization | AB | M0 | English literals in the simulation and client | Russian and English, keys, formatting, fallback, validation | I |
| 117 | Modding | AB | M0 | None | Versioned schemas and validation. Workshop is J | I |
| 118 | Performance goals | AB | M0 | No measurements | Baseline measurements and targets | I |
| 119 | Automated testing | PA | M3 | 27 test files (T-*), D-QA | Missing: aging, promotion and relegation, content validation, localization, mods, conservation. Phase 3–5 behaviour is tested only in persistence files | A |
| 120 | Long-term simulation testing | PA | M2 | C-HAR month, year and season; T-BASE | Baseline lacks longer horizons. B-001 adds 5, 10, 25 and 50-year diagnostics; save-size and broader scenario metrics remain open | B |
| 121 | Visual verification | PA | M2 | X-VIS, D-ART, native campaign captures | Systematic review of production screens in both locales, interaction states and supported resolutions | E |
| 122 | UI interaction testing | PA/EX | M2 | X-GODOT reported in D-FM | Legacy scripts were ephemeral at baseline; recurrent coverage across search, tooltips and keyboard remains incomplete | E |
| 123 | Phase 0 — Foundation and project definition | DN | M4 | D-RM Phase 0; docs set; D-CON | Keep up to date only | A |
| 124 | Phase 1 — First playable vertical slice | VP | M3 | F-002–F-017; D-P1; S-GR, S-MP, S-REC; T-MD, T-LG | Organizations can be selected but not created. Fictional rather than verified club data. X-VIS | A |
| 125 | Phase 2 — Social and organizational depth | VP | M3 | F-010, F-018–F-023; D-P2 | Items that D-RM defers (misleading sources, coalitions, NPC branches) | C |
| 126 | Phase 3 — Football culture | PI | M3 | F-011, F-024–F-028; D-P3 | Editor depth, layered audio, X-VIS | H |
| 127 | Phase 4 — World and institutions | PI | M3 | F-029–F-031; D-P4 | Political developments, regulation catalogue, more than one crisis | G |
| 128 | Phase 5 — Personal career mode | PI | M3 | F-012; D-P5; shared engine (C-PC) | Depth of section 5 and long-run behaviour | F |
| 129 | Phase 6 — Global content and commercial preparation | AB | M0 | D-RM "deferred" | All of it | G |
| 130 | Feature tracking | PA | — | D-FM (31 features) | Columns for description, dependencies, limitations and source files are missing. Statuses don't use the spec's vocabulary | A |
| 131 | Architectural decisions | PA | M1 | D-ODD entries; D-ARCH | No ADRs with alternatives and reconsideration conditions | A |
| 132 | Git safety | PR | — | `CL` rules; linear commit history | Ongoing, and not statically checkable | A |
| 133 | Dependency policy | PR | — | Minimal dependencies (test stack only) | No dependency decision log | A |
| 134 | Research policy | PR | — | `DataProvenance` (Verified, Fictional, Unverified, Simulated); fictional content | No research log of missing information | J |
| 135 | Agent honesty | PR | — | D-FM keeps visual and test status separate; this audit | Keep separating reported results from results run in the repo | A |
| 136 | Development efficiency | PR | — | Milestone cadence (D-RM) | None | A |
| 137 | Avoid architecture-first paralysis | PR/CN | — | Every phase shipped playable increments (D-RM) | None | A |
| 138 | What to do immediately | DN | — | Environment recorded in `CL` | Figma access check not recorded (see §93) | A |
| 139 | Create persistent project documentation | DN | — | All 11 required docs exist (`CL`, spec, D-GDD, D-FM, D-RM, D-ARCH, D-ART, D-RIGHTS, D-ODD, D-QA) | None | A |
| 140 | Establish the initial technical foundation | DN | M3 | C-DOM, C-SIM, C-PER, C-APP | Content validation is limited to load-time reference checks | I |
| 141 | Build a minimal executable simulation | DN | M4 | C-HAR, T-BASE | None | A |
| 142 | Explore visual direction | DN | M2 | D-CON 01 world, 02 city, 03 character (HTML and PNG) | Owner selection is not recorded (§94) | D |
| 143 | First checkpoint report | EX | — | No checkpoint report stored in the repo | Archive checkpoint and verification reports (for example under `docs/qa/`) | A |

## Headline findings
- Verified pilots are strongest in paid match commitments, organization governance, persistence and observer-specific evidence. Production-wide visual acceptance remains open (§121).
- Older Godot evidence is recorded in FEATURE_MATRIX. The current reproducible display and archive route is listed in the [development state](DEVELOPMENT_STATE.md).
- Infrastructure is absent for localization (§116), modding (§117), performance (§118), fidelity (§9) and full long-run scenario coverage (§120). B-001 measures the existing pilot across longer horizons.
- These systems are absent: media and reputation (§73–75), legal (§69–71), infrastructure and city (§54–55), and historical eras (§84).
- Milestone letters follow the Directive 2.0 roadmap.
