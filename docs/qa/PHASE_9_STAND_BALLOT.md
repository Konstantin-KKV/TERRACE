# P9-F01.06 and F02.05 • A voice at a single meeting

This is a fictional council. Its founding declarations stay in the introductory register. A personal opinion shared with this group can now differ from those declarations. No answer is inferred from country, citizenship, ethnicity, residence or a private symbol.

## Reproduction and rules

- In the Belarus campaign choose the 301 group with seed 99. Book the first local cultural evening and enter a participant's personal career. The meeting takes place on 3 July 2026. A member present with voting rights can use the weekly opportunity through 16 July. Reading and declining to answer do nothing. Nothing stops the clock to demand a reply.
- Choose one of three responses. Support the return, keep the pause or explicitly abstain. No choice is preselected. Signing is final for this hearing. On the first signature only, the minimum save version rises to 319. A new group-restricted history entry links the person and the evening. No order, transfer, switch of role or change in private symbols is performed.
- On day 14 the council can call volunteers, keep the prior decision or consider eligible joint sponsors. The signed answer replaces only the voice for that participant in the count. One successful call can start recovery. The existing further hearing, eligibility limits and individual travel decisions still apply. The next meeting does not inherit this answer.
- On the same seed without intervention, the four voices give 2 in favour, 1 opposed and 1 documenting the event. In an independent personal-mode pair the first eligible Wednesday hearing is 29 July. Without a signature recovery begins. A signed request to keep the pause by the recorder makes it 2–2. The group remains in boycott. Both balances match the control.

## Verification

Run the persistence test filter `FullyQualifiedName~StandAnswer_` with `TERRACE_QA_PRIORITIES_OUT` set to an unused private directory. The seven cases include individual replacements 3–0, 2–2, 1–1 and 1–2, withdrawal of a stale opportunity, automatic resolution, subsequent review, and ten malformed or incomplete save variants. Both the JSON reader and the campaign validator can reject malformed input. Seven tests are included in the 155 focused persistence passes. All 501 simulation tests passed. Solution build had zero warnings and errors.

Run `tools/qa/phase9_stand_ballot.gd` with `TERRACE_QA_CAREER_SLOT` pointing to `answer.json` for the three choices and `count.json` with `--capacity` for the council. Use `--keyboard --large-ui` with either no choice switch, `--reopen` or `--abstain`. The client follows the week link, requires explicit choice, checks both funds, signs once, saves, reloads and reaches the exact diary record. The independent council starts from the same statement on 17 July. Its tied minute links back to the original signature through the archive.

Private run studio382, RU 1280×720 and EN 1920×1080 at 125%, eight launches and 24 captures. The first personal captures preserve the real focus position without moving the page to the control. The council and personal routes link to the same statement ID for the pause. The comparison uses a fixed synthetic campaign, not an estimate of general sentiment.

See [shared print](PHASE_9_SHARED_PRINT.md) for private belief and cooperation controls. Broader opinion changes in other settings, historical review, moderation and human acceptance remain open.
