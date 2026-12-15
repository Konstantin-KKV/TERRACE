# Phase 7 · verification record

## Current integration · 15 December 2026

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
