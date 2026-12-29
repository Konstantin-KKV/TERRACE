# C02 · Practice guidance, isolation and measurement

Show me moves keyboard focus to the current instruction and scrolls the target into view on request. It rechecks the context before moving focus. Disabled, hidden or stale targets are ignored. It cannot activate the target, pay, or travel. The initial coverage is the personal career and the workshop order exercise. A skipped payment leaves the deadline missed. Wrong sheets and a new design revision do not count as completion.

## Native checks

- RU 1280×720 keyboard and EN 1920×1080 pointer, `phase9_guided.gd`. Hide hints, return, visit the wrong chapter, locate nine real controls, verify they are inside the viewport and unchanged objective after focusing. Study logistics, pay for the home ticket, verify 66 remains, exit and resume at step five. Advance, filter Matches, use the actual attendance record to find the stamp. The separate EN career route exercises the existing flow without the locator.
- `phase8_study_match_route.gd` RU 720p with moving display and EN 1080p with reduced motion, past forecast and manual archive flags. Review the saved artwork, reserve 36 cells for 72, confirm 2/3 participants and 24 raised, find the actual outcome, resume, replay from the beginning and deliberately miss the order window. The sentinel and weekly slots stay intact.
- `phase8_study_route.gd` RU and EN 720p. Test paid information, hint preference, source selection, fresh replay, untouched campaign. The EN --damage case writes a truncated JSON object only in the new isolated test directory. Expected JSON warning, failed restore, disabled save, original corrupt bytes and campaign both preserved.
- `phase8_study_career_route.gd --join --withdraw --keyboard` RU without the trace variable. Withdrawal still works and no lesson counters appear.
- [23 practice visits](PHASE_9_LESSONS.csv) in seven automated scripts. 11 restorations, one intentional failed restoration, seven newly completed exercises, two missed print windows and 18 observed locator requests. The [first-session brief](PHASE_9_FIRST_SESSION_RU.md) awaits independent participants.

## Local diagnostics

Both `TERRACE_QA_STUDY_TRACE=1` and the existing user argument `--qa-draw` are required. The opt-in emits local Godot console lines restricted to a module, fixed event and integer counters. There is no network destination or analytics file. Run `python3 -B tools/qa/phase9_lessons.py` with the capture directories containing run.log. Three negative and positive parser tests run via `python3 -B tools/qa/test_phase9_lessons.py`.

Time begins with a practice scene, including initial binding and load. Clicks and non-echo key presses count root input. Presses count observed enabled controls up to objective completion, including keyboard activations. Repeated visits to a previously selected navigation or chapter button after a different destination count as returns. Child windows can consume input. Explicit incomplete exits, interruptions and eventual completion are distinct. A hard kill cannot emit an exit. Only the match practice print cutoff is coded as a missed deadline so far. Automated timings and exits cannot measure human confusion or abandonment. No numerical target has been set.
