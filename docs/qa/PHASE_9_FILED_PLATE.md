# Phase 9 · Portable portraits and the opening rosters

## Two installations, one save

A saved P-267 was silently replaced with a different photograph when only that PNG was missing. The dated biography cover also allowed an empty image. The corrected lookup preserves the filed number and uses a consistent initials stamp across the personal profile, council, list, dossier and historical cover. A visible localized notice identifies the missing file. Removing the choice explicitly restores the original with a new dated entry. The campaign, original art and device preferences stay separate.

- The mixed profile uses a fictional chair with two citizenship fields, two ancestry fields and two languages. The two campaign choices, P-266 then P-267, share a day. The test verifies private history order and exclusion from group history. No identity attribute selects a face.
- Local proof under Local-TERRACE/p9. Generate mixed.json through Mixed_profile_keeps_private_plates with TERRACE_QA_VOICE_OUT. Compare the internal library and an isolated copy without portraits/circuit/P-267.png. studio67red failed on the wrong photograph. studio67withdraw caught a stale notice after restoring it. The original source library remained intact.
- Final native step68 and studio68, four isolated runs of phase9_filed_plate.gd at RU 1280×720 and EN 1920×1080 with and without that file. Keyboard and pointer. The profile, earlier image, dated cover, council seats and list agree. Reading and switching modes preserve the entire save. Explicit withdrawal leaves all three portrait entries, identity and cash intact through reload.
- fit68 also passed P-267 → P-266 → original in a new career, local choice, Niš, all 67 linked groups (264), Ibai (64), Neretva (56) and Berezina (48). Those four large sweeps covered the 432 assigned starting identities before and after reload. The extra Niš check overlaps. Native tests used the internal art library on one Intel Mac. No independent appearance approval.
- 16 focused persistence checks, separate country register test and 33 Phase 9 Python checks passed. The full 3,287-test control in [recovery points](../production/PHASE_9_RECOVERY_POINTS.md) belongs to 7a154334.

## Measured gaps at this checkpoint

[Country matrix](PHASE_9_COUNTRY_PRINTS.csv) and [priority requests](PHASE_9_FOUNDER_REQUESTS.csv) cover the default founding cast in country starts. The 16 starts have 401 groups and 1,610 members. 432 have distinct assigned documentary illustration slots in five starts. 1,178 use initials across eleven starts, including 292 opening chairs. No reused assignment or source digest was found in the covered set. The earlier [supply audit](PHASE_9_PRINTS.md) also contains founders outside these routes, three readers and 48 private choices.

Run Country_starts_keep_their_founding_register with TERRACE_QA_FOUNDER_OUT set to an empty absolute folder. Compare seed 99, its compressed reload and seed 2026. Run python3 -B tools/qa/phase9_country_prints.py REGISTER.json PRINTS.csv NEW_FOLDER with its register.json and the verified supplier register. Local evidence is in register68, nis2 and printcounts68. Identifiers refer to fictional defaults. Requests count subjects without a dedicated illustration, with no inference about how a person should look.

There are only 253 further unassigned non-global source cells with pending review metadata, before checking composition and duplicates. Keep global and undocumented originals reserved. Further visual review, later intakes and retirements, assignment, legal clearance and commercial use remain open.

These counts describe f139f518. The two linked tables now track the [next eleven permanent assignments](PHASE_9_FOUNDERS.md).
