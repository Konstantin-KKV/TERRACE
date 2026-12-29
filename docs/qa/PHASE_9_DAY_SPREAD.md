# Read the terms of a day alongside the next trip

[Weekly calendar](PHASE_9_PLANNER.md) · [Single Sunday](PHASE_9_SINGLE_SUNDAY.md)

On 7 August 2026 in Freiburg's away fixture preview, scrolling to the family options left the facing travel sheet empty. Keep the existing day and fixture controls together on a single scroll range. When a sheet reaches its last line, the content follows the bottom of the viewport until the taller sheet has finished. The paper retains its original height, grain and position. Extra space above the spread is still available when returning. No additional scrolling container, duplicate controls, smaller type or second copy of the quote.

The journal temporarily reparents the existing controls. The first implementation disconnected more than once. The replacement pairs signal subscriptions with tree entry and exit, checks visibility during a page turn and returns to a focused button's actual position if the built-in follow focus missed it.

## Native comparison

Use the isolated personal slots for the single Sunday and winter interval with `tools/qa/phase9_day_spread.gd`. For the earlier build the observation flag reports gaps without failing early. The probe samples both sheets at the top, quarter, middle, three quarters and foot. A gap means that over 40 logical pixels of the expected area of the shorter of the viewport and the occupied body bounds are missing. This measures the bounds of content, not glyphs or aesthetic quality.

* Before, studio203 recorded 48 gaps among 120 checks in Russian. At the first fixture probe, asking the one eligible target to focus itself again produced eight spurious focus failures. Releasing it first in studio204 retained eight gaps in 20 tests and all eight new focus requests were visible.
* After, studio206b measured 240 positions and 96 deliberate off-screen focus requests with zero gaps or lost buttons, including 7 August, 1 October and the 4 November interval. Both locales. Standard and 125% layout. The August client resized live across 1280×720, 1366×768, 1920×1080 and back. The two other dates opened at 1280×720 RU and 1920×1080 EN. Reading and resizing preserved the saved career.
* Thirteen paths per language cover those three probes, both single Sundays, recovery or release, permit, household, print visit, ten-year anniversary and both orders of a road and family conflict. The original two household scripts reused one output name. studio209 repeated both separately in each language, retaining independent logs. All 26 different paths passed. Client build clean. 275 selected persistence and 447 simulation cases passed.
* Inspect studio201/one-road-ru/01-terms.png alongside studio206b/one-road-ru/01-terms.png. The trip now shows its three-hour travel legs and seven hours on matchday while the individual Sunday and longer commitment are visible. Profile still wraps onto an extra row in this case. Other journal and department layouts need their own checks.
