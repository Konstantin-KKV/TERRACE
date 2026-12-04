# Campaign requirement matrix

| Directive 4 sections | Review evidence |
|---|---|
| 1–20 · scope, archives, collaboration and baseline | [Campaign report](DIRECTIVE_4_PROGRESS.md), [baseline](../qa/BASELINE_RESULTS.md), [kit audit](../design/ASSET_USAGE_MATRIX.md) |
| 21–50 · art direction and components | [Visual review](../design/VISUAL_REVIEW.md), [laboratory](../design/COMPONENT_LIBRARY.md) |
| 51–75 · headquarters, matches, council and relationships | [Screen workflows](../design/SCREEN_WORKFLOWS.md), [interaction checks](../design/SCREEN_ACCEPTANCE_MATRIX.md) |
| 76–91 · world and personal career | [World, league and career checks](../qa/GAMEPLAY_SCENARIOS.md), [atlas](../design/SCREEN_ATLAS.md) |
| 92–109 · workshop, museum, publication, travel and calendar | [Workflows](../design/SCREEN_WORKFLOWS.md), [acceptance](../design/SCREEN_ACCEPTANCE_MATRIX.md) |
| 110–124 · autonomy, events and economics | [Scenario evidence](../qa/GAMEPLAY_SCENARIOS.md), [known limits](KNOWN_ISSUES.md) |
| 125–140 · architecture, sound, performance, accessibility and export | [Performance](../qa/PERFORMANCE_REPORT.md), [save validation](../qa/SAVE_COMPATIBILITY.md), [release allowlist](../assets/RUNTIME_EXPORT_ALLOWLIST.json) |
| 141–158 · screens, input, languages, regression and platforms | [31 work areas](../design/SCREEN_WORKFLOWS.md), [runtime matrix](../qa/REGRESSION_MATRIX.md), [platforms](../qa/PLATFORM_VERIFICATION.md) |
| 159–171 · delivery, review and continuity | [Handoff](HANDOFF.md), [readiness assessment](DIRECTIVE_4_PROGRESS.md), [artistic assessment](../design/VISUAL_REVIEW.md) |

These links describe the tested implementation and list remaining limits in the corresponding section.

## Earlier campaign record

This matrix indexes every numbered section in the third directive. A verified pilot result covers only the cited behavior. Open rows require either new work or independent reconciliation with the implementation. The [original 143-section matrix](SPEC_TRACEABILITY.md) remains the reference for inherited requirements.

| Section | Topic | Verification state | Evidence family |
|---:|---|---|---|
| 1 | Primary mission | Open verification | A |
| 2 | Project identity | Scope decision. Product decisions preserved; storefront publication excluded this cycle | A |
| 3 | Existing project preservation | Verified pilot. Dedicated checkout and verified baseline | A |
| 4 | Relationship to previous directives | Open verification | A |
| 5 | Agent roles | Verified pilot. Implementation and review ran on separate scopes | A |
| 6 | Agent collaboration protocol | Open verification | A |
| 7 | Continuous execution | Open verification | A |
| 8 | Git safety | Verified pilot. Dedicated branch with remote checkpoints | A |
| 9 | Required production materials | Open verification | B |
| 10 | Archive verification | Verified pilot. Archive and file-level structural checks | B |
| 11 | Production asset classification | Open verification | B |
| 12 | Asset directory architecture | Partial. Release source segregation in place | B |
| 13 | Asset quality audit | Partial. Header/format checks and targeted sample audit | B |
| 14 | Runtime asset loading | Partial. Default native fallback path; kit runtime residency work open | B |
| 15 | Missing asset strategy | Open verification | B |
| 16 | Legal review pipeline | External dependency. Rights evidence and release review required | B |
| 17 | Sensitive visual content | Verified pilot. Pending content stays outside package | B |
| 18 | Asset manifest deliverable | Verified pilot. Runtime register plus local source-level manifest | B |
| 19 | Full requirement reconciliation | Verified pilot. Both specification indices established; detailed reopened rows remain | A |
| 20 | Feature completeness standard | Open verification | A |
| 21 | Architecture map | Verified pilot. Runtime, save and asset review boundaries documented | A |
| 22 | Simulation authority | Open verification | A |
| 23 | Technical debt prioritization | Open verification | A |
| 24 | World scope | Open verification | W |
| 25 | Football pyramid | Partial. Four selectable fictional competitions in the Northern Circuit; larger world remains open | W |
| 26 | Real-world content policy | Open verification | W |
| 27 | World data provenance | Open verification | W |
| 28 | World expansion milestones | Open verification | W |
| 29 | Geographic data | Open verification | W |
| 30 | World map | Partial. Domestic geometry and separate Veyland and Norhaven directories; broad layer review open | W |
| 31 | Map information layers | Open verification | W |
| 32 | Borders and territorial sensitivity | Open verification | W |
| 33 | National flags | External dependency. Verified flags and decision on omission needed | W |
| 34 | Autonomous world activity | Open verification | W |
| 35 | Long-term historical continuity | Open verification | W |
| 36 | Organization creation | Open verification | O |
| 37 | Existing organization selection | Open verification | O |
| 38 | Organization lifecycle | Open verification | O |
| 39 | Organizational identity | Open verification | O |
| 40 | Membership structure | Open verification | O |
| 41 | Recruitment | Open verification | O |
| 42 | Retention | Open verification | O |
| 43 | Regional branches | Partial. Existing pilot branch system | O |
| 44 | Organizational hierarchy | Open verification | O |
| 45 | Leadership succession | Open verification | O |
| 46 | Internal factions | Open verification | O |
| 47 | Organizational splits | Open verification | O |
| 48 | Dissolution and revival | Open verification | O |
| 49 | Council simulation | Open verification | O |
| 50 | Agenda system | Open verification | O |
| 51 | Deliberation | Partial. Existing declared statements and consultation | O |
| 52 | Voting | Open verification | O |
| 53 | Negotiation | Open verification | O |
| 54 | Council consequences | Open verification | O |
| 55 | Governance interface | Open verification | O |
| 56 | Character creation | Open verification | E |
| 57 | Identity independence | Open verification | E |
| 58 | Portrait system | External dependency. Per-asset portrait review and reviewed fallback needed | E |
| 59 | Personal career paths | Verified pilot. Independent, away, workshop and leadership scenarios survive three seasons and compact reloads | E |
| 60 | Personal economy | Open verification | E |
| 61 | Time management | Open verification | E |
| 62 | Health and fatigue | Open verification | E |
| 63 | Personal relationships | Open verification | E |
| 64 | Personality and beliefs | Open verification | E |
| 65 | Character development | Partial. Existing course, organizer, leadership and veteran paths | E |
| 66 | Career setbacks | Open verification | E |
| 67 | Personal biography | Partial. Career owner and group audience checks shared by diary and biography | E |
| 68 | Fan passport | Open verification | E |
| 69 | Aging | Open verification | E |
| 70 | Retirement and continuation | Partial. Voluntary retirement and return after a week survive reload without reinstating office. Age-driven continuation remains open | E |
| 71 | Relationship model | Open verification | W |
| 72 | Relationship tiers | Verified pilot. Existing observer-specific tier verification | W |
| 73 | Relationship history | Open verification | W |
| 74 | International relationships | Open verification | W |
| 75 | Relationship decay | Open verification | W |
| 76 | Relationship iceberg | Verified pilot. Existing hidden-knowledge route | W |
| 77 | Information confidence | Verified pilot. Observed source type, discovery and last check, with explicit findings | W |
| 78 | Iceberg visualization | Verified pilot. Interactive knowledge layers, tiers, list, filters and dated records | W |
| 79 | Diplomatic autonomy | Open verification | W |
| 80 | Historical relationship accuracy | Open verification | W |
| 81 | Matchday as a gameplay loop | Partial. Dated preparation, paid commitments, participation, result and linked history | D |
| 82 | Matchday preparation | Verified pilot. Dated pilot matchday and spending | D |
| 83 | Attendance | Verified pilot. Verified independent and group attendance paths | D |
| 84 | Stadium representation | Partial. Two explicitly fictional home-stand sectors with a capacity and design grid | D |
| 85 | Interactive stadium screen | Partial. Sector buttons, projected eligibility and dated workshop link | D |
| 86 | Match atmosphere | Verified pilot. Chant preparation and actual outcome | D |
| 87 | Matchday consequences | Partial. Match receipts, dated history, stamps and banner wear | D |
| 88 | Matchday outcome screen | Verified pilot. Verified result ticket and stored outcome | D |
| 89 | Travel planning | Partial. Destination, fixture, route terms and booking deadlines | W |
| 90 | Transport modes | Partial. Rail and charter exercise different costs and attendance | W |
| 91 | Personal and organizational travel | Verified pilot. Individual tickets plus organization travel receipts | W |
| 92 | International travel | Partial. Costed journeys with deadlines, attendance and trust | W |
| 93 | Travel consequences | Partial. Missed deadlines, turnout and exchange trust persist | W |
| 94 | Travel UI | Partial. Native comparisons, paid quotes and blocked bookings | W |
| 95 | Tifo Creator integration | Partial. Dated entry opens editor and returns to same fixture | D |
| 96 | Editor architecture | Partial. Layered design editor and stable fixture association | D |
| 97 | Editing operations | Partial. Draft add, remove, reorder, undo and redo verified; other operations remain | D |
| 98 | Canvas | Open verification | D |
| 99 | Text tools | Verified pilot. Existing editor text layer | D |
| 100 | Stadium preview | Open verification | D |
| 101 | Resource estimation | Verified pilot. Estimate shown before committing | D |
| 102 | Cultural impact | Open verification | D |
| 103 | Project lifecycle | Partial. Draft and committed revisions plus recorded display outcome | D |
| 104 | Banner ownership | Verified pilot. Existing banner ownership and archive | D |
| 105 | Reuse and restoration | Verified pilot. Use wears the banner. Paid restoration preserves its original appearances | D |
| 106 | Cultural traditions | Partial. Repeated chants and story evenings establish traditions | D |
| 107 | Chants and audio culture | Partial. Original rhythmic fallback, rehearsal and recorded playback | D |
| 108 | Financial separation | Verified pilot. Separate supporter, group, branch and restricted funds | O |
| 109 | Income | Partial. Monthly dues, restricted donations and branch remittances | O |
| 110 | Expenses | Partial. Ledger-backed operations, plans, materials, events and rent | O |
| 111 | Financial commitments | Partial. Paid bookings, indexed receipts, refunds and due obligations | O |
| 112 | Budget approval | Partial. Restricted allocations and approved branch spending | O |
| 113 | Economic variation | Partial. Regional costs and crisis aid use authored values | O |
| 114 | Financial reporting | Partial. Cash, allocations, receipts, expense categories and reports | O |
| 115 | Financial failure | Partial. Rent arrears lose the room, low-budget plans are gated | O |
| 116 | Headquarters as a living environment | Partial. HQ room lease and consequences work. Evolving scenery remains open | O |
| 117 | Headquarters progression | Verified pilot. Informal, rented and fitted room change cost, capacity and cultural outcomes. Historical cultural centers remain open | O |
| 118 | Headquarters states | Verified pilot. Fit-out in progress and ready, rent risk, room loss, preparation and celebrations use real campaign state | O |
| 119 | Interactive objects | Verified pilot. Meeting table, noticeboard, cabinet, banner shelf, work bench and travel map connect to playable screens | O |
| 120 | Infrastructure costs | Verified pilot. Deposit, weekly charge, refund and arrears affect play | O |
| 121 | Heritage asset integration | Open verification | H |
| 122 | Collectible categories | Open verification | H |
| 123 | Collectible provenance | Open verification | H |
| 124 | Rarity | Open verification | H |
| 125 | Personal collections | Open verification | H |
| 126 | Museum | Open verification | H |
| 127 | Historical player tier lists | Verified pilot. Existing group and season lists | H |
| 128 | Historical archive | Verified pilot. Observer-scoped search and pagination, selected full-width record and linked receipts | H |
| 129 | History presentation | Open verification | H |
| 130 | Media simulation | Open verification | H |
| 131 | Fanzines | Verified pilot. Real print cost, cadence, receipt and protected history | H |
| 132 | Public reputation | Open verification | H |
| 133 | Community projects | Open verification | H |
| 134 | Club relations | Open verification | O |
| 135 | Boycotts | Verified pilot. Existing boycott and known response route | O |
| 136 | Supporter regulations | Verified pilot. Pilot access and licensing | O |
| 137 | National teams | Open verification | W |
| 138 | Abstract conflict resolution | Open verification | — |
| 139 | Consequences | Open verification | — |
| 140 | Legal system | Open verification | — |
| 141 | Information security | Open verification | — |
| 142 | Sports activities | Open verification | — |
| 143 | Visual transformation mandate | Open verification | D |
| 144 | Approved visual identity | Partial. Graphite frame and established typography | D |
| 145 | Visual references | Open verification | B |
| 146 | Concept limitations | Open verification | B |
| 147 | Anti-neuroslop quality gate | Open verification | D |
| 148 | Generic application test | Open verification | D |
| 149 | Identity test | Open verification | D |
| 150 | Composition test | Open verification | D |
| 151 | Gameplay test | Open verification | D |
| 152 | Typography test | Open verification | D |
| 153 | Authenticity test | Open verification | D |
| 154 | Human art direction test | External dependency. Independent human visual review | D |
| 155 | Design tokens | Verified pilot. Native campaign frame tokens | D |
| 156 | Club-specific themes | Partial. All 16 pilot clubs have authored accents and a neutral fallback | D |
| 157 | Semantic colors | Open verification | D |
| 158 | Font system | Partial. Existing Cyrillic fonts; proposed font selection open | D |
| 159 | Layout system | Partial. Three viewport sizes exercised on the vertical route | D |
| 160 | Navigation | Open verification | D |
| 161 | Time controls | Verified pilot. Existing time controls verified by native routes | D |
| 162 | Animation | Open verification | D |
| 163 | Main menu | Partial. New campaign descriptions and slot summaries verified | P |
| 164 | Career setup | Open verification | E |
| 165 | Headquarters screen | Partial. Functional case confirmed; context and evolving scene remain | O |
| 166 | Calendar | Verified pilot. Existing calendar, dates and result links | W |
| 167 | Matchday preparation | Open verification | D |
| 168 | Matchday live or resolution view | Open verification | D |
| 169 | Matchday outcome | Verified pilot. Native matchday result and saved design revision | D |
| 170 | Stadium layout | Partial. Confirmed design uses the sector selected at the fixture | D |
| 171 | Tifo Creator | Partial. Usable stand canvas and history; scope remains | D |
| 172 | Project management | Open verification | D |
| 173 | Travel planning | Open verification | W |
| 174 | World map | Open verification | W |
| 175 | City view | Open verification | W |
| 176 | Organization profile | Open verification | O |
| 177 | Relationship iceberg | Verified pilot. Inquiry, corroboration, confidence and known-evidence search | D |
| 178 | Diplomatic detail | Open verification | D |
| 179 | Council | Open verification | D |
| 180 | Voting | Verified pilot. Existing decision and ballot cases | D |
| 181 | Membership | Verified pilot. Search, role filters and live member profile | O |
| 182 | Character profile | Partial. Visible roles, skills and known public record | O |
| 183 | Personal career | Verified pilot. Daily diary, dated register, passport, biography and separate work and trip choices | E |
| 184 | Personal finances | Open verification | E |
| 185 | Organization finances | Open verification | O |
| 186 | Inventory | Open verification | O |
| 187 | Personal collection | Open verification | E |
| 188 | Museum | Open verification | H |
| 189 | Historical archive | Verified pilot. Authorized history, filters and deep links | H |
| 190 | Fan passport | Open verification | E |
| 191 | Media and news | Open verification | H |
| 192 | Fanzine editor | Verified pilot. Bilingual proof, price, publication and archive navigation | H |
| 193 | National-team supporter activity | Open verification | W |
| 194 | Settings | Partial. Sound, display mode and stored UI scale | P |
| 195 | Save management | Verified pilot. Isolated slots, continue, legacy and compact saves, and recovery after a failed load | P |
| 196 | Audio integration | Open verification | H |
| 197 | Audio architecture | Open verification | H |
| 198 | Dynamic atmosphere | Open verification | H |
| 199 | Headquarters audio | Open verification | H |
| 200 | Interface sounds | Open verification | H |
| 201 | Audio accessibility | Open verification | H |
| 202 | Russian and English | Partial. Core bilingual routes; broader untranslated portions | P |
| 203 | Localization architecture | Partial. Shared localization helpers; fixed text remains | P |
| 204 | Text expansion | Open verification | P |
| 205 | Input | Partial. Native pointer checks plus an existing start-menu keyboard route | P |
| 206 | Accessibility | Partial. Focus and contrast foundation; full audit pending | P |
| 207 | Resolution targets | Partial. All sizes in both locales for the tested vertical route | P |
| 208 | Save compatibility | Verified pilot. Historical loader tests and version 21 round trips for career returns | P |
| 209 | Save integrity | Partial. Atomic snapshot replacement and verified rejection of malformed organization records before changing campaigns | P |
| 210 | Save round-trip tests | Verified pilot. Save and continue regressions | P |
| 211 | Save size optimization | Verified pilot. Matched 50-year gzip reduction about 88 percent | P |
| 212 | Simulation performance | Open verification | P |
| 213 | UI performance | Partial. Large slots prepare a validated campaign off the Godot thread. Timing of main-thread workspace refresh remains open | P |
| 214 | Long-term simulation | Verified pilot. Two repeatable 50-year Northern Circuit runs | P |
| 215 | World balance | Verified pilot. Three-season comparison with two budgets, four active strategies, baseline and mid-run reload | P |
| 216 | Determinism | Verified pilot. Repeatable seeded harness results | P |
| 217 | Baseline verification | Verified pilot. Clean starting suite logged | P |
| 218 | Automated testing | Verified pilot. Passing automated baseline | P |
| 219 | Integration testing | Partial. Connected organizer route and career continuation tested through save/reload. A single career-to-leadership-to-project end-to-end route is still open | P |
| 220 | Pointer-driven testing | Verified pilot. Game viewport pointer routed through actual controls | P |
| 221 | Screenshot evidence | Verified pilot. Actual Godot screenshots at the requested sizes for the tested route | P |
| 222 | Screenshot review | Partial. Selected screens reviewed independently | P |
| 223 | Visual comparison | Open verification | P |
| 224 | Manual gameplay | External dependency. Human playtest still required | P |
| 225 | Failure scenarios | Partial. Corruption leaves unsaved campaign progress intact. Broader failure and recovery coverage remains open | P |
| 226 | Cross-platform verification | Partial. macOS native and Windows/Linux CI checkpoints. Latest Linux stability tracked separately | P |
| 227 | Regression matrix | Partial. Manually maintained test inventory links gameplay, slot recovery, cross-platform and native scenarios | P |
| 228 | Defect severity | Open verification | P |
| 229 | Core gameplay loop | Open verification | — |
| 230 | Meaningful decisions | Open verification | — |
| 231 | Avoid spreadsheet gameplay | Open verification | — |
| 232 | Avoid click-to-win progression | Open verification | — |
| 233 | Avoid artificial complexity | Open verification | — |
| 234 | Early-game experience | Partial. Room rental and personal time/funds choices exercised from a new campaign | E |
| 235 | Mid-game experience | Partial. Fit-out and role practice exercised across three seasons | E |
| 236 | Late-game experience | Partial. Fifty-year world progression is reproducible. Sustained human career sessions remain open | P |
| 237 | Replayability | Open verification | — |
| 238 | Player freedom | Open verification | — |
| 239 | Immediate priority | Verified pilot. Baseline and kit ran first | — |
| 240 | Parallel work | Verified pilot. Separate asset, UI and simulation workstreams | — |
| 241 | Vertical slice priority | Partial. Connected vertical slice verified; optional paths remain | — |
| 242 | Scope discipline | Open verification | — |
| 243 | No placeholder completion | Open verification | — |
| 244 | Evidence-based completion | Open verification | — |
| 245 | Development documents | Partial. Checkpoint docs in use | — |
| 246 | Visual documents | Partial. Design system first pass | — |
| 247 | Testing documents | Partial. Baseline and route notes | — |
| 248 | Screenshot structure | Partial. Local baseline and native proof across multiple workflows | — |
| 249 | Development checkpoints | Partial. Resumable status maintained | — |
| 250 | Technical acceptance | Open verification | — |
| 251 | Gameplay acceptance | Open verification | — |
| 252 | Visual acceptance | Open verification | — |
| 253 | Asset acceptance | Open verification | B |
| 254 | Localization acceptance | Open verification | — |
| 255 | Performance acceptance | Open verification | — |
| 256 | Closed alpha acceptance | External dependency. Closed-alpha acceptance requires sustained human playtesting | — |
| 257 | Final report | Open verification | — |
| 258 | Honest readiness assessment | Open verification | — |
| 259 | Independent Codex verdict | Open verification | — |
| 260 | Final anti-neuroslop verdict | Open verification | — |

## Remaining work by primary acceptance need

This triage covers every row currently marked Open verification. A requirement can need work in several areas. Its group shows the first check or dependency to resolve. Rows marked Partial retain their individual gaps above.

| Primary need | Requirement numbers | Evidence to obtain |
|---|---|---|
| Process and acceptance evidence | 1, 4, 6, 7, 20, 22, 23, 228, 242, 243, 244, 257, 258, 259 | Record the directive trace, defect severity, branch evidence, independent verdict and readiness report at acceptance. |
| Source assets and permissions | 9, 11, 15, 121, 145, 146, 253 | Review the registered source, fallback and runtime permission for each asset. The kit’s pending legal state remains a dependency. |
| World data and geography | 24, 26, 27, 28, 29, 31, 32, 80, 174, 175 | Confirm authored scope, provenance, places and map language. Supply missing geography and validate the actual map layers. |
| Simulation lifecycle and diplomacy | 34, 35, 38, 40, 41, 44, 45, 47, 49, 50, 52, 54, 71, 73, 74, 79, 134, 137, 193 | Exercise the existing model end to end across competing organizations. Inspect changes to autonomous membership, authority, decisions and relationships over several seasons. |
| Deeper gameplay or content | 36, 39, 42, 46, 48, 53, 56, 57, 64, 69, 75, 124, 130, 132, 138, 139, 140, 141, 142 | Specify and implement the missing choices or outcomes. Give existing pilot mechanics consequences and persistence evidence where applicable. |
| Feature and screen verification | 37, 55, 60, 61, 62, 63, 66, 68, 98, 100, 102, 122, 123, 125, 126, 133, 164, 167, 168, 173, 176, 178, 179, 184, 185, 186, 187, 188, 190, 191 | Connect each implemented route to a dated scenario and a save or runtime record. Add missing domain or screen behavior identified by the scenario. |
| Presentation and accessibility | 129, 143, 147, 148, 149, 150, 151, 152, 153, 157, 160, 162, 172, 204, 223, 231, 252, 254, 260 | Review real screens against the Art Bible with long text, both languages, focus, clipping and approved assets. Record differences requiring further design. |
| Audio integration | 196, 197, 198, 199, 200, 201 | Verify the runtime mixing and controls and review atmosphere and cue assets against the approved audio set. |
| Performance and playability acceptance | 212, 229, 230, 232, 233, 237, 238, 250, 251, 255 | Reproduce representative scenarios with saves and measured limits. Human play is still needed for strategy quality and acceptance across the entire game. |

## Evidence from the internal build pass

- Leadership succession (45) now has a dated retirement, a save and reload of the vacant office, an election and a second save after the old chair returns. The test checks the cultural event, printed issue and room loss as separate group outcomes. Faction, split and dissolution coverage (46–48) remains tracked in the issue list.
- Travel, fixture and financial records are linked across the atlas, match ticket and exchange desk. The completed and withdrawn runs show what the organizer and the invited group can each read. Cancellation payments use the v23 save rules.
- The atmosphere control has a persistent mute setting and a written performance result. This checks the existing audio path and preserves the pending asset-level decisions for the broader audio requirements (196–201).
- A native rendered 50-year workload measures archive pagination, diary navigation and map browsing. This supplies one machine's evidence for the performance requirements. Cross-platform verification covers packaged game smoke and has its own documented scope.

## Evidence families

- **A** [Baseline and prior requirement audit](../qa/BASELINE_RESULTS.md) · [143-section specification traceability](SPEC_TRACEABILITY.md)
- **B** [Asset audit](../assets/ASSET_AUDIT.md) · [Legal status](../assets/LEGAL_REVIEW_STATUS.md)
- **W** [Live formats and exchange verification](DEVELOPMENT_STATE.md#veyland-exchanges-and-the-opening-rounds)
- **O** [Organization and governance findings](../product/FEATURE_MATRIX.md)
- **E** [Personal career feature evidence](../product/FEATURE_MATRIX.md) and [current campaign state](CAMPAIGN_STATE.md)
- **D** [Design system and vertical path](../design/DESIGN_SYSTEM.md)
- **H** [Cultural features](../product/FEATURE_MATRIX.md)
- **P** [Baseline and QA](../qa/BASELINE_RESULTS.md) · [Native route checkpoints](DIRECTIVE_3_PROGRESS.md)
