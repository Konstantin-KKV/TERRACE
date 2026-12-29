# P9-G02 • Opening the file that was reviewed

## Confirmed failure

At 6aee2427 the editor keyed confirmation only by name. In a new isolated RU profile with no campaign slot, type 457 into the draft and select a copy of league 9001 named season.json. Press Open file. During the warning replace the test copy with the valid 9002 module. The second press silently discarded 457 and opened Copa Mar with 300. See fit389/baseline. No actual user file is used.

## Contract for players and pack authors

Continue to use [the existing v1/v2 editor](../production/PHASE_8_LOCAL_WORLDS.md). A new export, including **Copy league**, creates two adjacent files in the local worlds directory. Keep the .checked.json document and its .checked.json.sha256 companion together. The sidecar contains the lowercase SHA-256 of the entire JSON byte sequence plus a newline. A missing or mismatched companion blocks opening and merging that copy. Restore both from the same export. Retain the original when editing.

A plain .json copy under a separate name remains the editable authoring format. A plain file without a companion reads as **no checksum**. If it has an adjacent checksum the editor checks it too. Both variants use the exact same strict JSON and world-building validation. The editor displays a short identifier for comparison and compares all 64 hexadecimal characters. Checksums detect incidental damage. They do not authenticate an author or grant any rights. Every world still declares fictional-local scope. Neither package type can introduce scripts, external resources, network requests or authored art replacements.

Only immediate regular JSON names are accepted, with control and formatting characters, path components, links and marked file devices excluded. The bounded reader validates the 64 KiB limit before allocating. A file is parsed from the bytes used for comparison. Scratch output is created exclusively, with a unique file name and the companion written before the JSON enters the picker. Incomplete writes cannot be listed as campaigns. An interrupted write can leave a .part or an unattached companion. Neither is offered in the menu. The checks are for a private local folder, with no claim of OS isolation against concurrent hostile filesystem changes.

A dirty draft is protected by filename, full digest and companion status. The warning shows the incoming league. A different valid file requires a new review. A failed parse, edit, changed selection or merge clears any prior agreement. The current draft and the original source both survive an integrity failure. Existing slot protections and frozen registers are unchanged.

## Verification

- Build clean. All 501 simulation tests and 24 filtered persistence tests passed. The latter cover original league schedules and migration, round trips, ordinary files, stale identity, missing/damaged digests, malformed/oversize input, leaf paths, list limit, repeated writes and Unix link rejection. No Windows filesystem verification.
- Recreate synthetic inputs via Sandbox_upgrade_two_independent_copies with TERRACE_QA_PACK_OUT. Pass that directory to TERRACE_QA_PACK_SOURCE. Run phase9_local_files.gd, phase8_local_modules.gd and phase8_sandbox_route.gd using isolated profiles. The first script's --baseline flag is only for the earlier build.
- In fit391 all six native runs passed, RU 1280×720 and EN 1920×1080 with 28 screenshots. The replaced module now leaves 457 intact until explicit review of Copa Mar. A second edited draft retains 711 on both open and merge checksum failures. The old v1 migration, independent league copies, merging, occupied slot guard, one-day advance and save/resume retained two leagues, eight local clubs and 36 opening fixtures. No campaign slot was written in the failure route.
- The [separate recovery run](../production/PHASE_9_RECOVERY_POINTS.md) tested the prior 89b4daf8 tree, 3,540 tests in 840.56 seconds. It predates the file changes above.
