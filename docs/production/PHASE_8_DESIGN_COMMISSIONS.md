# Independent design work in the personal diary

P8-276 to P8-279 now have a playable group commission path in the pilot. Contract terms, materials, fees, deadlines and reputation weights are fictional tuning values.

## Decisions and records

- Use **Personal career → Design commissions** or **Личная карьера → Заказы на эскизы**. At a real home fixture between 5 and 45 days away, a solvent supporter group with holders and an independent reviewer can offer work to an artist of that club. Nonmembers are eligible. The career accepts one job at a time and answers each fixture once. Group offers favour outside artists and rotate available clients by previous contact.
- Compare a compact or wide lower-block job and decide whether to share it with a named cultural worker. A collaborator contributes the lower strip, saves one hour of the artist's time and receives four units from the same fee. An accepted brief reserves the quoted labour budget from the client. A declined brief costs nothing. Separate material estimates constrain review and tell the client what later production would cost.
- Design the two rows with a four-pattern choice, colour pair, emblem stock, width, placement and title. The real stand geometry, material estimate, participant minimum, quality estimate and stadium rehearsal drive the proof. A private draft can be kept and reopened. Submitting a reviewed edition spends the artist's free hours and authorizes credited in-campaign use if approved. Tomorrow's submission requires a current review.
- The reviewer checks width, contrast, material ceiling, crew and a visible change from the last approved pattern for this group. One correction costs another hour. A second failed review, withdrawal, lost client team or deadline releases the full reserve exactly once. Time already worked stays on the diary. The deadline is four days before the fixture and expires on the following day, including during organization play.
- Approval creates an ordinary client-owned workshop project with immutable first revision, author, credited collaborator and reviewer. The private reserve settles to the artist and any contributor. The client can separately commission a display. The artist gains no authority over group money, membership or leadership. The portfolio distinguishes submissions from the approved drawing and counts recorded partial or complete deployments of that edition. Published work contributes to existing workshop practice. Quality and first-pass delivery improve future fees. Rejection and lateness reduce standing.
- Optional format 65 saves the career's commission list only after a response. Loading checks real client and fixture, dated decisions and proof details, separate private receipts, exact settlement and original workshop layers. The original signed work survives changes to the group project or later contributor departure.

## Evidence

- The solution built without warnings. The focused run passed 178 persistence and 18 simulation tests. Eleven new cases in `DesignCommissionTests` include all settlement outcomes, stale terms, family and study competing for time, an unsent draft, distinct two-row patterns, repeat rejection, tampered saves, contributor departure, delivery, later workshop revision and paid use.
- The independent artist completed jobs in years 0, 1, 2, 5, 10 and 25 on pilot seed 99, with compressed reloads after each, no membership or office, a higher later fee and the workshop practice threshold reached. This checks recurrence and history. Long-campaign engagement still needs player assessment.
- `tools/qa/phase8_design_commissions_route.gd` passed native Godot 4.7.2 pointer and keyboard routes in RU at 1280×720 and EN at 1920×1080 with isolated saves. Yuri Gromov kept a private draft, reloaded, submitted a low-contrast print, reloaded for correction, received 12 for three hours and credited Aida Karimova with four for the stripe. The client workshop showed Mikhail Orlov as reviewer. A separate production order and a played fixture gave the portfolio one real display. Evidence frames include `02-saved`, `03-revision`, `05-portfolio`, `06-credit` and `07-played`.
- Additional native branches cover declining the appointment in RU with no payment and missing the deadline in EN with the full 16 returned to the group.

## Limits

This block implements one family of supporter-group jobs, in a constrained lower-block editor with one optional contributor. Separate club offices, independent outside clients, artist-initiated cold pitches, other formats and cross-border exhibitions remain open. The in-game approval covers only the fictional campaign. No upload or publication is involved.

## Follow-up audit

Five malformed saves reproduced two gaps. Two had extra transfers under a different category through a released reserve or a declined job. Three changed a compact order's publication event, same-day review order or same-day debit order. Loading now checks the reserve account independently of transaction category, walks the two timelines in order, and requires the original public creation event linking the approved design, client and artist. The small job test advances an actual day, rejects yesterday's terms and repeats signing and submission without a second debit, fee or identifier.

The native route also injects a delayed confirmation signal after the player backs out. That signal previously declined the brief. The desk now consumes a specific pending decision once and ignores hidden or dismissed actions. The route repeats the callback after a refusal, a requested revision and an approval. These checks use the existing version 65 fields.

The follow-up build had zero warnings or errors. All 201 focused checks passed, including the five added cases. The native RU 1280×720 decline and overdue paths retained zero payment and returned 16 respectively. The EN 1920×1080 correction and deployment path retained one artist fee of 12, a collaborator payment of four, three working hours and one recorded display.
