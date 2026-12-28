# V420 · Which rule applied when I asked to join?

P8-043 · Partial. The entrance policy now changes an actual admission. Founding evidence, goals and an introduction for unaffiliated supporters still need a separate check.

## Decision and dates

A signed council decision applies when a bid is filed, including on the day of settlement. The offer keeps a link to the original minute. Pending bids without an article retain their old route. This includes earlier saves, even if a settlement is already present. The list of eligible sponsors still follows current governance. A leader can make a documented exception at the existing cost of ten confidence.

* Under the member's-word rule the group cannot use attendance instead of a recommendation.
* Under open admission a paid home visit with actual group attendance supports one trial. An unused booking, an away result or another candidate's used place cannot fill it. Existing claims for repeated missed away places remain in force.
* An applicant who applied in person must also enter the ground. On an unsigned bid the original review schedule is unchanged. For an open-door application with no sponsor the review follows the day's match results. A July 3 application can qualify at the July 10 match, even on the last day of the review. Starting a career as a former group-mode applicant later does not rewrite the old trial.

Only bids carrying a settlement require format 266. Validation checks the settlement, nomination order, signatures, spent slots, paid visit and personal stamp. A damaged reference, changed vote, missing signature, swapped signer and format rollback were rejected in isolated copies.

## Reproduction and corrections

Run the Admission_article tests with TERRACE_QA_PRIORITIES_OUT pointing at a fresh absolute folder. Pass one file via TERRACE_QA_CAREER_SLOT to tools/qa/phase8_admission_article.gd. Use --capacity for council files and no mode flag for personal saves. The test uses a fresh user directory, checks the original file hash, saves and reloads.

| July scenario | Flags in addition to the mode | Result |
|---|---|---|
| open, prior | --ready | Trial with a paid proof or the older route, no extra debit |
| absent | none | A score alone does not qualify |
| word | --word | No trial offered |
| private-both, private-auto | --ready | Both parties attended, including a group that booked autonomously |
| private-home, private-poor | none | Missing applicant or group, application declined |
| private-word | --word | Even both visits do not supersede the rule |

The first missing-group control actually bought its own banner. The low-cash control and the independent purchase now run side by side. The initial malformed JSON test was changed to a validly typed wrong ID to exercise the loader's semantic check. The first eight council runs selected an unrelated prospect from the launch world. Explicitly selecting Nikita proved the cause. The production loader now resets the old selection. The final test requires the pending file to be selected without intervention.

Local evidence under Local-TERRACE/p8. The 1045 series covered all nine scenarios in Russian at 1280×720 and in English at 1920×1080. The final signature checks and later-career correction were tested in doors1046 and studio1047 (open, word, private-both and private-home in both languages). See step1047, sim1047 and council1047 for the final build and regressions. The focused set includes the new tests.

The preceding recovery at 4273b9db passed the clean build, 427 simulation and 2,379 persistence tests, Git verification and file hashes. It predates V419 and this change. No external acceptance is implied.
