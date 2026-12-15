# Phase 7 · verification record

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
