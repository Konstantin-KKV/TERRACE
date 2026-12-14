# TERRACE · Phase 6 master plan

Current Mac delivery and open gates appear at the end of this plan. [Task tracker](PHASE_6_TASK_TRACKER.md) · [Acceptance matrix](PHASE_6_ACCEPTANCE_MATRIX.md) · [Full-gallery integration](GALLERY_121_REVIEW.md) · [Earlier review and asset specifications](MAC_PHASE_6_REVIEW.md)

## Historical scope and audit · 13 December 2026

Continue dev/phase-6 from 412db58b04fca14f2f09fac66e47e19819e44fce. Preserve 93d77f9, all other refs, saves and original bundles. The prior functional slice is usable. Visual acceptance of the native shell, headquarters, council, editor and matchday was explicitly rejected. Earlier “pass” labels describe narrow functional tests only. This plan covers the entire 89-section directive plus the visual correction and continuous-execution protocol. Tracker and matrix rows are part of each brief. Current status lives in the tracker, never infer approval from a commit.

**Reference audit.** Both December 13 archive copies match the transferred originals. The 418-file Phase 5 handoff supersedes older Figma and kit work. Inspected the original review contact sheet and screenshots. Rendered the locked Vite project locally in isolated Chrome at 1920×1080 and navigated four EN routes. No browser state enters the game. See outputs/prototype-live, Before-rooms.jpg and Before-workshop.jpg, reference on left. Compare activities rather than fictitious names, balances or dates. The approved shell uses the width of the field, condensed headings, compact top navigation and a strong club marker. Native spends the left column on navigation. The room competes with a large pale form. Council participants sit in a detached row. Workshop lacks an editorial production strip and the proof is postage-sized. Matchday uses a static scene. Simply tinting the existing cards fails.

**Technical audit.** MainScene constructs a shared header, body and scrolling workspaces. CampaignDesign owns navigation, RoomEnvironment and GovernanceTable build the two spreads. StandDesignCanvas and StandSectionProof edit and preview real patterns. Earlier six-plate selector is preview-only. Preserve all deployed terms, versioned saves and domain validation. Keep Core, Simulation, Application, Persistence and Client separate. Use typed commands and observer-scoped presentation models. Each action needs eligibility, validation, explicit failure, persistence, cost and history where relevant. Profile refresh before refactoring. No second simulator, localStorage, invented metrics or screenshot backdrops. Registry PHASE_6_ASSETS.csv has 167 staged records including 110 indexed images. Originals, nested production libraries and known duplicates are indexed in outputs/Transfer-inventory.csv. Missing separate Phase 4 archive, incomplete Figma sync, unreviewed portraits, unresolved empty stadium plates, rights and unavailable non-Windows runtime remain limitations. No automatic release eligibility.

## Operating rules

Execution order is the ordered list below, subject to explicit dependencies. Do not expand presentation work past B04 before independent shared approval. Parallel read-only audit, tests and recovery are safe. Do not expand to secondary screens before the four rejected compositions are corrected. C means Codex directs, owns QA and commits. A means Antigravity implements within the named scope, with Codex fallback while quota is exhausted. Every brief inherits this contract: inspect sources and matrix, limit writes to the assigned files, preserve names and input routes, avoid Git, secrets, network changes and real saves in delegated work. Codex inspects diffs, compiles, runs original and new tests, exercises native controls, reviews images, rejects defects and commits accepted increments. Record new dependencies and reasons in all affected rows before reordering. Update state before pauses and bundle each stable checkpoint. No protected merge, release, external distribution, charge or force push.

## Mandatory coverage

E03 sequence: start/load → HQ → finances → fixture → council → propose → resolve → check resources → matchday prep → workshop → draw → edit layers → dimensions → materials → commit → participants → travel → advance → matchday → project paid art → resolve deployment → outcome → reconcile finance → archive → save, restart and reload. Repeat insufficient resources, rejection, cancellation, partial and failed cases. Verify historical snapshots after later changes.

J02 screens: headquarters, council, workshop, matchday planning, stadium, matchday outcome, iceberg, world map, career, roster, travel, passport, finance, museum, media, calendar, main menu, settings. All visual tasks require actual Godot screens in RU and EN at 1280×720, 1920×1080 and 2560×1440. Use full screen if Windows clamps the viewport. Include long names, large amounts, keyboard, pointer, scrolling, focus, dialogs, disabled, failure and empty states. No browser frame replaces a native result. Compare matched activities to the approved source, judge authenticity, legibility, composition and gameplay connections. No generic administrative panel wall, tiny controls or decorative false state. Keep originals separately. Review ZIPs target under 20 MB with at most six frames per sheet.

## Implementation briefs

Systems named without extensions refer to matching MainScene partials or classes in src. Route names resolve under tools/qa. New assets require provenance and an export allowlist. Each row's objective, dependency, owner, deliverable and acceptance are also indexed in the tracker and acceptance matrix.

### A01 · Freeze rejected baseline and audit sources

§1–10,85–89 · Codex · Requires -

**Scope** Git, production docs, outputs. Pin 412db58 and both archive digests. Separate domain passes from visual verdicts.

**Deliver** Recovery record. **Risk** Stale checkout.

### A02 · Render controlling reference

§11–14 · Codex · Requires A01

**Scope** Phase 5 zip, PhaseShell, original captures. Verify lock hashes, locally build and exercise the supplied prototype in isolated Chrome.

**Deliver** Live captures and two before sheets. **Risk** Different fixture and locale data.

### A03 · Protect production inputs

§11–14,70–72 · Antigravity · Requires A01

**Scope** TerraceKitArt, DesignKitPreview, PresentationAudio, prepare_phase6_library.ps1, asset registry. Pin kits, reject duplicate or corrupt entries, limit loading to internal features, audit every bundled file and license.

**Deliver** Registry and enforced packaging checks. **Risk** Rights, legacy kit and Figma gaps.

### A04 · Define campaign order and authority

§4–10,85–89 · Codex · Requires A02

**Scope** Four Phase 6 documents. Require unique IDs, prior dependencies, owners, evidence and recovery checkpoints.

**Deliver** Committed planning set. **Risk** Plan drift.

### B01 · Correct shell hierarchy

§15–23 · Antigravity · Requires A04

**Scope** MainScene.cs, CampaignDesign, TerraceDesign. Replace rail with horizontal club navigation, align identity, clock and active department, preserve shortcuts and scroll focus.

**Deliver** Native shell and paired captures. **Risk** Selector overflow.

### B02 · Set typography and surface system

§19–25 · Antigravity · Requires B01

**Scope** TerraceDesign, TerracePresentation, CampaignDesign, fonts. Condensed headings, Plex UI and numerical hierarchy. Dark graphite structure, deliberate paper exceptions, consistent gutters, control sizes and state contrast.

**Deliver** Shared tokens and specimens. **Risk** Cyrillic coverage.

### B03 · Complete interaction components

§23–25 · Antigravity · Requires B02

**Scope** TerracePresentation, component_laboratory, Localization. Reuse navigation, buttons, tabs, selection, filters, search, portraits, timeline, ledger, docs, status, markers, dialogs, hints, empty and error patterns.

**Deliver** Reusable controls and lab checks. **Risk** Hard-coded scene overrides.

### B04 · Enforce shared visual gate

§19–25,79–84,86 · Codex · Requires B03

**Scope** tools/qa, native captures, PhaseShell. Pair same-language captures and compare real PNG dimensions, chrome, type, space and legibility.

**Deliver** Signed review or defect list. **Risk** OS viewport clamp.

### C01 · Make HQ spatial

§26–28 · Antigravity · Requires B04

**Scope** RoomEnvironment, GroupRoom, RoomPriorities. Allocate room about three quarters of spread. Reanchor scene objects per plate, move detail behind actions and shrink decision stack.

**Deliver** Interactive room and compact journal. **Risk** Crop shifts anchors.

### C02 · Prove persistent progression

§26–29 · Antigravity · Requires C01

**Scope** Headquarters, RoomEnvironment, Simulation, JsonCampaignStore. Bind four scenes to tenancy and earned progression. Distinguish fit-out payment from completion, handle loss and rent risk.

**Deliver** Stage matrix and image comparisons. **Risk** Misleading earned items.

### C03 · Unify persistent identities

§29,56–59 · Antigravity · Requires B04

**Scope** SupporterIdentity, CareerBiography, OrganizationRegister, TerraceKitArt. Resolve portrait by stable character ID, respect provenance, reuse across views, neutral missing state.

**Deliver** Identity resolver and character sheet. **Risk** Uncleared likenesses.

### C04 · Compose the meeting

§30–31 · Antigravity · Requires C02 C03

**Scope** GovernanceTable, Governance, ResolutionMinutes. Seat participants in the room with names and declared positions. Integrate working agenda, compact paper and actions.

**Deliver** Council scenes and paired review. **Risk** Crowded meeting.

### C05 · Prove political consequences

§31–32 · Antigravity · Requires C04

**Scope** Governance, ResolutionMinutes, RecruitmentGovernanceTests, Persistence. Preserve relationship, preference, authority, rule, history and cash checks. Trace decision IDs to actions.

**Deliver** Decision ledger and evidence. **Risk** Conflating approval and execution.

### D01 · Audit and complete artwork persistence

§15–18,34,73–76 · Antigravity · Requires B04

**Scope** StandDesigns, StandTransform, StandDesignReviewTests, JsonCampaignStore. Retain IDs, order, visibility, transforms, colours, text, approved sources, undo history policy and immutable revisions.

**Deliver** Versioned model and tests. **Risk** Migration loss.

### D02 · Define physical constraints

§35–37 · Antigravity · Requires D01

**Scope** StandDesignCatalog, Application estimates, Persistence. Provenance-backed canvas, bleed, print bounds, sector dimensions and material units. Unknown values stay unknown.

**Deliver** Measurement contract and UI bindings. **Risk** Missing authoritative dimensions.

### D03 · Build workshop composition

§33–35 · Antigravity · Requires D02

**Scope** WorkshopEditing, StandDesignCanvas, StandTransform, TerraceCulture. Large continuous canvas, snap guides, zoom and handles, clear toolbar, thumbnail layer rail and adjacent live projection.

**Deliver** Editor and matched captures. **Risk** Canvas coordinate drift.

### D04 · Integrate graphical library

§33–36,70–72 · Antigravity · Requires D03 A03

**Scope** DesignArt, SupporterArt, WorkshopEditing, asset registry. Filter approved content, lazy thumbnails and illustrated material choices.

**Deliver** Picker and material illustrations. **Risk** Unsafe import or rights.

### D05 · Unify production funding

§36–37,62–63 · Antigravity · Requires D04 C05

**Scope** HomeOrder, WorkshopRoute, CashbookOpening, Simulation. Bind stock, requirements, participants, time, restrictions, estimate, approvals, commitments, payments and obligations to one service.

**Deliver** Production strip and receipts. **Risk** Rounding and stale quotes.

### D06 · Author venue geometry

§38–41 · Antigravity · Requires B04 A03

**Scope** StandSectionProof, MatchdaySectors, PhaseSixArt. Separate architecture, background, terraces and occlusion. Calibrate six fictional profiles, seat bounds, physical anchors and perspective individually.

**Deliver** Venue profiles and calibration sheet. **Risk** Baked spectators, absent clean layers.

### D07 · Render attendance and atmosphere

§38–42,44 · Antigravity · Requires D06

**Scope** Native stadium CanvasItems, MatchdayPlan, Application. Batch depth-aware crowd, flags, scarves, light, shadows and foreground from observable occupancy and conditions.

**Deliver** Layered renderer and performance captures. **Risk** Missing timelines and GPU load.

### D08 · Project actual paid artwork

§38–44 · Antigravity · Requires D05 D07

**Scope** StandSectionProof, WorkshopRevisionProof, MatchdayDisplayOutcome. Separate editable preview from frozen paid revision. Project through calibrated geometry and simulate incomplete cloth unfolding using recorded outcome.

**Deliver** Live renderer and outcome sheet. **Risk** Leaking current revisions.

### E01 · Integrate matchday timeline

§44–47 · Antigravity · Requires D08

**Scope** MatchClock, MatchdayPlan, MatchdaySectors, AwayDispatch. Bind preparation, arrivals, pre-match, deployment, progression, result and archive to commands and dates.

**Deliver** Matchday flow. **Risk** Stale plan after day change.

### E02 · Freeze historical outcomes

§46–47,73–76 · Antigravity · Requires E01

**Scope** MatchdayDisplayOutcome, ArchiveOutcomes, CampaignRecords, JsonCampaignStore. Use dated report and order IDs for finances, reputation, progression, attendance, relations, artwork and significance.

**Deliver** Immutable outcome record. **Risk** Insufficient old snapshots.

### E03 · Exercise full 25-step slice

§82–84 · Codex · Requires E02

**Scope** terrace_display_chain_route, assembly_table_route, matchday_pointer_route, save_slots_route. Run the ordered scenario in the master plan with real input and separate negative runs.

**Deliver** Scenario receipts, captures and defects. **Risk** Disconnected test fixtures.

### F01 · Enforce observer projections

§48–51 · Antigravity · Requires E03

**Scope** Application, RelationshipNetwork, RelationshipIcebergTests. Filter before UI, sorting, search, metadata and counts. Distinguish public, verified private, rumours and unknown with dated provenance.

**Deliver** Filtered projection and leak suite. **Risk** Indirect disclosure.

### F02 · Compose iceberg graph

§48–51 · Antigravity · Requires F01

**Scope** RelationshipDesign, RelationshipNetwork. Integrate pan, zoom, search, filters, date, source, confidence, strength, category, node and edge details plus clustering.

**Deliver** Interactive graph. **Risk** Node overlap.

### F03 · Verify geography

§52–55 · Antigravity · Requires F01

**Scope** Geography, VerifiedGroundDirectory, WorldAtlas, asset registry. Track boundary licenses and coordinate sources, omit unsupported precision, use neutral geometry.

**Deliver** Provenance table and geometry. **Risk** Unverified precision.

### F04 · Implement map exploration

§52–55 · Antigravity · Requires F03

**Scope** WorldAtlas, AtlasLayers, AwayDispatch. World to city drilldown, search, selection, clustering, filters and context for organizations, relationships, routes, history, competition and activity.

**Deliver** Layered map and captures. **Risk** Synthetic data mistaken for coverage.

### G01 · Present the player career

§56–58 · Antigravity · Requires F02

**Scope** PersonalCareer, CareerBiography, CareerDuties, CareerReceipt. Join biography, skills, experience, money, roles, trust, relationships, achievements, eligibility, decisions and calendar by person.

**Deliver** Career view. **Risk** Wrong organization scope.

### G02 · Support roster and recruitment

§59 · Antigravity · Requires G01

**Scope** OrganizationRegister, Governance, SupporterIntakeTests. Virtualize large cohorts, expose roles, filters, eligibility and candidate commands.

**Deliver** Roster and recruitment. **Risk** Portrait churn.

### G03 · Connect travel and passport

§60–61 · Antigravity · Requires F04 G02

**Scope** AwayDispatch, TicketArchive, Geography. Render destination, dates, capacity, passengers, costs, reservations and cancellations. Stamp completed events only.

**Deliver** Travel views and historical stamps. **Risk** Premature achievement.

### G04 · Reconcile organization finances

§62–63 · Antigravity · Requires G03

**Scope** CashbookOpening, PaymentPapers, RegionalEconomy, CashbookPaymentTests. Trace treasury, flows, commitments, recurring expenses, upcoming obligations and supported forecasts to ledger IDs.

**Deliver** Ledger and reconciliation log. **Risk** Double counting.

### H01 · Curate heritage

§64 · Antigravity · Requires G04 A03

**Scope** Museum, MuseumIntake, MuseumExhibitions, EditionArchive. Show provenance, dated objects, exhibitions and restoration tied to real records.

**Deliver** Museum. **Risk** Uncleared historic imagery.

### H02 · Publish supporter media

§65 · Antigravity · Requires H01

**Scope** Fanzines, EditionSheets, NewsDesk. Bind editorial choices, issue run, costs, effects and prior editions to stored data.

**Deliver** Media desk. **Risk** Static content drift.

### H03 · Make season calendar actionable

§66 · Antigravity · Requires G04

**Scope** DatedCalendar, SeasonDesk, MatchClock. Month, agenda and date navigation over scheduled events, conflicts and disabled actions.

**Deliver** Calendar. **Risk** Date boundary errors.

### H04 · Complete entry and settings

§67–68 · Antigravity · Requires H03

**Scope** StartScene, PresentationSettingsDialog, Localization. Neutral menu with actual slots and new, continue, load, settings and exit. Apply display, resolution, window mode, language, accessibility and audio.

**Deliver** Menu and settings. **Risk** Inaccessible display mode.

### H05 · Mix licensed audio

§69–72 · Antigravity · Requires H04 A03

**Scope** PresentationAudio, Chants, asset registry. Separate ambience and interaction feedback, volume, mute, transitions and procedural fallback.

**Deliver** Internal sound mix and rights record. **Risk** Unreviewed recordings.

### I01 · Qualify persistence

§73–76 · Antigravity · Requires H02 H05

**Scope** JsonCampaignStore, save summaries, migration fixtures. Protect staging, atomic replacement, cleanup, unknown version rejection, old slots and compact encoding across all additions.

**Deliver** Compatibility receipts. **Risk** Partial writes or unsupported schema.

### I02 · Profile actual workloads

§77 · Antigravity · Requires I01

**Scope** workspace_performance_route, TerraceKitArt, roster, graph, map and renderer. Measure startup, navigation, memory, frame times, save and load before and after focused caching, batching and virtualization.

**Deliver** Performance report and fixes. **Risk** Unrepresentative benchmarks.

### I03 · Prove long campaigns

§78 · Codex · Requires I02

**Scope** SimulationHarness, persistence, Long-horizon.csv. Repeat 1, 5, 10, 25 and 50 years with identical seeds, recurring fixtures and checkpoint loads.

**Deliver** Longitudinal report. **Risk** Pilot scope is limited.

### J01 · Run final regression

§79–84 · Codex · Requires I03

**Scope** Terrace.sln, all test projects, tools/qa. Execute all original and new cases, unaffected fallbacks and complete E03 after merge.

**Deliver** Raw results and issue list. **Risk** False positive from callbacks.

### J02 · Independently accept visual set

§79–86 · Codex · Requires J01

**Scope** 18 screen list and screenshot index. Compare live staged and fallback builds against latest reference at each resolution and language including negatives.

**Deliver** Verdicts, original PNGs, six-per-sheet maximum and review archives. **Risk** Mismatched states.

### J03 · Close defects and rerun

§84–86 · Antigravity · Requires J02

**Scope** Affected scenes, regression fixtures, acceptance ledger. Link defects to stable IDs, delegate minimal repairs, repeat dependent tests and comparisons.

**Deliver** Defect closure log. **Risk** Late scope creep.

### K01 · Build internal Windows release candidate

§70–72,85–89 · Antigravity · Requires J03 A03

**Scope** Godot export presets, windows_resource_pack, release allowlist. Build Windows .NET internal package with explicit content mode. Review dependencies, licenses and files offline.

**Deliver** Verified internal Windows build. **Risk** Export templates and permissions.

### K02 · Transfer and recover

§85–89 · Codex · Requires K01

**Scope** Git, four production documents, review archives. Record branch, build, commits, evidence, asset inventory, limitations, next phase and verified self-contained bundle.

**Deliver** Internal handoff only. **Risk** GitHub restriction.

### K03 · Publish authorized development refs when available

§8–9 · Codex · Requires K02

**Scope** github remote and branch manifests. Only after network policy changes, verify owner, visibility, history and dry-run. Preserve all refs and tags.

**Deliver** Publication receipt or documented 403. **Risk** External access restriction.

### B02 / B03 calibration amendment
The first six pairs expose a dominant paper column in the shared shell specimen. Calibrate the dark decision journal and workspace ratio on the existing HQ route before B04. Preserve inner choice states, focus and financial actions. This pilot does not accept C01 or authorize spreading the design to other screens.
### Workshop dependency clarification
Layer identity and visibility can be tested before the print extension. D02 and D03 use that tested subset of D01. Complete D01 acceptance requires a provenance round trip with D04. This avoids accepting external artwork before validating its source. Prototype GODOT_HANDOFF.md defines the 34 by 12 metre artwork, App.jsx defines the 30 cm bleed. Treat the latter as an outer allowance on each edge, separate from seat counts and material inventory.

## Mac continuation · 14 December 2026 · baseline e5e958d

The 104-section continuation extends all 46 briefs above. The verified migration at 981ab7f remains historical. Current authority is the rendered Product Design prototype followed by this audit, the Phase 5 handoff and the asset register. Sections 1–9 and 100–104 govern every row. The original task dependencies remain release gates. UI work and stress probes may run in parallel on established data contracts. A new review of a specific defect does not withdraw unrelated evidence.

| Sequence | Existing work | Continuation and dependencies |
|---|---|---|
| P0 A · §10–15 | B01–04 | Keep the two bands. Validate live resize, focus, RU/EN, disabled reasons and local scrolling on each following workspace. |
| P0 B · §16–25 | D06–07, A03 | Six surfaces, crowd separation, new figures, calibrated distance, lighting, cameras and plans before final judgement on the stand. |
| P0 C · §26–31 | D01–02, D05, D08, E01–03 | Use immutable revision and outcome. Project cloth, cards, flags, reflective surfaces and personal banners. Compare full, partial, missing and cancelled states and reload. Requires B for visual review. |
| P0 D · §32–39 | D01–05 | Editor layout and tools can proceed on B04. Check units, stock, holder and payment constraints. Final inspection shares B and C. |
| P1 E/F · §40–53,77 | C01–05, G01–02 | Keep the room, scale the roll, validate person continuity, mandates, eligibility and work time. |
| P1 G · §54–61 | F01–04, H03 | Scope knowledge before rendering. Prove dense navigation, aggregation, map and calendar return. |
| P1 H/I · §62–70 | E01–03, G03–04 | Match history, capacity constraints and travel settlement before financial filters and reconciliation. |
| P2 J/K · §71–82 | H01–05 | Filter the album, vary illustrative prints reproducibly, follow a real issue and recording, inspect slots, settings and audio. |
| P2 L · §83–99 | A03, I01–03, J01–03, K01–03 | Profile workloads early. Review provenance, long campaigns, input, rendered comparisons and export at integration. Native macOS build P6M01 supplements K01. Windows execution remains separate. |

The shared evidence set is the 36 reviewed frames, four rendered prototype routes, Phase 5 contact sheet and staged inventory. No local reference is release evidence. Revalidate visual differences at equal viewport and data. A successful export is not permission to distribute it.

### Integration after the 36-frame review · mac/phase-6

Continue from the tested code at 14ef0bc. All original 46 work items retain their identity. The Mac build supplements the original Windows target. C owns implementation on this branch. See [measurements](MAC_PHASE_6_MEASUREMENTS.md) and [the integration review](MAC_PHASE_6_REVIEW.md) for reproduction. Existing IDs and decisions remain authoritative.

1. For D06–08, retain receipts and the current set of camera and outcome captures. Review two neighboring rows, hands, printing, shade and occlusion at native scale per venue. Extend the twelve-person study with the specified independent prop and winter variants under A03. Verify against existing proof for each material. Never promote a background estimate to campaign data.
2. For F01–04 and I02, use the new paired warm-return measurements and profile first-load evidence indexing. Inspect toggles at fixed observer knowledge and 1,000 contacts. Verify the isolated slow frame on a second GPU. Additional map coverage depends on documented geometry. Do not extrapolate pilot data.
3. For C03, G01–02 and H01–03, extend photography beyond reserved intake slots, preserve keyed identities and check old/new articles, aged tickets and earned memorabilia in a longer active career. Keep missing portraits distinct and recorded spending authoritative.
4. For G03–04, compare price and adoption across domestic and regional campaigns before changing provisional fleet rates. Maintain the single-booking rule until a separate split-party model proves capacity, reimbursement and archive consistency.
5. For H05 and J01–03, obtain a listening review, native OS pointer path, independent editorial review and platform evidence. The internal Mac gate P6M01 closes only export, asset isolation, rendering and cross-process persistence. Windows K01 needs an actual Windows runtime. Confirm commercial rights separately. Keep Steam and public distribution out of scope.

## 15 December 2026 · full gallery addendum

This adds checks to the original 89 sections. Preserve the existing gates, save compatibility and observer boundaries. Start from mac/phase-6 at 15df0eb. The [121-frame inventory](GALLERY_121_REVIEW.md) records the inspected baseline. Keep the existing renderer, order service, full preview, council and network pages, fleet, ledger, passport and geographic catalogue.

1. D06–D08 and E01–E03. Improve depth, seasonal dress, posture and photographed stand masks. Test empty, sparse, full, blocked, failed, partially raised and withdrawn displays. Check material-dependent supports and motion against the actual frozen pattern.
2. D03–D05. Make layer selection, editing and cost accessible at minimum size, including after scrolling and undo. Capture eight live layers.
3. G01–G02. Make the individual identifiable throughout career transitions. F01–F04. Keep hidden relationships private while making the filtered 200-contact index usable. Test marker selection and location accuracy at multiple zoom levels.
4. C01–C05, G03–G04, H01–H05. Preserve roster and finance scaling. Review repeated pages, dated artefacts, character variation, uncomfortable scroll lengths and remaining game actions against the earlier briefs.
5. I01–K03 and P6M01. Exercise saved campaigns and version migration, rerun native paths and inspect changed states in both languages. Continue tracking external asset clearance, platform checks and independent sign-off separately. No public release.

### Implementation after the full-gallery addendum

The [integration findings](GALLERY_121_REVIEW.md) supersede earlier references to the twelve-pose limit, 264 reserved portrait cells, coach-only fleet options and page-only network totals. Keep the 46 original IDs and P6M01. The client code for this internal review is 7adbc03. Control census and portable verification additions follow at 5521f68 and c89d62f.

| Priority | Implemented and exercised | Remaining acceptance work |
|---|---|---|
| 1–2 · D06–08 E01–03 | 36 audience poses, six plate masks, depth and seasonal variation, grips, shared surfaces and material studies. Full, partial, missing and withdrawn states remain distinct after restart. | Review hand contact, cadence and dense repeated poses independently. Retain the requested separate venue layers and cleared material scans in A03. |
| 3 · D03–05 | Pinned live editing, revision navigation, visible layer proof, costs and full-window rehearsal. | Review long captions and nested compact drawers with native desktop input. Keep the 125% overlay regression. |
| 4–6 · C03 G01–02 F01–04 | Personal sources and return, searchable contacts, 200-person roster, observer-safe 200 and 1,000 organization cases, centre-to-centre atlas. | Check generated person matching independently, secure dated geographic geometry and verify regional labels before widening beyond the pilot. |
| 7–9 · G03–04 H01–05 | Paged books, signed totals, earliest and latest receipts, personal publication, dated exhibits, reserved portraits, cheaper combined bookings and refunds. | Assess adoption against live careers and cross-role succession. Historical imagery and audio still need clearance and editorial review. Preserve existing receipts and IDs. |
| 10 · I01–K03 P6M01 | Automated suites, long simulation, profiling, bilingual native matrix, visual comparisons, Mac application and Windows transfer manifest. | See the updated matrix for platform scope. Keep independent visual, listening and licensing gates open. No Steam or external test distribution. |

When the editorial and platform gates can be exercised, use the same saves and the 28 comparison topics. Prioritize a matched camera review of empty, sparse, full and blocked ends before accepting additional pose or projection changes. Measure the cold workshop frame separately from warm transitions on a second machine. A regression must reopen its original task ID.

### Internal closure and transition

Use the [closure boundary](PHASE_6_ACCEPTANCE_MATRIX.md) and [initialization measurements](MAC_PHASE_6_MEASUREMENTS.md) for the final 6.x review. Preserve the accepted navigation, screens, simulation, asset rules and versioned saves. Continue with playable career depth and the changing world. The original product specification §129 remains in scope for later content and release work. The owner has explicitly separated runtime hardware, wider geographic scope, independent audio, rights and unavailable services from the internal gate. Do not use this decision as clearance for distribution.
