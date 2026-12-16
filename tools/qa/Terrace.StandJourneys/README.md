# Phase 7.3 · Native ground journeys 2–5

`Program.cs` starts with one normal new world and one verified mature organizational save. It advances the live pilot and inspects the actual calendar, tables and roster. It books travel or home arrangements, confirms the coordinated layout and orders the allowed programme through simulation commands. It compares save bytes after reloading and plays a separate branch forward for the expected outcome. No fixture, score, roster, gate count or budget is edited.

The checked mature input had SHA-256 `F5158AD2F23B4D932168232F4FB225727DF6579A609CDF15B3C84C5B657B17F6`. The client and simulator at `c4c301d` generated these branches. Two independent generations yielded identical playable files.

| File | Upcoming date | Situation | Recorded group at settlement | Public study |
|---|---|---|---|---:|
| `02-important.json` | 2051-07-24 | Anniversary at North Bank, paper programme | 32, as ordered | 86% |
| `03-away.json` | 2051-08-07 | Anniversary away at River Meadow, three rail seats | 3, 29 left behind | 32.92% |
| `04-sparse.json` | 2026-08-21 | Early-career trip to River Meadow | 2 | 17.92% |
| `05-high.json` | 2052-09-04 | Title race at North Bank, Panorama | 32, as ordered | 92% |

These are occupancy fractions for illustrative background sites. Gate figures are unavailable. The party counts are saved outcomes. The companion `.expected.json` files include spoilers and serve the automated checks. The `.source.json` and `.reload.json` files verify the branches. Only the four files named above are needed to play.

Open Matchday before advancing. On a home date, open Preview to inspect the booked programme. Use To next fixture, then Watch. For away dates, review the paid seats, advance to the game and expand Inside the visiting end before Watch. Return restores the embedded view. The runner uses a randomized isolated profile for every application launch and only copies the four fixture saves into that temporary profile. It uses keyboard events on real controls, steps each episode, goes back one step and checks the ledger, fixture, attendance, history and display records for mutations after closing.

## Reproduce

Use the local Godot .NET installation and development library. Set `MATURE` to the verified organizational input described above. Run from the repository root in a fresh QA directory.

```bash
set -eu
export LANG=en_US.UTF-8 LC_ALL=en_US.UTF-8
export GODOT_BIN=/Applications/Godot.app/Contents/MacOS/Godot
export TERRACE_DEV_LIBRARY="$PWD/Local-TERRACE/package/dev-library"
output="$PWD/Local-TERRACE/qa/grounds"
export TERRACE_GROUND_CASES="$output/cases"
mkdir -p "$output"
"$GODOT_BIN" --headless --path src/Terrace.Client --import
dotnet build src/Terrace.Client
dotnet run --project tools/qa/Terrace.StandJourneys -- "$MATURE" "$TERRACE_GROUND_CASES"
for lang in ru en
do
  for size in 1280x720 1920x1080 2560x1440
  do
    export TERRACE_CAPTURE_DIR="$output/$lang-$size"
    mkdir "$TERRACE_CAPTURE_DIR"
    "$GODOT_BIN" --path src/Terrace.Client --windowed --resolution "$size" \
      --rendering-method gl_compatibility --audio-driver Dummy --quit-after 20000 \
      --script "$PWD/tools/qa/phase73_stand_journeys.gd" -- --language="$lang" --qa-draw \
      > "$TERRACE_CAPTURE_DIR/run.log" 2>&1
  done
done
python3.11 -B tools/qa/phase73_stand_matrix.py "$TERRACE_GROUND_CASES" \
  "$output"/{ru,en}-{1280x720,1920x1080,2560x1440} --json "$output/matrix.json"
```

The `--qa-draw` switch explicitly draws the viewport before readback so other windows cannot stall capture. These are native scene and interaction checks with dummy audio. They provide no timing or independent listening evidence.

## Captured evidence

The original detached worktree was `/Users/konstantinkopenkin/Desktop/Terrace/Local-TERRACE/p73/grounds`. Its `Local-TERRACE/qa` contains `draw-1` (the inputs used for the native launches), `draw-2` (the same four playable bytes with the roster field clarified in the QA companion files), `test1` (Russian 1080p), the other five `language-resolution` directories, and `matrix.json`. All 24 journeys passed. The verifier checked the physical dimensions and SHA-256 of 132 PNGs, unique scenes within each journey, the four saves and their roundtrips, and the original debits. End-to-end runs used 24, 18, 17 and 23 keyboard activations respectively for scenarios 2 through 5, including load, save, backward seeking and navigation.
