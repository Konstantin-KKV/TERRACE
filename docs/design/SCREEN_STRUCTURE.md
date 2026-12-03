# Screen structure proposal

Status: accepted by the owner on 3 December 2026 with option A (comparison stays in the Group Room). Closes review items 24 and 25 in `CONCEPT_06_REVIEW.md`. The open questions at the end are still open.

Sources: `docs/product/MASTER_SPECIFICATION.md` part XXII (three spatial layers, anti-slop rules, progressive disclosure), `docs/design/CAMPAIGN_SCREEN_PLAN.md` (eight screens), concept 06, `docs/design/REFERENCE_NOTES.md`.

## The problem

1. Concept 06 compares the two options inside the Group Room. `CAMPAIGN_SCREEN_PLAN.md` puts that comparison on Matchday Planning. If both keep it, two screens do the same job.
2. The navigation is four dead links. There is no model for reaching eight screens, and a tab bar of eight would be exactly the generic management UI the specification rules out.
3. The specification asks for three game spaces (World, City, Headquarters) that are "actual game spaces, not decorative backgrounds". The eight screens are not yet placed in them.

## Proposal in one paragraph

The player moves along three axes. **Time** is the calendar rail at the top of every screen. **Place** is a zoom between World, City and the places inside a city (headquarters, a stadium stand, the workshop). **Paper** is the documents the group keeps (minutes, ledger, register, archive, passport); they open from any name, sum or date and lie over the place they were opened from. Each of the eight screens is one place or one document, with its own composition. What they share is the material language, not the layout.

## Three axes

| Axis | What it is | How the player moves | Always visible |
|---|---|---|---|
| Time | Fixtures, deadlines, anniversaries, rule changes | Click a post on the rail; keys for previous and next fixture | The rail with the next deadline marked |
| Place | World → city → headquarters, stand, workshop, depot | Zoom in and out; a place opens when its decision needs it | A small locator (as in concept 06) saying where the player is |
| Paper | Minutes, ledger, register of members, archive, passport, rules | Click any name, sum, date or object; or open the drawer of documents | Nothing; documents appear when asked for |

A plain index of all screens still exists for keyboard and accessibility: one key opens a list of places and documents. It is a fallback, not the main navigation.

## The eight screens placed

| Screen (from the plan) | Axis and place | Composition (each different) | First layer |
|---|---|---|---|
| Group Room | Headquarters. The home screen. | Left: the space the current agenda item is about (stand block, fare lines, a person, a map). Right: the minutes. Concept 06. | The next decision, its deadline, people, money, options side by side |
| Matchday Planning | A stadium, on the day | The whole stand plan of that ground, with a match clock from 0' to 90' along the bottom. Layers: displays, banners, flags, people, stadium rules. No minutes. | Where everything stands and when it happens; what was committed and by whom |
| Assembly and People | Headquarters, the meeting | The assembly as seated rows, arranged by stated position on the question; unknown positions in a separate row. The register of members opens as a document. | The question, positions, who has a vote |
| Relationships | World or city, between groups | The iceberg cross-section (concept 04): tier above the water, evidence in dated layers below | The tier, its basis, one available action |
| Terrace Workshop | City, the workshop | A banner at real length laid along a long strip, scrolled sideways, with makers and materials along its edges | The object, its makers, materials, deadline |
| Ledger and Archive | Paper | Ledger: a book spread with dated lines. Archive: catalogue records of objects and events (wording, fixture, season, makers) | A dated line linked to the action that made it |
| Personal Career | Paper, the player's own | A passport spread with stamps for trips and events | Personal time, money, commitments |
| World and Calendar | World | A rail and route network, not a satellite map; the calendar is the rail opened full screen | The change in schedule or policy and the fixture it affects |

## Decision: where comparison lives (owner chose A)

**Option A (chosen).** The Group Room keeps the comparison, as in concept 06. Matchday Planning becomes the plan of the day at the ground: placement, timing, rules, and afterwards the actual outcome.
- For: the decision stays beside the people and the money; no jump between screens to choose. Concept 06 already works this way and has been checked at both resolutions.
- Against: the Group Room must switch its left half for every kind of agenda item, which makes it the most complex screen to build. `CAMPAIGN_SCREEN_PLAN.md` had its Group Room and Matchday rows rewritten to match.

**Option B (not chosen).** The Group Room shows only the dilemma, the deadline and the people; choosing happens on Matchday Planning, as the current plan says.
- For: matches the existing plan; each screen is simpler.
- Against: every matchday decision means a jump and back. Concept 06's main gain (the choice drawn on the stand next to the money) moves to a screen without the minutes.

## Concept 07: Matchday Planning

File: `docs/design/concepts/07-matchday-plan.html`. Linked both ways with concept 06; the state (open, committed, resolved) travels in the link.

- Plan of the group's block, large, with a locator of the whole ground. Layers: display, people, stadium rules (example only).
- Match clock band under the plan: before kick-off, 0'–90' with half-time, after. Lanes for the display and the group.
- The day's ticket on the right: fixture, kick-off, who is available or took part, what is paid for the day (stamped), commitments, and the outcome after the match.
- No option comparison. In the open state the display item links back to the Group Room.
- The brief gives no kick-off time, no minute for the display and no arrival times. Those fields say so; nothing was filled in.
- Checked in the browser at 1920×1080 and 1280×720 in all three states: no scroll, no overflow in the ticket, no console errors; the person card closes on Esc and returns focus. Labels on the clock scale are 0.8rem, about 10px at 1280: the same issue as review item 15.
- The flags route has no defined outcome in the brief, so a link from concept 06 after choosing flags opens concept 07 in the open state.

## Rules that stop the screens converging

1. No two screens share a composition. A new screen states which place or document it is before it is designed.
2. Every screen shows the rail. Nothing else is mandatory chrome.
3. Documents lie over places; they never replace the place they were opened from, and Esc returns to it.
4. A place appears only when the decision needs it. No decorative backgrounds.
5. Shared material language everywhere: pencil, ink, stamp; money as the largest type; club colour only for identity and paid commitments.

## Open questions

- Whether City is a drawn schematic of the real city (Moscow in the pilot) or an abstract diagram of the group's places. This touches the global-scope rule: real cities worldwide would each need drawing.
- Whether the group's headquarters is drawn as a room at all, or is only the Group Room's paper. The specification lists it as a space; concept 06 treats it as paper beside a space.
- Keyboard map for the three axes.

## First native Godot pass

The Group Room uses the minutes and the current fixture question from concept 06. Option rows compare count, cost, and the next away fare using the simulation's projections. A regular confirmation button makes the commitment. The ledger date is the date the payment was made. The stand and fare diagrams summarize counts and prices.

Matchday uses the day ticket and an attendance schematic from concept 07. The plan reflects the recorded commitment and the completed match. Match minutes and seat assignments need corresponding simulation data before they can be shown. An incomplete display keeps an outline of the planned pattern and the actual turnout. Detailed bookings and design controls open on request. The Group Room lets the player compare and submit a joint display when a partner is available.

Relationships gives the observer's tier, public sources, and the observer's own evidence distinct places. An open request links directly to the decision it concerns. The native pass keeps claims and their sources inside the existing observer-specific projection.

The visual check used the card display at 1280×720 and the flags route at 1920×1080. The flags route booked the following rail trip and left 59 units. The card display had two of four participants and left a 21-unit shortfall. Both routes were saved and reloaded. A third route confirmed a joint display directly in the Group Room. Both groups paid their agreed shares and all four participants took part. The relationship route changed a tier and unlocked an alternative after corroboration. The assembly, workshop, ledger, personal career, and world views still await their dedicated layouts.

## Group Room and Matchday revision

The Group Room opens on the decision for the next fixture. The display sketch counts available and empty places. Each option shows the projected turnout and the difference it makes to the next away fare before payment. The projected names use the same eligibility rules as the match outcome, including fixture permits and the group's boycott.

Matchday opens on the fixture and its payment record. The commitment date sits on the ticket, and the sketch shows actual turnout beside the planned pattern after the fixture. The prototypes for 06 and 07 share the paper, ink and typefaces. Their compositions follow the work of each screen. The match-clock experiment described above was dropped in this revision.
