# TERRACE campaign screen plan

TERRACE is a management game about a football supporter group. The ordinary rhythm is to read the situation, speak to people, commit resources, attend or act, and live with the consequences. A fixture sets a deadline. The group is the subject of the interface.

## Six design requirements

1. **Decision hierarchy.** The first screen identifies the next decision and its deadline. Secondary tasks follow by urgency. Lead with the change in the campaign that made this decision relevant.
2. **People with stakes.** Name who can help, who is affected, and who has a stated objection. Keep unknown positions visible as uncertainty. Use links to people and evidence wherever those details change a decision.
3. **Comparable consequences.** Put each option's cost, available people, requirements and consequences side by side. Give projections and actual outcomes separate labels. Show what remains possible after committing.
4. **Type and visual language.** Use Roboto Condensed for display, IBM Plex Sans for body text and controls, and PT Serif for editorial and document titles. Use club colour as a restrained accent. Take composition cues from match tickets, supporter publications, stand plans and meeting minutes. Visual elements should carry information or help someone navigate.
5. **Depth on request.** Keep facts necessary for the decision on the first layer. Open rules, testimony, records, budget lines and calculations from the corresponding question. Keep actions and back navigation usable by keyboard.
6. **Real inputs and state changes.** Use the Godot campaign and its saved history as sources. Show open, committed, and resolved states, including setbacks. Verify on desktop at 1920×1080 and 1280×720. Check long Cyrillic names, contrasting labels, focus, and disabled options with actionable reasons.

Review each screen for repeated card grids, decorative badges, invented microcopy, the same heading twice, and competing primary actions. A sports motif earns its space by helping the player understand or act.

## Screen map

Options are compared and chosen in the Group Room; Matchday Planning shows the committed plan of the day at the ground. Owner decision of 3 December 2026, recorded in `SCREEN_STRUCTURE.md`.

| Screen | Player question | First layer | Further detail |
|---|---|---|---|
| Group Room | What needs attention today, and which option do we take? | One live dilemma, its deadline, people, available funds, and the options side by side with their requirements and new balance | Secondary decisions and recent consequences |
| Matchday Planning | What did it take to put on the display, and what happened at the ground? | The dated match ticket and payment, plus a stand sketch of projected or actual participation | Bookings, access, roster, partner terms and actual outcome. Timed activity needs recorded match timings. |
| Assembly and People | Who wants what and who has a say? | The question, stated positions and voting authority | Membership, memories, motives and previous decisions |
| Relationships | Can I rely on this group? | Directional tier, its plain-language basis and an available action | The evidence iceberg, source dates, uncertainty, corroboration and contradictions |
| Terrace Workshop | What are we making and how will it be used? | Current object, makers, materials, capacity and deadline | Revisions, appearances, condition and provenance |
| Ledger and Archive | How did this happen? | Dated ledger or campaign record with a link to the originating action | Payment restrictions, settled obligations, clubs, places and historical evidence |
| Personal Career | What can this supporter do next? | Personal time, money, commitments and role in the group | Family, health, education, passport and member relationships |
| World and Calendar | Which date, venue or policy changes our options? | Relevant schedule or policy change and affected fixture | Standings, travel geography, institutional history and recovery |

## Production order

1. **Group Room and Matchday Planning.** Follow one home display into the next away fixture. Capture open, committed and resolved states with an actual setback. Explore two distinct compositions for the Group Room. Pass one direction into both screens and build it in Godot.
2. **Relationships.** Follow an offer of cooperation through the tier, underlying evidence and a reveal or refusal. Make the iceberg useful at the moment of choice.
3. **Assembly and People.** Follow one dispute from the first positions through the vote or negotiated decision. Make disagreement legible in both the current view and the historical account.
4. **Workshop, Ledger and Archive.** Follow one design from creation to use and one expense from commitment to its effect on cash or a restricted fund.
5. **Personal Career and World.** Follow one actual eligibility or calendar conflict through both campaign views, then test navigation across the full set of screens.

## Delivery and review

Codex assembles screenshots, fixture facts, wording, constraints and acceptance checks. Claude Design receives English briefs and produces editable compositions and state variations. Claude Code receives an English implementation brief and uses the existing Godot and simulation boundaries. Codex reviews the running game, checks the exact gameplay decision and save/reload, and publishes accepted work on a working branch.

The first delivery is one route through two screens. It includes the source design or handoff, real Godot states, screenshots at both target resolutions, and the result of a control-and-save smoke test. A first-time player should be able to identify the choice, who is affected, and what they risk before advancing time.

The Godot pass extends this route across the campaign. The relationship scale marks the observer's current tier beside the public record and the group's private sources. The cashbook, archive, and calendar link to the fixture referred to by the selected record. The personal shift and travel book shows each trip's pay date and the effect of changes in available hours before the match. These links and projections use campaign records and the existing eligibility rules.

The assembly puts an open leadership decision ahead of the roll and constitution. A contested question compares the declared sides, with the individual statements and sources of authority available on request. The workshop uses a dark stand board for the design and a separate work order for the projected cost, crew and preparation. The banner bench shows the selected cloth or the draft, with the actual carriers and expense. Its register leads directly to a fixture that still needs a booking.
