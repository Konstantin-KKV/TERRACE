# TERRACE on Mac · campaign design review 13–24

The baseline is the local Mac branch at `0eb3336`. The review continues [the first twelve groups](MAC_DESIGN_12.md). The group numbers here describe the visual work. The save format, simulation rules and release asset list stay unchanged.

## 13–16 · rooms and people

| Group | Visible change | Check |
| --- | --- | --- |
| 13 | Compared the primary views with the supplied room photographs, printed surfaces and stand plates. Warm paper, muted rules and burgundy selections replace the cool default controls on campaign sheets. | Compare the roster, atlas and week book at 720p. Test both languages. |
| 14 | The basement carries a removable knitted strip bearing the current group name. The room and meeting table use the club colour on the photographed blue fabrics. | Check the cloth against the window light, painted wall and desk. Check that the shelf and meeting labels retain focus and pointer access. |
| 15 | The council has paper name slips. The register pairs its list with the existing portrait and a larger identity photo. | Follow an actual member from the table into their record. Check voting status separately from their public position. |
| 16 | The museum uses the gallery photograph. The fanzine layout shows the print shop at the order desk. | A printed issue still contains only its saved text. An empty case still has zero accessions. The first object appears after acquisition. |

The colour masks follow the source photograph coordinates. They are approximations and may leave small blue areas or affect other blue objects within the chosen regions. The external development plates remain outside the exported client. The scarf is decorative and adds no property to a temporary meeting place.

## 17–20 · workshop and matchday

| Group | Visible change | Check |
| --- | --- | --- |
| 17 | The workshop can show centre and thirds alongside the existing seat grid. | Toggle guides and verify the four editable layers, revision text and cost after saving. |
| 18 | A sheet of sixteen drawn gestures supplements the five supplied supporter symbols. Garments use the group palette. | Check empty, quarter, half, 80 percent and full studies. The full rehearsal can add a distant bank in the private art mode. |
| 19 | The rehearsal offers daylight, low sun, rain and floodlights. The camera inspects left, centre and right sections as well as the existing end and wide views. | Compare the six venue plates. Confirm the same holder count, coverage and venue across camera changes. |
| 20 | The deployed portion of the cloth can be inspected with the same camera. The payment stamp sits below the name of the order. The away manifest has its own fixture date and booking status. | Test a partial display with two holders, the receipt at 125 percent and the original transaction after a restart. |

The rehearsal uses an illustrative 1,008-position grid. The percentages do not estimate match attendance. The distant crowd is restricted to the full workshop study. The weather controls have no effect on a fixture. Reduced motion stops the moving rehearsal. The crowd artwork uses small vector figures, with no identity assigned to an individual seat.

## 21–24 · world and personal records

| Group | Visible change | Check |
| --- | --- | --- |
| 21 | The iceberg has a depth scale and clearer selected outline. The folded map labels the next relevant public fixture in each city. | Change the map layer and confirm that the date gives way to the published count. Links still need a recorded journey. The ruled grid is decorative. |
| 22 | The week opens as a dated strip. A day with entries jumps to its row. The cashbook plots the current month's net change in spendable cash by day. | Follow 10 July in the pilot week. Check that opening cash creates no movement and that the first deposit and rent produce a single net decrease of 135. |
| 23 | Club colours bind the diary. Two facing passport pages carry the holder, portrait, visited grounds and attendance marks. Blank positions stay empty until attendance is recorded. | Jump from the diary at 125 percent. Inspect both a new career and a historical save. |
| 24 | Native capture covers 18 views per configuration. Separate routes exercise rehearsals, payments, archive links and restart. | Use the commands below. Inspect representative images as well as checking the logs. |

## Reproduce the review

Use the existing staged development library and the Godot .NET desktop runner. Start in the repository after a local build. Output paths must be fresh. The parallel runner requests a viewport draw even when another test window covers it.

```sh
export GODOT_BIN=/Applications/Godot.app/Contents/MacOS/Godot
export TERRACE_DEV_LIBRARY="$(cd ../package/dev-library && pwd -P)"
dotnet build Terrace.sln --no-restore
dotnet test Terrace.sln --no-build
python3 -B tools/qa/verify_design_views.py ../new-matrix --jobs 4 --extended
python3 -B tools/qa/check_release_assets.py src/Terrace.Client docs/assets/RUNTIME_EXPORT_ALLOWLIST.json
bash tools/qa/verify_phase6_journey.sh
```

The extended runner checks RU and EN at 1280 × 720, 1366 × 768, 1600 × 900, 1920 × 1080 and 2560 × 1440. Each configuration runs at 100 and 125 percent with and without the library. It checks completion markers, engine errors, art mode and PNG dimensions, and writes hashes to `frames.csv`. The default runner retains the earlier 216-frame format.

For targeted tests create one directory per invocation, set `TERRACE_CAPTURE_DIR` to its absolute path and use the following arguments after the Godot `--` separator. Add `--language=ru` or `--language=en`. Run with a real display. The optional `--qa-draw` switch on the first two routes requests a draw without waiting for a window swap.

| Script in tools/qa | Arguments |
| --- | --- |
| screen_catalogue.gd | `--primary --field-notes --large-ui` |
| terrace_display_chain_route.gd | `--club-print --studies --large-ui` |
| terrace_display_chain_route.gd | `--venues --compare-revisions` |
| cashbook_museum_route.gd | `--require-kit` |

### Memory check

On the historical format 16 fixture the first scarf implementation consumed 433,401,667 bytes of Godot static memory at the end of the repeated workspace tour. An isolated run with the bundled room gave 128,834,894 bytes. Measuring the title in one size and scaling its draw transform brought the original staged-room case to 128,847,261 bytes. The counter excludes some process and graphics allocations. The single run loaded the historical fixture in 5,115 ms and displayed the personal career in 216 ms. Both timings still exceed the targets recorded in the earlier review. This run does not establish a performance improvement for loading.
