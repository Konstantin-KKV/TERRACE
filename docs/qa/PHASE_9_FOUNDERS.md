# Phase 9 · Eleven founding chairs

At [the preceding checkpoint](PHASE_9_FILED_PLATE.md) eleven of the sixteen standalone country starts opened with initials for every member. Each now has one illustrated founding chair from the supplied production kit. These are explicit assignments to the original fictional person. Holding the office, changing language, reordering a list or inheriting a seat does not confer that portrait. No campaign field, attribute or private player choice changes.

The [country matrix](PHASE_9_COUNTRY_PRINTS.csv) now records 443 assigned people among 1,610 founders in 401 groups. 1,167 still use initials. [281 outstanding requests](PHASE_9_FOUNDER_REQUESTS.csv) cover the remaining opening chairs only. Other unillustrated members, later arrivals and retirements still require work.

## Source and constraints

- P-484 through P-494 have pinned source IDs and SHA-256 values in regional-founding-chairs.json. Roster slots are checked independently by the staging utility and application. The original source PNGs remain in private storage. No public release enabled.
- From the 253 unassigned documented cells we visually screened over 120 candidates. We avoided prominent flags, club graphics, obscured eyes and close repetitions. As a secondary check, 12×12 luminance samples with 4×4 points per patch were compared against existing illustrations. The highest sampled correlation in the batch was 0.653 rounded up, and below 0.787 against the earlier pool. Similar framing is still common. This screen cannot establish unique likeness or provenance.
- No face analysis for origin, personal details, ability or worldview. The source does not establish age or presentation metadata. The 242 other cells should not be automatically distributed. Independent art review and rights remain pending.

## Reproduction on the development installation

1. Run tools/qa/stage_founder_portraits.py KIT LIBRARY --chairs in the private install. First pass installed 11, second installed zero. The library check reconciled 688 internal files. The phase9_portraits.py audit found 505 individual source files including readers and personal alternatives. These counts use different populations from the opening cast.
2. Repeat Country_starts_keep_their_founding_register and phase9_country_prints.py as in the previous checkpoint. Seed 99, compressed round trip, second seed 2026. Evidence under Local-TERRACE/p9/register69 and printcounts69.
3. Build step69 without errors or warnings. 436 simulation, 16 focused persistence, one additional roster check, four identity utility and 33 Phase 9 Python checks passed.
4. Native phase9_founder.gd --chair=ID with 602, 703, 802, 902, 1002, 1102, 1204, 1301, 1403, 1503 and 1604, alternating RU 1280×720 and EN 1920×1080. Each actual campaign showed the right credit, matching seat and register, visible framing and identical print after manual save and reload. An additional RU launch for 602 with --no-chair-art on the previous library proved the initials fallback through reload. See fit69 for 12 logs and 24 captures. The preceding 432 default illustrations were exercised separately at step68.
