# P0 · Unreadable 2031 admission after a members' vote

## Reproduce

On restored c223eb4e run the simulation harness with `--career-horizon 10 99 NEW_FOLDER council`. The real five-year save (format 266, compressed SHA-256 96efea1a7de56fd08b9f9f3ac6763cab568b62c79327f400b9d3c43c7368e6a6) is written and fails to load. Repeated with `--career-cadence 10 99 ANOTHER_FOLDER council fortnight`. Both files were identical. The issue also reproduced in a short two-sided ballot test on 3ce28a54.

Railway Terrace Group chose open admission on 20 March 2030, 2–0. The September application correctly cited the vote. The load validator required three related entities for every settlement. A members' vote cites the question and group, followed by its signed personal duty record. Only a negotiated leadership decision has the third reference. The old check also accepted an unrelated ID in that third position.

## Correction

Preserve the actual writer, history, dates and save version. Require a single applicable proof path. For a members' vote verify the actual duty, body, date and result with the vote receipt between settlement and nomination in recording order. For negotiation verify the precise decision, group, dispute, terms, result and date. Existing full duty and candidacy validators still run. Do not copy a result into a new motion.

All three added tests failed before the fix. Both sides of a same-day resolution now survive, while a missing vote, wrong organization, extra reference, false count, late receipt, public settlement or borrowed leadership identifier fail. 39 initial and 346 broader filtered cases including the new tests passed, with zero skipped. These are overlapping runs.

The two ten-year harness campaigns (99 fortnight and 2026 fixture) serialized and reloaded all three checkpoints. Both the one- and five-year files for seed 99 match their earlier control files byte for byte. Native tools/qa/phase9_ballot.gd opened the **original failing** control copy in RU 1280×720 and EN 1920×1080 at 100% in the [same environment](PHASE_9_CONTROL.md). Read duties and membership, saved, reloaded, advanced one day and reloaded again. The exact vote, private minute and nomination survived. Both next-day hashes were 6702aef546fecb8bb1342a6e36b0ed23a35a3251c20ca9a6494402bf8ba459a5. Local evidence is under control/h99council, cad7, cad12 and studio12b/source-{ru,en}. The first QA script had a split lambda syntax error, corrected before either passing run.
