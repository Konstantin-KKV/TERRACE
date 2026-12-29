# Control · c223eb4e

## Source and machine

Pre-change status was clean on mac/phase-8 tracking origin/mac/phase-8. HEAD c223eb4e1efe0185d6c57711572fbfb2a28cf52c also anchors mac/phase-9. A prior full bundle of mac/phase-8 matches its SHA-256 ab646ddd9842c72715dd55601727309ac75cb06d8bc83c92d07f53d0485632a8. Git verified complete history, cloned it into an empty ignored QA directory, compared both revisions and passed git fsck --full. No claim about an earlier review archive based solely on a file name.

macOS 14.3.1 x86_64, Intel Core i5-10600, 16 GiB RAM. .NET SDK 8.0.134, Godot 4.7.2.stable.mono.official.ed1daf0bf. The project declares Forward Plus, while Play.command and the measured development windows use Compatibility, OpenGL 4.1 ATI-5.2.5 on Radeon Pro 5300. Native automated checks used Dummy audio and a 75 fps cap, without an FPS claim. The internal export procedure is tools/qa/build_macos_internal.sh with macOS Internal debug preset, both architecture slices and ad hoc signature verification. No current export or ARM runtime assertion in this control.

## Reproduction

Use an empty local destination CONTROL, installed GODOT_BIN and a verified local TERRACE_DEV_LIBRARY. The latter is optional internal art, external to Git. The 167 eligibility.csv digests matched. The internal allowlist and 677 identity records passed disk checks. No commercial clearance follows. Do not copy the library into a build or commit it.

```sh
git bundle verify "$BUNDLE"
git clone -b mac/phase-8 "$BUNDLE" "$CONTROL/tree"
cd "$CONTROL/tree"
git fsck --full
dotnet restore Terrace.sln --ignore-failed-sources
dotnet build Terrace.sln --no-restore
dotnet test Terrace.sln --no-restore --no-build
python3 -B tools/qa/check_release_assets.py src/Terrace.Client docs/assets/RUNTIME_EXPORT_ALLOWLIST.json --check-library "$TERRACE_DEV_LIBRARY" --identity-report "$CONTROL/identity.csv"
"$GODOT_BIN" --headless --path src/Terrace.Client --editor --import
for lang in ru en
do
  TERRACE_CAPTURE_DIR="$CONTROL/smoke-$lang" TERRACE_QA_DRAIN_MANAGED_SCENES=1 "$GODOT_BIN" --path src/Terrace.Client --windowed --max-fps 75 --resolution 1280x720 --rendering-method gl_compatibility --audio-driver Dummy --quit-after 14000 --script "$PWD/tools/qa/phase8_circuit_route.gd" -- --language="$lang" --qa-draw --window-size=1280x720 --rhine
done
python3 -B tools/qa/phase8_profiles.py --godot "$GODOT_BIN" --out "$CONTROL" --no-build
```

Local control is Local-TERRACE/p9/control. Restore 5.83 s, build 41.55 s, zero compiler warnings and errors. Seed 99 starts in Dresden, advances from July 1 to 2, resumes and finds München in German spelling or Мюнхен via localized presentation. Both languages passed. Fourteen native images and two logs verified twice using dresden.csv.

## Evidence chain

Run from the P9 source. `python3 -B tools/qa/phase9_evidence.py --prior NEW.csv` checks the frozen P8 documents, actual plan headings, references and 528 commits. The private control/crosswalk.csv links 790 old requirements and 70 scenarios to relevant P9 replays, with 28 Partial and one Blocked carried individually into the register. Related replay means a test target. Keep the source links to old tests and screens, including their original limitations. A new playthrough is required before making claims about an old result on the new executable.

From CONTROL, invoke the script with `--index NEW.csv --task P9-A02 --revision c223eb4e smoke-ru/*.png smoke-ru/run.log smoke-en/*.png smoke-en/run.log` and `--verify NEW.csv`. The index stores paths relative to itself, the full commit, size and digest. Only include deliberately reviewed native captures and sanitized logs or reports. It does not collect a whole directory. Private paths, campaign files, caches, symlinks, duplicate rows and edits fail the checks. Manual inspection for privacy and rights is still required. Four negative/roundtrip tests passed using `python3 -B -m unittest discover -s tools/qa -p 'test_phase9*.py'`.

## Complete baseline results

On the isolated c223eb4e tree the full test process took 765.85 s and exited successfully. Simulation passed 433 in 4 s. Persistence passed 2,783 in 12 min 40 s. There were zero failures and zero skipped tests in both suites. Control logs are restore.log, build.log, test.log, times, library.log and import.log.

The control profiles-wwn165p0 suite passed all 36 interactive cases across career, admission and archive, RU and EN, 1280×720, 1920×1080 and 2560×1440, with 100% and 125% UI. Recomputed 120 hashes from checks.csv, covering 84 PNGs and 36 logs. Input checks covered specific targets and missed the [clipped clock](PHASE_9_CLOCK.md). This is a technical baseline on one device. The profiles are private synthetic campaigns. It provides no validation of human preferences or independent hardware.
