# Phase 7 · verification record

## Integrated runtime ff8f845 · 15 December 2026

[7.1 evidence and scope](PHASE_71_CLOSURE.md) supersede earlier counts below. The live campaign script was executed in components. The final build and 735 managed cases passed. A two-worker sweep ran 129 direct script invocations. Another nine prepared-slot cases ran with fixture creation. The extra verification pass also repeats five direct cases. It includes the release asset allowlist, strategy and recurrence controls. The first sweep exposed one cohort isolation failure. A random directory suffix retained the occupied-slot guard. The separate retest and the entire second sweep passed. The [platform procedure](PHASE_71_PLATFORMS.md) is reproducible without the local orchestration scripts.

## Earlier integration · 4e743b4 · 15 December 2026

Runtime source `4e743b47e010c58fd2abd318017e7b386dbf30b0` on `mac/phase-7`. Intel macOS with Godot 4.7.2 .NET. The previous internal review at 92ed565 and Phase 6 checkpoint c5a1268 remain available. The [results](PHASE_7_MANDATES.md) and [matrix](PHASE_7_ACCEPTANCE_MATRIX.md) distinguish tested paths from remaining checks.

| Check | Evidence |
|---|---|
| Solution | Zero warnings or errors. 374 simulation and 340 persistence tests passed, zero failed or skipped. The fare and confirmation mutations reproduced a loader defect before the fix. All four payment and passenger mutations now fail to load. |
| Runtime | 129 individual headless Godot cases from the live pilot script and nine prepared checks. Locale, save and archive coverage are separate from visible playback. Four release asset tests, an export allowlist and four Windows export fixture tests. No Windows execution. |
| Windowed | Nine journeys in isolated profiles. Signed replies and election archives ran in RU and EN. A 2076 family appointment ran in both languages on each side of the change. The workshop, mixed materials, two holders and synthetic density checks ran in Russian. |
| Continuity | Five dates across nine policies and two seeds give 90 snapshots. Their two independent next-day continuations agreed. On all 90 previous snapshots, loading and advancing reproduced the recorded pre-change next-day hashes. This comparison covers those particular dates. |
| Independent starts | 28 observations across seven starts, two seeds and two horizons. Each pair of compressed saves matched. The 10-year continuation reloads at year two. |
| Scale | Two seasons, four densities, two seeds. 32 measured save files matched their recorded digests. Serrandia completed ten seasons with independent replay equality, 454 paid matchdays, 24 exchanges, 89 community bookings and 156 people. Without NPC planning the same comparison had no such bookings or exchanges and 48 people. |
| Export | Two pairs of isolated save and reload operations in the exported app, with private artwork and with embedded resources. Verified the universal binary, both managed payloads, and strict signature after extracting the app archive. Apple Silicon execution is unverified. |
| Review | 37 distinct PNGs. The four-chapter silent [movie](PHASE_7_WALKTHROUGHS.md) was decoded through frame 1,829 at 1920 × 1080 and 24 fps, duration 76.208 seconds. Two fabric studies in the gallery come from the earlier isolated run of the same stand code. |

### Files and recovery

The local evidence directory is `Local-TERRACE/p7-mandates/current`. The app ZIP includes the launcher and exact runtime hash. Private development art remains external. The four ZIPs contain the app, gallery, saves and test logs respectively. The save archive contains 90 career slots, 56 control files, 32 density files and three CSV indexes. Extract the saves and tests to separate empty folders. Check each internal manifest, then combine the data files in a third folder named by the EVIDENCE variable, omitting both manifests. Names ending in .json can contain compressed saves. The game recognizes the header.

```sh
python3 -B tools/qa/phase7_mandates.py "$EVIDENCE" --runtime
```

All 589 test and 181 save-archive entries passed digest verification on extraction. The full verifier reproduced the original report byte for byte from the combined directory.

For the entire handoff run `shasum -a 256 -c SHA256SUMS` from the evidence directory. REVISION.txt and the bundle reference identify the documentation commit. CHANGES.txt lists every changed path since 92ed565. A fresh clone of the bundle should use branch mac/phase-7 and match the recorded revision. Check the tree and run `git fsck --full --no-dangling`. Use a new directory so existing work is preserved.

No independent enjoyment, sound, rights or commercial approval follows from these checks.

## Earlier integration · cf2eef8

The final export and simulation use `cf2eef8af07ec396fb293671fbc5bf25351df074` on Intel macOS with Godot 4.7.2 .NET. The film shows 2c11fb7. The only later change to game code is the background seasonal witness calculation. The archive checker at 3423990 reran from a separately extracted copy. The solution build passed with zero warnings and errors.

| Check | Result and boundary |
|---|---|
| Managed | 374 simulation and 315 persistence tests passed, zero failed or skipped. The new takeover case follows both directions of the relationship |
| Godot | 129 standalone runs plus nine prepared scenarios passed during integration. Focused repeats covered seven membership, fourteen catalogue and six season or regional routes. One of the last six used a real window. The separate journeys used isolated inputs and saves |
| Native | Both languages in the workshop, assembly, deployment, travel, withdrawal, archive, mentor and branch routes. The two-season Russian window followed 36 fixtures, generated members, recruitment and succession. See [walkthroughs](PHASE_7_WALKTHROUGHS.md) |
| Careers | Two seeds × nine policies × five horizons. The saved histories passed the independent Python audit. Every next-day digest agreed across three validation series. Timings vary. Controls retained 16,800 dues receipts and 8,400 fixture results across 14 matched careers |
| Autonomy | Twenty financial and governance records matched independent replay. The 10-season fictional pyramid reached 156 supporters with full restart equality. Two seeds × four densities × two years matched full-detail saves with remote recognition. All 80 scale files, including earlier controls, passed hash checks |
| Export | Asset allowlist, four release asset and four Windows export fixture tests. No Windows runtime claim. The macOS signature, pack and both slices passed. Intel execution saved and reopened matching campaigns with local art and built-in art. Restored ZIP passed signature verification |
| Review | 62 distinct PNGs. The four-chapter silent movie contains 1,899 frames at 24 fps. Its duration is 79.125 seconds. The film uses scripted input in separate native scenes. It is not a continuous human playtest |

### Recovery and review

The local directory is `Local-TERRACE/p7-closure`. Use the names below. Other local files include earlier iterations.

* `TERRACE-P7-mac.zip` contains the internal app, launcher and runtime hash. Keep the launcher beside the app. The separate private library is not bundled.
* `TERRACE-P7-review.mp4` and `TERRACE-P7-gallery.zip` contain the visual record.
* `TERRACE-P7-tests.zip` contains 586 log, manifest and measurement entries. `TERRACE-P7-saves.zip` contains 90 career checkpoints plus two indexes. `TERRACE-P7-stress.zip` contains 80 scale files and 40 organization saves. Each data archive has its own member hashes. Validate each separately, then combine the data entries in one fresh directory, omitting the three root SHA256SUMS files. From the project root run `python3 -B tools/qa/verify_phase7_closure.py <directory>`. The original and restored checks both returned `PHASE 7 EVIDENCE PASS`.
* Read `REVISION.txt` for the final branch commit, `CHANGES.txt` for all changes since 52a9c07 and `SHA256SUMS` for the local products. Verify the Git bundle, clone its mac/phase-7 branch to an empty destination, compare HEAD and the root tree, and run a full object check. The bundle preserves tracked history only.

The [acceptance matrix](PHASE_7_ACCEPTANCE_MATRIX.md) records remaining risks. Independent listening, hardware beyond this machine, commercial rights and sustained human engagement remain open.

## Previous integration · 9c45328

15 December 2026. Runtime and export source `9c453284012659db3a69c63726854833e687630b`. Subsequent audit and test commits `3aa5418` and `12e8ee9` did not alter the game assemblies. The [campaign history](PHASE_7_CAMPAIGN_STATE.md) identifies the baseline and recovery procedure.

## Test results

| Area | Result | Scope |
|---|---|---|
| Debug solution | Pass | No warnings or errors. Godot editor import completed |
| Managed regression | Pass | Final run 372 simulation and 302 persistence, zero failures or skips |
| Headless Godot | Pass | 129 standalone runs plus 9 with prepared campaigns. Checkpoints include approvals, payments, settings, workshops, archive, stand, competition and the new calendar, projects and contracts |
| Catalogues | Pass | Four release asset tests, client allowlist and four Windows export fixture tests. No Windows execution |
| Group diagnostics | Pass | Two 50-year seeds, identical text on repeat for each. Two five-year pyramids with 120 results and ten season completions per run. Veyland 180 results and 15 completions per run. Regional independent replay and domestic, Veyland, northern and multi-season strategies |
| Career continuity | Pass | 18 runs, 90 slots, hash and history audit and 90 independent next-day comparisons. All 32 previous and current year-50 endpoints passed the event comparison |
| Native journeys | Pass | RU and EN home display through a separate process, season and empty attendance, cancellation, both new openings, group and personal deadlines, funded community choices, six mentor cases and the 2076 incumbent, diary and contacts |
| Development export | Pass on Intel Mac | Signature, pack and both architecture slices checked. Art and built-in modes each saved and reopened with matching digests |
| Scale | Pass within measured scope | 63 synthetic measurements and seven matched fact sets in separate seed-2026 processes. See [measurements](PHASE_7_SCALE.md) |
| Quality and longevity | Partial | Human repeat play, visual exceptions and external review in the [matrix](PHASE_7_ACCEPTANCE_MATRIX.md) |

The pilot suite ran in parts throughout the integration. After budget, late-meeting and cultural changes the affected decision, cohort, season and community checks ran again, together with the long scenarios and regional diagnostics. The final managed run includes the continuous recovery and chair tests. A new saturation test initially assumed two active speakers in the starting North Stand. Only one met the role requirement. The fixture now makes the second speaker active explicitly and checks the same paid and unfunded outcomes. An early audit assumed that an empty issue collection was serialized. It now accepts an absent optional collection and verifies all slots. Calendar and cashbook log names are distinct in the final suite.

## Evidence locations

Under `Local-TERRACE/phase7-verified` the archive `TERRACE-P7-evidence.zip` contains 347 checksummed entries, including the per-route log map, replay digests and performance data. `TERRACE-P7-saves.zip` contains all 90 compressed saves and both indexes. `TERRACE-P7-screens.zip` holds 37 distinct native captures. Each archive passed CRC and member digest verification. These local products are excluded from source control.

`Local-TERRACE/phase7-master/film/TERRACE-P7.mp4` contains 110.67 seconds of silent Godot movie output at 1920×1080 and 24 fps. The personal admission and trip route starts at zero, work and care at 58.96 seconds, and placement at 87.67 seconds. It uses isolated slots, scripted input and reading pauses. It is an integration recording before the last late-career rules. It does not show the entire 50-year campaign. The MP4 decoded successfully. The exported app and the final-year screenshots are separate evidence.

## Reproduction

Run from the root with a .NET Godot binary, the solution SDK and a visible display for windowed routes. The main pilot script includes the build and managed tests. Use new output paths for the harness. The legacy event comparison additionally requires the preserved earlier endpoint directories.

```bash
set -eu
bash tools/qa/verify_live_campaign.sh
bash tools/qa/verify_phase6_journey.sh
bash tools/qa/verify_phase6_continuity.sh
harness=tools/Terrace.SimulationHarness/bin/Debug/net8.0/Terrace.SimulationHarness.dll
out=$(mktemp -d "$PWD/Local-TERRACE/phase7-repeat.XXXXXX")
for seed in 2026 99
do
    run="$out/seed$seed"
    mkdir "$run"
    for policy in passive travel council handover defer crew household press recovery
    do
        dotnet "$harness" --career-horizon 50 "$seed" "$run/$policy" "$policy" > "$run/$policy.log"
        for year in 1 5 10 25 50
        do
            dotnet "$harness" --replay-save "$run/$policy/$policy-$year.json"
        done
    done
    python3 -B tools/qa/check_career_continuity.py "$run"/{passive,travel,council,handover,defer,crew,household,press,recovery} > "$run/verified.csv"
done
bash tools/qa/verify_phase7_veterans.sh "$out/seed2026/defer/defer-50.json"
python3 -B tools/qa/phase7_event_counts.py "$out"
```
