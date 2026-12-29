# Phase 9 · Task register

Generated from [acceptance](PHASE_9_ACCEPTANCE.csv) with `python3 -B tools/qa/phase9_ledger.py --write`.
See [plan](PHASE_9_MASTER_PLAN.md) for gates and [state](PHASE_9_STATE.md) for the next run.

90 Planned · 113 Implemented-Unverified · 41 Verified-Scenario · 1 Visual-Review-Pending · 8 Human-Review-Pending · 1 Blocked · 0 Deferred-with-reason

| ID | Deliverable | Needs | Status | Evidence or open scope |
|---|---|---|---|---|
| P9-A01 | Source, platform, recovery and art | - | Verified-Scenario | [Proof](../qa/PHASE_9_CONTROL.md) · Restored source and checked internal library on Intel macOS |
| P9-A02 | Clean runtime | A01 | Verified-Scenario | [Proof](../qa/PHASE_9_CONTROL.md) · c223eb4e · 433 + 2783 passed, 0 skipped · two Dresden starts and 36 profiles |
| P9-A03 | P8 crosswalk | A01 | Verified-Scenario | [Proof](../qa/PHASE_9_CONTROL.md) · 790 historical rows, 29 linked open cases, current route sampling tracked in A04 |
| P9-A04 | Route census | A02 | Implemented-Unverified | [Proof](../qa/PHASE_9_ROUTES.md) · 148 captures across three sources and both languages. Conditional forms, local content and clipping review continue. |
| P9-A05 | Measurement | A02 | Verified-Scenario | [Proof](../qa/PHASE_9_SLOT_COST.md) · Intel Mac only. Raw duration, memory, first use, returns, 96 save/load cycles. Further frame, campaign and cadence controls indexed under E13, S17 and S19. No FPS inferred from video. |
| P9-A06 | Reproducibility | A02 | Implemented-Unverified | [Proof](../qa/PHASE_9_ROUTES.md) · Three byte-exact next days across locales, reading, reduced motion and reload. Broader stream isolation remains. |
| P9-A07 | Recovery | A02 | Verified-Scenario | [Proof](../qa/PHASE_9_RECOVERY.md) · Intel Mac. Native v16 to v293 plus plain and compact v11, future refusal and safe retry |
| P9-A08 | Evidence manifest | A01 | Verified-Scenario | [Proof](../qa/PHASE_9_CONTROL.md) · Relative capture, report and log index on Dresden controls and negative tests |
| P9-AG | Baseline gate | A01 A02 A03 A08 | Verified-Scenario | [Proof](../qa/PHASE_9_CONTROL.md) · Restored full history, crosswalk and clean regression. A04–07 still open. |
| P9-B01.01 | Reference crosscheck | AG | Verified-Scenario | [Proof](../qa/PHASE_9_TYPE.md) · Reconciled local design kits, transferred Figma notes and inspected installed type in the art direction document. No live edits. |
| P9-B01.02 | Editorial character | AG | Planned | evidence/P9-B01.02/ |
| P9-B01.03 | Material use | AG | Planned | evidence/P9-B01.03/ |
| P9-B01.04 | Optical hierarchy | AG | Planned | evidence/P9-B01.04/ |
| P9-B01.05 | Font coverage | AG | Implemented-Unverified | [Proof](../qa/PHASE_9_TYPE.md) · Both locales and extended Latin on installed and fallback fonts. Full regional scripts and legal clearance remain. |
| P9-B01.06 | Semantic inks | AG | Verified-Scenario | [Proof](../qa/PHASE_9_TYPE.md) · Eight semantic inks, four palettes and six field inks on the nominal runtime backgrounds. Image composites still need per-scene review. |
| P9-B01.07 | Spatial tokens | AG | Planned | evidence/P9-B01.07/ |
| P9-B02.01 | Identity and clock | AG | Implemented-Unverified | [Proof](../qa/PHASE_9_GROUP_CLOCK.md) · Group date disclosure, source routing, post-payment update, Escape and mode switch verified in four native runs. Additional states pending. |
| P9-B02.02 | Context return | AG | Implemented-Unverified | [Proof](../qa/PHASE_9_MATCH_STOP.md) · Two protected date changes now supersede stale group selection with the exact trip or shift. Other workspaces and back navigation pending. |
| P9-B02.03 | Command semantics | AG | Implemented-Unverified | [Proof](../qa/PHASE_9_ORDER.md) · Workshop revision checkout isolates unrelated purchases. Defer, all bookings, forecast, payment and restoration verified. Other rooms open. |
| P9-B02.04 | Scroll and action bar | AG | Implemented-Unverified | [Proof](../qa/PHASE_9_JOURNAL_INDEX.md) · Preserved the two sheets with 240 samples, 96 focus requests. All four chapter sets on one line at both zooms in both languages. Continue with other departments. |
| P9-B02.05 | Keyboard and focus | AG | Implemented-Unverified | [Proof](../qa/PHASE_9_JOURNAL_INDEX.md) · Profile by Enter, Escape and pointer return. 396 button checks, plus long archive navigation. Remaining departments and input states need coverage. |
| P9-B02.06 | Compact match and deadline | AG | Implemented-Unverified | [Proof](../qa/PHASE_9_BETWEEN.md) · Personal and group summary, date, week, fixture and decisions, including an empty match list and reload. Long names and year boundaries open. |
| P9-B03.01 | Family contracts | B01 | Planned | evidence/P9-B03.01/ |
| P9-B03.02 | Spatial room | B01 | Implemented-Unverified | [Proof](../qa/PHASE_9_CITY_ROOM.md) · Native visit with a real notice board, venue, host and live terms. Remaining spatial compositions and visual review open. |
| P9-B03.03 | Working canvas | B01 | Planned | evidence/P9-B03.03/ |
| P9-B03.04 | Match scene | B01 | Planned | evidence/P9-B03.04/ |
| P9-B03.05 | Personal story | B01 | Implemented-Unverified | [Proof](../qa/PHASE_9_REOPEN.md) · Bounded story pages and next opportunity on the personal schedule. Other personal compositions, density and human review remain. |
| P9-B03.06 | Financial record | B01 | Implemented-Unverified | [Proof](../qa/PHASE_9_DAILY_CASH.md) · Real month and day, statement, linked rent, ticket, expense receipts and long filtered book. Archive and official records have other probes. Broader material review pending. |
| P9-B03.07 | Atlas and knowledge | B01 | Planned | evidence/P9-B03.07/ |
| P9-B03.08 | Density and sparse state | B01 | Implemented-Unverified | [Proof](../qa/PHASE_9_PROGRAMME.md) · City room plus 0/1/3/40 workshop events. Matching type and row height, dated focus, restored museum handoff. Other sparse and large workloads remain. |
| P9-B04.01 | HQ | B02 B03 | Planned | evidence/P9-B04.01/ |
| P9-B04.02 | Council | B02 B03 | Verified-Scenario | [Proof](../qa/PHASE_9_MATERIALS.md) · Dated assembly with seats and declared positions, previews of three motions, prior decision, payment record and reload in two languages. |
| P9-B04.03 | Recruitment | B02 B03 | Planned | evidence/P9-B04.03/ |
| P9-B04.04 | City | B02 B03 | Implemented-Unverified | [Proof](../qa/PHASE_9_CITY_ROOM.md) · Six meeting dates, public notices, paid attendance, alternate host and linked receipts. Further civic venues and transport links open. |
| P9-B04.05 | Career | B02 B03 | Implemented-Unverified | [Proof](../qa/PHASE_9_REUNION.md) · Personal week, event, alternatives, private diary and actual contact dates linked. Two-line links measured on real 5/10 year returns. Broader screen states and human composition review open. |
| P9-B04.06 | Map | B02 B03 | Planned | evidence/P9-B04.06/ |
| P9-B04.07 | Finance | B02 B03 | Verified-Scenario | [Proof](../qa/PHASE_9_DAILY_CASH.md) · Bounded finance scenario. Cash, next bill, match estimate, day breakdown, shortfall, receipts, typed expense, search over 69 items and reload in two languages. Other funds and visual signoff remain. |
| P9-B04.08 | Museum | B02 B03 | Planned | evidence/P9-B04.08/ |
| P9-B04.09 | Newspaper | B02 B03 | Planned | evidence/P9-B04.09/ |
| P9-B04.10 | State samples | B02 B03 | Implemented-Unverified | [Proof](../qa/PHASE_9_PROGRAMME.md) · Before/after on first visit, single booking, two cups and a decade of programmes, plus cashbook live states. Continue other families. |
| P9-B05.01 | Native controls | B01 B02 | Verified-Scenario | [Proof](../qa/PHASE_9_COMPONENTS.md) · The extended native lab spans both tabs and the named specimens, including real confirmation, tooltip and paged cash. Visual judgement separate. |
| P9-B05.02 | Input and comparison matrix | B01 B02 | Verified-Scenario | [Proof](../qa/PHASE_9_COMPONENTS.md) · 12 paired native configurations, 288 captures, real resizes, focus, empty/one/35 rows. Scroll assistance documented. Reviewer signoff pending separately. |
| P9-C01.01 | Campaign selection | B02 | Implemented-Unverified | [Proof](../qa/PHASE_9_SHORTLIST.md) · Filtered random group, undo, cancel and confirm verified in RU/EN through next day and resume. Check introductory context and goals separately. |
| P9-C01.02 | Personal circumstances | B02 | Implemented-Unverified | [Proof](../qa/PHASE_9_WEEK.md) · Real opening week, household dates, conditional dues, contacts, home, job, language and aim. 12 profiles and five roles. Missing full identity provenance and multi-club long text review. |
| P9-C02.01 | Group opening | C01 | Implemented-Unverified | [Proof](../qa/PHASE_9_FIRST_GROUP.md) · Free group route with live council and paid artwork verified. Guided workshop and restart in LESSONS. Teaching council alternatives in context still open. |
| P9-C02.02 | Personal opening | C01 | Verified-Scenario | [Proof](../qa/PHASE_9_TICKET_GOALS.md) · Personal tutorial through a voluntary next goal, interrupted twice. Nonmember live route with meeting, study, ticket, diary, passport and one-hour note. Indefinite play still under long horizon review. |
| P9-C02.03 | Lesson continuity | C01 | Implemented-Unverified | [Proof](../qa/PHASE_9_LESSONS.md) · Two contextual locators, isolated copies, hiding hints, replay and corruption protection. Other modules and working drafts need coverage. |
| P9-C02.04 | Context help | C01 | Planned | evidence/P9-C02.04/ |
| P9-C02.05 | Private traces | C01 | Implemented-Unverified | [Proof](../qa/PHASE_9_LESSONS.md) · Opt-in local observations verified across 23 visits. Missed cutoff tracked for print exercise only. Need other commitments and interruption cases. |
| P9-C02.06 | Blind test brief | C01 | Human-Review-Pending | [Proof](../qa/PHASE_9_LESSONS.md) · Blind Russian session script and recording sheet ready. Independent play and baseline observation absent. |
| P9-C03.01 | Register and rights | A03 | Implemented-Unverified | [Proof](../qa/PHASE_9_FOUNDERS.md) · 505 single prints checked against source. Legacy sheets and missing source metadata remain. |
| P9-C03.02 | Selection and fallback | A03 | Implemented-Unverified | [Proof](../qa/PHASE_9_FOUNDERS.md) · Filed choice and initials fallback verified on different installations. 432 previous and 11 new opening assignments exercised. Extend lifecycle checks. |
| P9-C03.03 | Style and repeats | A03 | Visual-Review-Pending | [Proof](../qa/PHASE_9_FOUNDERS.md) · Monochrome proof and eleven individually screened cells across previously empty campaigns. Poses, framing and human review remain. |
| P9-C03.04 | Persistent identity | A03 | Implemented-Unverified | [Proof](../qa/PHASE_9_FILED_PLATE.md) · Filed portrait survives profile, historical cover, group switch, reload and partial installation. Broader lifecycle and migration remain. |
| P9-C03.05 | Regional gaps | A03 | Implemented-Unverified | [Proof](../qa/PHASE_9_FOUNDERS.md) · 16 starts across seeds and reload. 443 assigned founders. 281 missing chair requests and broader generation gaps remain. |
| P9-CG | Opening gate | C01 C02 C03 | Planned | evidence/P9-CG/ |
| P9-D01.01 | Daily hub | C01 | Implemented-Unverified | [Proof](../qa/PHASE_9_DAY_SPREAD.md) · Direct links, hours and family terms stay opposite the actual next trip across scroll and focus. Tested cases include ordinary, carer and winter dates. Higher density and other obligations still open. |
| P9-D01.02 | Time conflicts | C01 | Implemented-Unverified | [Proof](../qa/PHASE_9_RECOVERY_WEEK.md) · One-off rest, paid clash in both orders, weekly help before travel, shift costs and real admission. See LAST_DAY, OVERNIGHT, PLANNER, PASSAGE, CONNECTION, CREW and HOME_ROAD. More activity types and displacement open. |
| P9-D01.03 | Routines | C01 | Verified-Scenario | [Proof](../qa/PHASE_9_ROUTINE.md) · Manual optional weekly repeat with price, time and impact preview, blocked and individual choices, private diary links, decline by advancing, duplicate daily meeting removed. Quiet visits covered by DAY and PLANNER. |
| P9-D01.04 | Goal horizon | C01 | Implemented-Unverified | [Proof](../qa/PHASE_9_TICKET_GOALS.md) · Planner and first stamp connect with voluntary goals. Owned ticket or group memory, two distinct examples and private follow-up. Review longer paths and multiple priorities. |
| P9-D01.05 | Life changes | C01 | Implemented-Unverified | [Proof](../qa/PHASE_9_SINGLE_SUNDAY.md) · Pay for only the next Sunday before a journey. Distinct household forecasts, private time, return conflicts and payment after reload. Longer family, career and retirement paths remain. |
| P9-D01.06 | Consequences | C01 | Implemented-Unverified | [Proof](../qa/PHASE_9_RECOVERY_WEEK.md) · Booking date, time and actual health change linked in private diary through the ticket. Also FRIDAY and FORMER_PUPILS for local activity and links. Wider coverage pending. |
| P9-D02.01 | Contact memory | D01 | Implemented-Unverified | [Proof](../qa/PHASE_9_FORMER_PUPILS.md) · Mentoring can lead to working with the learner in another group years later. Regulars, consent, repair and repeated work separately checked. Other transitions pending. |
| P9-D02.02 | Local stories | D01 | Implemented-Unverified | [Proof](../qa/PHASE_9_READERS.md) · A real signed issue and reader support private handoff and a return after attending another match. Broader city, sport and archive stories remain open. |
| P9-D02.03 | Promises and trust | D01 | Implemented-Unverified | [Proof](../qa/PHASE_9_CONSENT.md) · Late private letter, call and joint attendance are separate commitments. Confirmed refusal and actual return in both languages. Further obligations remain. |
| P9-D02.04 | Authority and consent | D01 | Implemented-Unverified | [Proof](../qa/PHASE_9_CONSENT.md) · Shared permission checks for teaching, city host, regular and workmate. A colleague may cover, never impersonate a requested host. Other paths remain. |
| P9-D02.05 | Variety and cooldown | D01 | Implemented-Unverified | [Proof](../qa/PHASE_9_REUNION.md) · Time-limited remembrance needs a known original companion, renewed joint visits and current consent. Former pupils and signed copy work retained. Extend variety and compare active profiles. |
| P9-D02.06 | Safe resolution | D01 | Planned | evidence/P9-D02.06/ |
| P9-D02.07 | Known evidence | D01 | Implemented-Unverified | [Proof](../qa/PHASE_9_FORMER_PUPILS.md) · Private contact timeline with source descriptions, work, directed trust and unknown vs neutral. Teacher and former pupil tested across groups and source filters. Wider confidence and opinion coverage open. |
| P9-D03.01 | Place model | D01 D02 | Implemented-Unverified | [Proof](../qa/PHASE_9_FRIDAY.md) · Court tied to a registered ground, calendar, staffed capacity, bills and availability. Full range of venues and neighbourhood navigation remains open. |
| P9-D03.02 | Spatial agenda | D01 D02 | Implemented-Unverified | [Proof](../qa/PHASE_9_CITY_ROOM.md) · Current group calendar, local place, actual speakers, filtered scheduled alternatives and return from empty search. Full neighbourhood and day browsing still open. |
| P9-D03.03 | Stay or leave | D01 D02 | Verified-Scenario | [Proof](../qa/PHASE_9_RETURN.md) · Court and print sessions with real host, price and hours. Optional shift or class, decline, future availability, diary evidence, day and reload checked in both languages. |
| P9-D03.04 | Local customs | D01 D02 | Implemented-Unverified | [Proof](../qa/PHASE_9_FRIDAY.md) · Different club schedules, local prices and existing duties change training outcomes in four campaigns. Wider civic and household variants remain. |
| P9-D03.05 | Five playable weeks | D01 D02 | Verified-Scenario | [Proof](../qa/PHASE_9_REGIONAL_WEEKS.md) · Five playable weeks in two country paths, actual fees and time, no change of mode or role. Two further comparisons cover absent group, blocked intercity fare and real later anniversaries. Scoped to one seed. |
| P9-D04.01 | Practice paths | D01 | Implemented-Unverified | [Proof](../qa/PHASE_9_FORMER_PUPILS.md) · Different logistics and editorial work underpin separate lessons and host returns. A completed training course grants no extra class. Other disciplines remain. |
| P9-D04.02 | Regulated sports | D01 | Implemented-Unverified | [Proof](../qa/PHASE_9_COURT_CLOCK.md) · Weekly plan connects real commitments, deadlines and charges. Cup, hall and assessment evidence covers S14. Wider team and campaign variety open. |
| P9-D04.03 | Recovery | D01 | Implemented-Unverified | [Proof](../qa/PHASE_9_COURT_CLOCK.md) · Last-day health and fee warning, rest option, break and return date. Exercise rest control natively and simultaneous deadlines across longer careers. |
| P9-D04.04 | Mediation | D01 | Planned | evidence/P9-D04.04/ |
| P9-D04.05 | Late career | D01 | Implemented-Unverified | [Proof](../qa/PHASE_9_MENTOR.md) · A voluntary break can include teaching, repairing contact and a first joint shift on return. Late succession, optional next generation and closing records remain. |
| P9-D05 | Career comparison | D02 D03 D04 | Implemented-Unverified | [Proof](../qa/PHASE_9_NEIGHBOURS.md) · Three playable paths, eight strategies, 48 restored snapshots. Actual duties, pupils and paid repeat hosts linked. More agency around recurring contacts and independent diary review open. |
| P9-D10.01 | Mandate handover | D02 | Implemented-Unverified | [Proof](../qa/PHASE_9_SENIORS.md) · A sponsored mentor and pupil hand over once. Native journal shows service and officeholder. Earlier ballots retained. Remaining delegation and property continuity cases open. |
| P9-D10.02 | Agenda and ballot | D02 | Implemented-Unverified | [Proof](../qa/PHASE_9_MATERIALS.md) · Real negotiated concession to conditional reimbursement, initial tie and settlement paths, prospective invoice and private minutes. Compare chapter powers and regional decisions next. |
| P9-D10.03 | Plural opinions | D02 | Planned | evidence/P9-D10.03/ |
| P9-D10.04 | Recruitment and chapters | D02 | Implemented-Unverified | [Proof](../qa/PHASE_9_LATER_VOLUNTEER.md) · Later admission now has a separate, voluntary dated route into an unrestricted party. Both replies and monthly funds checked. Earlier recruitment evidence in SENIORS. Chapter and reunification cases remain. |
| P9-D10.05 | Finite workload | D02 | Verified-Scenario | [Proof](../qa/PHASE_9_DELEGATION.md) · Scoped to paid trip coordination, prior calls and concurrent community work. Two seeds, 40 matched horizon states, 78 paired shift forks, reload and bilingual handover. |
| P9-D10.06 | Commemoration | D02 | Implemented-Unverified | [Proof](../qa/PHASE_9_REUNION.md) · First stamped party match, last joint game, grounds, scores, contact and private chronology. Historical premises, custody and conflicting testimony still need separate coverage. |
| P9-D10.07 | Cultural work | D02 | Implemented-Unverified | [Proof](../qa/PHASE_9_EVENING.md) · International exhibition letter leads to a dated evening, two funding sources, real programme and accession. Wider media and rights work remains. |
| P9-D10.08 | Collective scenarios | D02 | Implemented-Unverified | [Proof](../qa/PHASE_9_CHAIR.md) · S04 election, paid travel and group property verified. More admission, chapter, exchange and growth scenarios remain. |
| P9-E01.01 | Existing lifecycle | B02 | Implemented-Unverified | [Proof](../qa/PHASE_9_IMPORT.md) · Replayed original and older orders after practice, prior lifecycle cases in ORDER and SECTORS. Additional materials and custody open. |
| P9-E01.02 | Lesson and recovery | B02 | Implemented-Unverified | [Proof](../qa/PHASE_9_IMPORT.md) · Skip, restart, interruption during undo, resume, edit, transfer and payment isolation passed. Read-only and blank guidance checks remain. |
| P9-E01.03 | Bounded editor modes | B02 | Planned | evidence/P9-E01.03/ |
| P9-E01.04 | Selection and inspector | B02 | Planned | evidence/P9-E01.04/ |
| P9-E01.05 | Type and local art | B02 | Implemented-Unverified | [Proof](../qa/PHASE_9_IMPORT.md) · Identity, trace and storage of local PNG tested, including changing source. Typography and distance review remain. |
| P9-E01.06 | Physical scale | B02 | Planned | evidence/P9-E01.06/ |
| P9-E02.01 | Object lifecycle | E01 D10 | Planned | evidence/P9-E02.01/ |
| P9-E02.02 | Quote and settlement | E01 D10 | Implemented-Unverified | [Proof](../qa/PHASE_9_ORDER.md) · Payable order forecast, no charge on defer, one debit, short crew and actual result verified. Cost breakdown, stock and refund cases open. |
| P9-E02.03 | Sector binding | E01 D10 | Implemented-Unverified | [Proof](../qa/PHASE_9_SECTORS.md) · Pinned fixture and older-version defaults corrected. Single and paired outcomes verified. Broader seating strategies and fallback plans open. |
| P9-E02.04 | Collaborators and credits | E01 D10 | Planned | evidence/P9-E02.04/ |
| P9-E02.05 | Real categories | E01 D10 | Planned | evidence/P9-E02.05/ |
| P9-E02.06 | Version fidelity | E01 D10 | Implemented-Unverified | [Proof](../qa/PHASE_9_ORDER.md) · Original revision, preview, quote, order and actual partial outcome exercised. Programme and museum comparison pending. |
| P9-E03.01 | First order | E02 | Verified-Scenario | [Proof](../qa/PHASE_9_ORDER.md) · Fresh RU/EN native draft, exact preview and no debit, second version paid once, full result, reload, archived source and fixture round trip. |
| P9-E03.02 | Older revision | E02 | Verified-Scenario | [Proof](../qa/PHASE_9_SECTORS.md) · Two saved versions before purchase, r1 on both sectors, explicit switch to r2 and back, new edits, reload, distinct holders, issue and retained counts. |
| P9-E03.03 | Shortage and deadline | E02 | Verified-Scenario | [Proof](../qa/PHASE_9_SECTORS.md) · Short crew, smaller alternative and partial outcome in ORDER plus late case, zero participants and no-refund withdrawal here. Stock substitution tracked separately. |
| P9-E03.04 | Distinct venue | E02 | Planned | evidence/P9-E03.04/ |
| P9-E03.05 | Cancel and replay | E02 | Implemented-Unverified | [Proof](../qa/PHASE_9_SECTORS.md) · Defer before payment, paid withdrawal, reload and archive with no refund checked separately. Need paired full pre/post reload comparisons. |
| P9-E03.06 | Import limits | E02 | Verified-Scenario | [Proof](../qa/PHASE_9_IMPORT.md) · RU/EN private PNG, capacity and path checks, changed files, two supplied editable templates and 23 path denials in the packaging gate. No commercial clearance implied. |
| P9-E10.01 | Renderer audit | A05 E01 | Implemented-Unverified | [Proof](../qa/PHASE_9_PARTY_ROWS.md) · Six surveyed plates, ordinary and organized spectator tests. The full rehearsal no longer draws a second strip over the entrances. Occlusion, motion and full art review remain. |
| P9-E10.02 | Ground geometry | A05 E01 | Implemented-Unverified | [Proof](../qa/PHASE_9_GROUP_RAIL.md) · See PARTY_ROWS, GANGWAYS and FRONT. Real group bar checked against six front bays across five cameras. Other occluder and hand cases remain open. |
| P9-E10.03 | Attendance sampling | A05 E01 | Implemented-Unverified | [Proof](../qa/PHASE_9_REGISTER.md) · Saved entries and distinct display crews, model seats, neutral travel, end-aware camera sampling, no-show and unknown gate. Fourteen pause and camera inspections. Whole-ground census is unavailable. |
| P9-E10.04 | Depth and clothing | A05 E01 | Implemented-Unverified | [Proof](../qa/PHASE_9_PARTY_ROWS.md) · Shared raked courses and curved side runs measured with 77095 and 77087 ordinary origins. Seasonal clothing evidence in PHASE_9_LIGHT.md. Silhouette and movement review open. |
| P9-E10.05 | Reaction timing | A05 E01 | Implemented-Unverified | [Proof](../qa/PHASE_9_CHORUS.md) · Commissioned calls, joint movement, silent and reduced controls. No hand displacement while cloth held. Further body variety and departures open. |
| P9-E10.06 | Fabric supports | A05 E01 | Implemented-Unverified | [Proof](../qa/PHASE_9_GROUP_RAIL.md) · RAILS and HEM retained. Separate group cloth no longer projects onto grass with main sheet or large party. 240/240 support centres passed. Mixed-material occlusion still needs review. |
| P9-E10.07 | Bounded spectacle | A05 E01 | Planned | evidence/P9-E10.07/ |
| P9-E10.08 | Light and weather | A05 E01 | Implemented-Unverified | [Proof](../qa/PHASE_9_LIGHT.md) · Clear, rain and cloud from day to dusk to lamps in both languages and seven studies per case. Independent night contrast and mixed materials pending. |
| P9-E10.09 | Camera and replay | A05 E01 | Implemented-Unverified | [Proof](../qa/PHASE_9_HEM.md) · Checked existing manual lenses, wide and sector plus progressive replay on paid versions. Camera registry and independent visual review remain. |
| P9-E11.01 | Match state | E02 E10 | Implemented-Unverified | [Proof](../qa/PHASE_9_SPECTATOR.md) · Real ticket, exact stamp, eight retrospective beats, return focus and unchanged money for an ordinary spectator. Test remaining participation routes. |
| P9-E11.02 | Reaction cause | E02 E10 | Implemented-Unverified | [Proof](../qa/PHASE_9_CHORUS.md) · Recorded performer placement, play and interval, call-and-response and partial rehearsal. Existing goal, final, weather and stakes controls retained. Broader rivalry and timing work open. |
| P9-E11.03 | Ordinary fan | E02 E10 | Implemented-Unverified | [Proof](../qa/PHASE_9_SPECTATOR.md) · Voluntary notes from a verified welcome, meeting, display or voices, or unlinked observation. More reactions and human validation remain. |
| P9-E11.04 | Recap and next plan | E02 E10 | Implemented-Unverified | [Proof](../qa/PHASE_9_REGISTER.md) · Attendance and roles from the result or diary without a second activation cost. Match stops, memories and visit receipts retained. Wider recap and media coverage still open. |
| P9-E12.01 | Source review | A03 | Planned | evidence/P9-E12.01/ |
| P9-E12.02 | Buses and settings | A03 | Planned | evidence/P9-E12.02/ |
| P9-E12.03 | Contextual layers | A03 | Planned | evidence/P9-E12.03/ |
| P9-E12.04 | Listening kit | A03 | Planned | evidence/P9-E12.04/ |
| P9-E12.05 | Event synchronization | A03 | Planned | evidence/P9-E12.05/ |
| P9-E13.01 | Frame distributions | E10 E11 E12 | Implemented-Unverified | [Proof](../qa/PHASE_9_ONE_SECTOR.md) · One-sector grid validated, 76 cases across 19 real launches. 1 rejected control logged. Paired sectors, resize and overhead still pending. |
| P9-E13.02 | Target device | E10 E11 E12 | Implemented-Unverified | [Proof](../qa/PHASE_9_PAIR_NATIVE.md) · Paired replay p95 up to 15.788 ms. Single-sector p95 up to 14.723 ms. Outliers, perceptual review and additional targets remain open. |
| P9-E13.03 | Invariant replay and memory | E10 E11 E12 | Implemented-Unverified | [Proof](../qa/PHASE_9_PAIR_NATIVE.md) · Ten equal gameplay hashes including fallback. Stable textures in 96 warm reopens. See PAIR and ONE_SECTOR for matched cache controls and single-sector samples. Seek and wider stress remain open. |
| P9-E13.04 | Continuous capture | E10 E11 E12 | Verified-Scenario | [Proof](../qa/PHASE_9_LIVE_TAKE.md) · 61.21s continuous native RU VFR, actual 2/3 outcome, day/night replay with crowd, archive reload, all 1626 timestamps verified. Silent. Human acceptance separate. |
| P9-E20.01 | Network and mode | D01 | Implemented-Unverified | [Proof](../qa/PHASE_9_OVERNIGHT.md) · Regional rail, bus and express now use actual fares and split time when a two-night service fits. See REGIONAL_WEEKS and DEPARTURES for other routes. Wider mode coverage open. |
| P9-E20.02 | Booking terms | D01 | Implemented-Unverified | [Proof](../qa/PHASE_9_OVERNIGHT.md) · Personal lodging, dated cuts, party separation, advance returns, no false stamps and refusal on the road. See CREW and EMPTY_TRAVEL for group decisions. Incidents, alternative access and group comparisons open. |
| P9-E20.03 | Arrival and memories | D01 | Planned | evidence/P9-E20.03/ |
| P9-E21.01 | Iceberg and sources | D10 E20 | Implemented-Unverified | [Proof](../qa/PHASE_9_RENEWAL.md) · Shared exhibition mail has dated record links and local wording. Separate host payment. Broader evidence classes, geography and filtering remain. |
| P9-E21.02 | Changing ties | D10 E20 | Planned | evidence/P9-E21.02/ |
| P9-E21.03 | Exchange lifecycle | D10 E20 | Implemented-Unverified | [Proof](../qa/PHASE_9_RENEWAL.md) · Shared evidence and renewal linked to real documents on both sides. Remaining exchange forms, rights and failed participation still open. |
| P9-E21.04 | Mediation | D10 E20 | Planned | evidence/P9-E21.04/ |
| P9-E21.05 | Travel and exchange cases | D10 E20 | Planned | evidence/P9-E21.05/ |
| P9-F01.01 | Readiness census | A03 | Implemented-Unverified | [Proof](../qa/PHASE_9_READINESS.md) · P8 002–028 and regional partials mapped. 401 groups, 388 clubs, 16 standalone campaigns, 32 restored five-year paths. Native season-end, wider roles, art, review and other formats remain. |
| P9-F01.02 | Pilot priorities | A03 | Implemented-Unverified | [Proof](../qa/PHASE_9_READINESS.md) · Local discovery for 40 group interviews and 15 editorial registers. Retain the 346 gaps. Two linked starts followed through a paid cultural event and reload. Regional gameplay breadth remains. |
| P9-F01.03 | Independent identities | A03 | Planned | evidence/P9-F01.03/ |
| P9-F01.04 | Flag history | A03 | Planned | evidence/P9-F01.04/ |
| P9-F01.05 | Sensitive artwork | A03 | Planned | evidence/P9-F01.05/ |
| P9-F01.06 | Plural perspectives | A03 | Planned | evidence/P9-F01.06/ |
| P9-F01.07 | Playable local distinctions | A03 | Implemented-Unverified | [Proof](../qa/PHASE_9_HOLD.md) · Local travel, lead time and mandate. Three purchases, a hold with grounded alternative and return after two meetings. Regional economic and cultural breadth open. |
| P9-F02.01 | Dated policies | F01 D10 | Implemented-Unverified | [Proof](../qa/PHASE_9_RULINGS.md) · Domestic pilot case and inquiry sources, paired choices, multiple dates, save replay. Other institutions still need separate proofs. |
| P9-F02.02 | Access lifecycle | F01 D10 | Implemented-Unverified | [Proof](../qa/PHASE_9_DATED_ENTRY.md) · Dated application, individual ticket, combined budget, weekly warning, signed terms and real attendance compared. See RULINGS and HOME_CLOCK. Stakeholder coverage and other countries remain. |
| P9-F02.03 | Diverging paths | F01 D10 | Verified-Scenario | [Proof](../qa/PHASE_9_RULINGS.md) · 54 pairs, 18 seeds in three settings, different durations including unchanged, suspended, repealed and restored. Calibrated access, no permanent rule. |
| P9-F02.04 | Rule consequences | F01 D10 | Planned | evidence/P9-F02.04/ |
| P9-F02.05 | Private positions | F01 D10 | Planned | evidence/P9-F02.05/ |
| P9-F02.06 | Voluntary cooperation | F01 D10 | Planned | evidence/P9-F02.06/ |
| P9-F02.07 | Paid transition | F01 D10 | Implemented-Unverified | [Proof](../qa/PHASE_9_HOME_CLOCK.md) · Dated personal seat recovery for direct, member and pass bookings, registration or deliberate miss. Group paid travel separately exercised. Wider jurisdictions and obligations open. |
| P9-F02.08 | Source-linked news | F01 D10 | Implemented-Unverified | [Proof](../qa/PHASE_9_RULINGS.md) · Correct old rules and dated changes in the register, archive and commentary. Need full news and civic comparison. |
| P9-F02.09 | Seed frequencies | F01 D10 | Verified-Scenario | [Proof](../qa/PHASE_9_RULINGS.md) · 1,817 decisions, 540 paired checkpoints, seven outcomes, transition and eligibility controls, preserved payments and 14 native runs. |
| P9-F03.01 | Regional sheets | F01 B01 | Implemented-Unverified | [Proof](../qa/PHASE_9_STADIUM_STUDIES.md) · 16 circuit opening layout inventories and 6 measured templates. Transit, venue, culture, environment, palette and language sheets remain incomplete. |
| P9-F03.02 | Scene registry | F01 B01 | Implemented-Unverified | [Proof](../qa/PHASE_9_STADIUM_STUDIES.md) · Six registered empty-bank studies keyed to the plan in trip and receipt. Missing-art fallbacks exercised. Broader scene coverage and local art review needed. |
| P9-F03.03 | Language coverage | F01 B01 | Implemented-Unverified | [Proof](../qa/PHASE_9_ADMISSIONS.md) · Native bilingual charter records and localized search passed, wider event coverage remains |
| P9-F03.04 | Paired starts | F01 B01 | Implemented-Unverified | [Proof](../qa/PHASE_9_STADIUM_STUDIES.md) · Four matched starts show the actual transport, layout, club identifiers and dated fare. Three share an archetype. Location-specific artwork remains open. |
| P9-F10.01 | Financial flows | D10 E02 E20 | Planned | evidence/P9-F10.01/ |
| P9-F10.02 | Price drivers | D10 E02 E20 | Implemented-Unverified | [Proof](../qa/PHASE_9_REGIONAL_BUDGET.md) · 30 matched personal paths across five starts, from 0 to 39 underpaid weeks, 19 overnight orders. Geographic reach and cost of access differ. Wider economic review open. |
| P9-F10.03 | Policy comparison | D10 E02 E20 | Implemented-Unverified | [Proof](../qa/PHASE_9_DELEGATION.md) · Four management policies over two seeds compared in addition to the prior personal controls. Other strategies remain. |
| P9-F10.04 | Workload and growth | D10 E02 E20 | Implemented-Unverified | [Proof](../qa/PHASE_9_DELEGATION.md) · Real duty hours, restricted records and handover controls affect seats without duplicate spending. Mixed long-run commitments and broader passive-income review still needed. |
| P9-F10.05 | Forecast and settlement | D10 E02 E20 | Implemented-Unverified | [Proof](../qa/PHASE_9_LAST_DAY.md) · OVERNIGHT covers paid terms and returns. Two dated forecasts reconcile to the exact shortfall, with a separate monthly cost avoided or paid. Wider commitments and rollover open. |
| P9-F11.01 | Run matrix | A05 D05 F02 F10 | Implemented-Unverified | [Proof](../qa/PHASE_9_OFFICE.md) · 20 pilot runs and 160 regional endpoints with role pairs and two seeds. Extend beyond ten regional years and vary policy. |
| P9-F11.02 | Action droughts | A05 D05 F02 F10 | Implemented-Unverified | [Proof](../qa/PHASE_9_CADENCE.md) · Daily gaps and ticket reasons for actual calendar days in two travel paths. Need other profiles and cause attribution. |
| P9-F11.03 | Unique social history | A05 D05 F02 F10 | Implemented-Unverified | [Proof](../qa/PHASE_9_NEIGHBOURS.md) · LIFETIME with named learners, plus 48 checked snapshots for accepted/declined shifts, return contacts, proposals versus requests and later pupil hosts. Regional and event mix open. |
| P9-F11.04 | Attendance and paths | A05 D05 F02 F10 | Implemented-Unverified | [Proof](../qa/PHASE_9_DATED_ENTRY.md) · Serbia loss of home stamps traced to policy at 418 home quotes. Independent weekly arms reached 45/333 or 356/157 home/away across the same 965 fixtures. See READINESS, LIFETIME and REGIONAL_BUDGET for other samples. More strategies remain. |
| P9-F11.05 | Solvency and succession | A05 D05 F02 F10 | Implemented-Unverified | [Proof](../qa/PHASE_9_LATER_VOLUNTEER.md) · A second 50-year Belarus comparison adds a feasible successor, 8 fewer paid dates and 3 more admissions. See SENIORS for 32 earlier endpoints. Larger samples, physical assets and variety still open. |
| P9-F11.06 | Rule and save trails | A05 D05 F02 F10 | Implemented-Unverified | [Proof](../qa/PHASE_9_BALLOT.md) · Corrected the 2030 assembly settlement blocking 2031 legacy load. Exact votes and nomination survive decisions across reloads. Other rule changes remain. |
| P9-F11.07 | Seed attribution | A05 D05 F02 F10 | Implemented-Unverified | [Proof](../qa/PHASE_9_OFFICE.md) · All matched roles diverged in cash, one matched on home and away totals. Replaying the same dated chores explains support exactly. Wider strategy and cadence checks remain. |
| P9-F11.08 | Calendar versus samples | A05 D05 F02 F10 | Verified-Scenario | [Proof](../qa/PHASE_9_CADENCE.md) · Travel and crew at two seeds and four cadences plus regular and council. Daily availability and policy skips separated. 87 checked intervals. |
| P9-F11.09 | Quiet periods | A05 D05 F02 F10 | Implemented-Unverified | [Proof](../qa/PHASE_9_CADENCE.md) · Active season and explanation review rule defined. Regional evaluation and player comprehension open. |
| P9-F11.10 | Life arcs | A05 D05 F02 F10 | Implemented-Unverified | [Proof](../qa/PHASE_9_LATER_VOLUNTEER.md) · Two observed younger successors in Serbia and Belarus via distinct rules and paid duties. Refusal preserved. Further generations, endings and dissolution remain. |
| P9-F11.11 | Large archives | A05 D05 F02 F10 | Implemented-Unverified | [Proof](../qa/PHASE_9_SLOT_COST.md) · 96 deterministic save/load cycles, plain and compact over one and 50 years. Every transaction and byte, 2,291 ordered pages' entries. Larger multi-region cases pending. |
| P9-F12 | Balance review | F11 | Planned | evidence/P9-F12/ |
| P9-G01.01 | Possessions | E11 E21 | Implemented-Unverified | [Proof](../qa/PHASE_9_PRINT_FILING.md) · Dated search, ownership, active display, early recall, last lawful day and expired record of a credited copy. Other possession types and condition chain open. |
| P9-G01.02 | Yearbook | E11 E21 | Planned | evidence/P9-G01.02/ |
| P9-G01.03 | Exhibitions | E11 E21 | Planned | evidence/P9-G01.03/ |
| P9-G01.04 | Press history | E11 E21 | Planned | evidence/P9-G01.04/ |
| P9-G01.05 | Passport | E11 E21 | Planned | evidence/P9-G01.05/ |
| P9-G02 | Local data | A07 F01 | Planned | evidence/P9-G02/ |
| P9-G03 | Route completeness | B04 D05 E03 G01 | Planned | evidence/P9-G03/ |
| P9-H01.01 | Full regression | AG | Implemented-Unverified | [Proof](../qa/PHASE_9_REOPEN.md) · Independent restores through 3899f94a, 3,242 tests passed there. Repeat at later checkpoints, extend platform coverage. |
| P9-H01.02 | Native campaigns | AG | Planned | evidence/P9-H01.02/ |
| P9-H01.03 | Reproducibility | AG | Verified-Scenario | [Proof](../qa/PHASE_9_MAC.md) · Fresh day identical over 6 exported runs and browsing control. Prior charter and 50-year controls, dual-sector graphics and no-kit checks linked. Limited to demonstrated input paths. |
| P9-H01.04 | Accessibility | AG | Planned | evidence/P9-H01.04/ |
| P9-H01.05 | Platform builds | AG | Implemented-Unverified | [Proof](../qa/PHASE_9_MAC.md) · Intel Mac ad-hoc export verified at 468734f8. Both slices present. Windows and Apple Silicon runtime, listening and migration in packaged build remain. |
| P9-H01.06 | Failure handling | AG | Implemented-Unverified | [Proof](../qa/PHASE_9_WRITERS.md) · I/O retry, conflict, weekly suspension and resume, privacy and bilingual warning contrast verified. Direct volume-full and protected-directory conditions and crash diagnostics pending. |
| P9-H02.01 | Rights register | A01 | Planned | evidence/P9-H02.01/ |
| P9-H02.02 | Package hashes | A01 | Implemented-Unverified | [Proof](../qa/PHASE_9_MAC.md) · Actual manifests for 387 app files and 268 pack entries. Eight transformed assets, four licence texts and two converted scenes matched to 14 source records. Other platforms and legal signoff remain. |
| P9-H02.03 | Local creations | A01 | Implemented-Unverified | [Proof](../qa/PHASE_9_IMPORT.md) · No player PNG in game catalog. Explicit private project path checks cover staging and world packages. Other export types and final payload audit remain. |
| P9-H03.01 | Test protocol | C02 | Planned | evidence/P9-H03.01/ |
| P9-H03.02 | New supporter | C02 | Human-Review-Pending | Independent observation required |
| P9-H03.03 | Management newcomer | C02 | Human-Review-Pending | Independent observation required |
| P9-H03.04 | Regional reviewer | C02 | Human-Review-Pending | Independent observation required |
| P9-H03.05 | Long session | C02 | Human-Review-Pending | Independent observation required |
| P9-H03.06 | Visual and audio | C02 | Human-Review-Pending | Independent observation required |
| P9-H03.07 | Windows and Apple Silicon | C02 | Human-Review-Pending | Independent observation required |
| P9-H03.08 | Observation and privacy | C02 | Planned | evidence/P9-H03.08/ |
| P9-H04.01 | Campaign ledger | G03 H01 H02 F12 E13 | Planned | evidence/P9-H04.01/ |
| P9-H04.02 | Raw results | G03 H01 H02 F12 E13 | Planned | evidence/P9-H04.02/ |
| P9-H04.03 | Art and coverage | G03 H01 H02 F12 E13 | Planned | evidence/P9-H04.03/ |
| P9-H04.04 | Native media | G03 H01 H02 F12 E13 | Planned | evidence/P9-H04.04/ |
| P9-H04.05 | Recovery and build | G03 H01 H02 F12 E13 | Planned | evidence/P9-H04.05/ |
| P9-H04.06 | Russian report | G03 H01 H02 F12 E13 | Planned | evidence/P9-H04.06/ |
| P9-S01 | First group hour | C02 | Verified-Scenario | [Proof](../qa/PHASE_9_FIRST_GROUP.md) · Two fresh HQ to council to order to partial match and archive routes plus two restarts. One debit and both real outcomes compared. |
| P9-S02 | First personal hour | C02 | Verified-Scenario | [Proof](../qa/PHASE_9_TICKET_GOALS.md) · First independent supporter, original artwork choice plus collecting and diary revisits. Group practice does not create a saleable stub. See FIRST_VISIT for the first three runs. |
| P9-S03 | Portrait persistence | C03 | Verified-Scenario | [Proof](../qa/PHASE_9_FILED_PLATE.md) · One mixed profile, two same-day plates, council, list and historical cover across reload with and without the selected illustration. Country-specific missing defaults remain C03. |
| P9-S04 | Council change | D10 | Verified-Scenario | [Proof](../qa/PHASE_9_CHAIR.md) · Nine-member ballot changes leader and returns conflicting duty. Actual reassignment, rail settlement, receipts, cash, possessions and archive survive reload. |
| P9-S05 | Relationship | D02 | Verified-Scenario | [Proof](../qa/PHASE_9_CONSENT.md) · City, RETURN and MENTOR cover declined contact, optional repair, direct letter, real workmate and subsequent visit. Private words stay out of public history. |
| P9-S06 | City | D03 | Verified-Scenario | [Proof](../qa/PHASE_9_RETURN.md) · Notice board, agenda, restricted exhibition, open court, print table, separate fee and class, accept or leave, back to daily plan and reload. |
| P9-S07 | Workshop | E03 | Verified-Scenario | [Proof](../qa/PHASE_9_IMPORT.md) · Same career through interrupted lesson, simple and advanced changes, saved r1/r2, deliberate earlier payment, restart lesson and load. Both locales. |
| P9-S08 | Display outcomes | E10 | Implemented-Unverified | [Proof](../qa/PHASE_9_LIGHT.md) · Weather and flag lift with two actual holders, archive and zero new costs. Prior partial, failed and withdrawn results retained. Mixed-material capacity and refund variants pending. |
| P9-S09 | Ordinary matchday | E11 | Human-Review-Pending | [Proof](../qa/PHASE_9_SPECTATOR.md) · Independent home ticket, read-only reconstruction, private page and linked episodes passed in both languages. Russian task prepared. Enjoyment requires independent players. |
| P9-S10 | Away | E20 | Implemented-Unverified | [Proof](../qa/PHASE_9_PARTY.md) · Real group passenger can revisit the visiting end without a second ticket. Shift and ride verified after reload. Earlier fleets and refunds retained. More disruptions pending. |
| P9-S11 | Cultural exchange | E21 | Verified-Scenario | [Proof](../qa/PHASE_9_RENEWAL.md) · Northern Circuit. Refusal in 2026, no new letter without another attended visit, 2029 renewal, both histories and actual programmes. Alternate payment and refusal in EVENING. |
| P9-S12 | Regional start | F03 | Implemented-Unverified | [Proof](../qa/PHASE_9_STADIUM_STUDIES.md) · 401 regional openings, 332 distinct grounds. Matched study and fare before and after charge, two languages, no-kit control. Local plate variety and cultural review open. |
| P9-S13 | Institutional evolution | F02 | Verified-Scenario | [Proof](../qa/PHASE_9_RULINGS.md) · Domestic association. October hearing, November announcement and implementation, prior repeal and supersession with dates. All 54 pairs checked. |
| P9-S14 | Sports path | D04 | Verified-Scenario | [Proof](../qa/PHASE_9_COURT_CLOCK.md) · RU/EN cup and hall paths, new terms require consent, fee timing, withdrawal, result, recovery date, saved hours and history. |
| P9-S15 | Heritage | G01 | Verified-Scenario | [Proof](../qa/PHASE_9_PRINT_FILING.md) · Member grant, restricted host display, early return linked to exact accession and independent photographer day 30/31, save and reload in two locales. |
| P9-S16 | Quiet season | D05 | Implemented-Unverified | [Proof](../qa/PHASE_9_NEIGHBOURS.md) · 29 paid offseason follow-ups per active city path, linked to a real prior shift. Same high-level outcomes on two seeds. Independent quiet-week play pending. |
| P9-S17 | Long horizon | F11 | Implemented-Unverified | [Proof](../qa/PHASE_9_DATED_ENTRY.md) · The Serbian registration decision and the Belarusian late admission (LATER_VOLUNTEER) now have matched long replays. Broader seeds, strategies and qualitative judgments remain open. |
| P9-S18 | Accessibility | B05 | Implemented-Unverified | [Proof](../qa/PHASE_9_BETWEEN.md) · Between fixtures and active clock tested in both languages and both scales through live window changes. Full route and focus matrix open. |
| P9-S19 | Performance | E13 | Verified-Scenario | [Proof](../qa/PHASE_9_PAIR_NATIVE.md) · Crowded and sparse sectors, presets, two-sector archive, 40 resize checks and 96 warm opens on one Intel Mac. p95 passed the reference criterion. p99 reached 31.436 ms in fallback. |
| P9-S20 | Recovery | A07 | Verified-Scenario | [Proof](../qa/PHASE_9_WRITERS.md) · Phase 8 v16, current slot, compressed predecessors, external collision and real I/O errors, protected weekly rotation and explicit reload. Optimistic protection only. |
| P9-S21 | Export | H01 | Verified-Scenario | [Proof](../qa/PHASE_9_MAC.md) · 468734f8 Intel Mac only. 387 app files restored exactly, 268 in-pack entries, six routed launches, two languages, empty catalog and explicit fallback, restart and checksums. Other hardware open. |
| P9-S22 | Rights & human QA | H02 | Planned | evidence/P9-S22/ |
| P9-R002 | P8-002 Use stable immutable entity IDs. display names, localization and affiliation can change without altering references. | F01 | Planned | Regression required · V001 · f2bef78, 419a9d6 |
| P9-R004 | P8-004 Initialize the 2026–27 era with date-aware data, including calendar-year competitions and appropriate season boundaries. | F01 | Planned | Regression required · V001 · f2bef78, 3ab41f8, 0c03afb |
| P9-R005 | P8-005 Separate active playable world simulation from lower-detail background regions. promote background entities without losing their history. | F11 | Planned | Incomplete · V001 · 0c03afb |
| P9-R006 | P8-006 Define regional pack versioning, schema validation, deterministic generation and documented data sources. | G02 | Planned | Incomplete · V001 · f2bef78, 3ab41f8, 0c03afb |
| P9-R008 | P8-008 Keep clubs, organizations and people persistent across promotion, relegation, opening and closure of competitions. | F01 | Planned | Regression required · V001 · 3ab41f8, 0c03afb |
| P9-R009 | P8-009 Maintain a searchable world directory with meaningful locations, club identities and regional context. | F01 | Planned | Incomplete · V001 · f2bef78, b6e9658, 72db665, 0c03afb |
| P9-R010 | P8-010 Preserve the existing four-club and early-campaign functionality as the first regression baseline. | A02 | Planned | Regression required · V001 · e207e86 |
| P9-R011 | P8-011 Wave A: prioritize Russia, Serbia, Bosnia and Herzegovina, Croatia, Slovenia, Montenegro and North Macedonia. | F01 | Planned | Incomplete · V011 · 3ab41f8, 37e7bbc |
| P9-R012 | P8-012 Complete Wave A coverage of Poland, Czechia, Slovakia, Germany, Italy and England with verified available information. | F01 | Planned | Incomplete · V011 · 8ab1502, 3ab41f8, 6807043, 3f6bcae, 7ea511f |
| P9-R013 | P8-013 Wave B: Spain, Portugal, France, Netherlands, Belgium, Austria, Switzerland, Greece and Türkiye. | F01 | Planned | Incomplete · V011 · 35b6bb0, ac94863, 026845d, c79b08a |
| P9-R014 | P8-014 Complete Wave B coverage of Hungary, Romania, Bulgaria, Ukraine, Belarus, Armenia, Azerbaijan, Georgia and Kazakhstan. | F01 | Planned | Incomplete · V011 · 999716f, 1491996, 88e7b8b, 2c1e86d |
| P9-R015 | P8-015 Wave C: Brazil, Argentina, Uruguay, additional South America, Scandinavia, Baltic countries and additional European regions. | F01 | Planned | Incomplete · V011 · 4117235, abf1ae5, e4c3910 |
| P9-R016 | P8-016 Expand selected North African and other global football regions using research-backed content rather than uniform stereotypes. | F03 | Planned | Incomplete · V011 · 8a5b444, 135ddc1 |
| P9-R017 | P8-017 Provide two or three divisions for major priority football countries where appropriate, and at least an authentic top-tier ecosystem for smaller supported countries. | F01 | Planned | Incomplete · V011 · 3ab41f8, 37e7bbc, e78d0ce, 4117235, 8a5b444 |
| P9-R018 | P8-018 Keep each expansion wave independently playable, validated and performance-tested before treating coverage as complete. | F11 | Planned | Incomplete · V011 · 3ab41f8, d9ff18b, 86baf2d, e78d0ce, 4117235, 8a5b444 |
| P9-R019 | P8-019 Clearly label playable, background-only, partially researched and planned regions. do not misrepresent unfinished packs. | C01 | Planned | Regression required · V011 · f2bef78, 3ab41f8, 4117235, 8a5b444 |
| P9-R020 | P8-020 Choose actual starting club and city data from verified season records. do not presume current divisional membership from older lists. | F01 | Planned | Incomplete · V011 · c2a5954 |
| P9-R021 | P8-021 Maintain real city and country geography where verified. use an original map style with labels and appropriate flags beside cities. | F01 | Planned | Incomplete · V021 · b4a056f |
| P9-R027 | P8-027 Use regionally diverse portrait assets, including broad variation within every country and people with mixed origins. never make appearance determine citizenship or behavior. | C03 | Planned | Incomplete · V021 · 5ec905d, 02073ca, 2ce5b6d, fd6d0b6, 3cae87d |
| P9-R028 | P8-028 Provide localized city and person names, alternative spellings and transliteration with safe fallback. | F03 | Planned | Regression required · V021 · f2bef78 |
| P9-R307 | P8-307 Avoid generic nested cards and repetitive labels. prioritize content, action and decision clarity. | B04 | Planned | Incomplete · V301 · 6f4565e, 69c3a5e0 |
| P9-R348 | P8-348 Make cities culturally distinct through original architecture, identity, population characteristics and football traditions. | D03 | Planned | Incomplete · V338 · 94d2482, 56466c8, ba10b80 |
| P9-R417 | P8-417 Prioritize original, legally cleared visual and audio material. | H02 | Planned | Incomplete · V405 · ab31dc20 |
| P9-R420 | P8-420 Verify every supported matchday lifestyle remains enjoyable independently of organizational leadership through actual playtesting. | H03 | Blocked | External blocker · V405 · e207e86 |
| P9-R572 | P8-572 Implement Russia with varied attitudes toward governance, supporter identification requirements, boycotts, institutional authority and politics. | F02 | Planned | Regression required · V563 · e207e86 |
| P9-R576 | P8-576 Research analogous distinctions in France, Belgium, Switzerland, Greece, the Balkans, Caucasus, Central Asia, South America and other supported regions. | F01 | Planned | Incomplete · V563 · 4117235, abf1ae5, e4c3910 |
| P9-R577 | P8-577 Introduce regional content only after documenting relevant historical context and uncertainty. | F01 | Planned | Incomplete · V563 · f8dac33, 9f89d87, c79b08a, 361b4bd, 1491996, 88e7b8b, 6807043, 3f6bcae, 7ea511f, bae09c9, 87aa46f, 71f8528, 4117235, abf1ae5, e4c3910, 8a5b444, 135ddc1 |
| P9-R583 | P8-583 Introduce historical international connections with documented origins and evolving significance. fictional ties are clearly distinguished. | E21 | Planned | Incomplete · V581 · 4e35553, 168b2db |
| P9-R589 | P8-589 Implement shared cultural exhibitions, charity initiatives, creative projects and amateur sporting events. | E21 | Planned | Regression required · V581 · 4e35553, 168b2db, f2dc108, b8b25967 |
