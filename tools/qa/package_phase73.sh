#!/usr/bin/env bash
# From the project root, set OUT to a fresh absolute folder containing Scenarios/.
# Build the app, verify both profiles, recover the archive and play every start.
set -euo pipefail
: "${OUT:?Specify an absolute QA output directory}"
[[ "$OUT" == /* && -d "$OUT/Scenarios" && ! -e "$OUT/PLAYABLE.txt" && ! -e "$OUT/TERRACE-P73-mac.zip" ]] || exit 2
mkdir "$OUT/package"
rev=$(git rev-parse HEAD)
echo "$rev" > "$OUT/PLAYABLE.txt"
bash tools/qa/build_macos_internal.sh >"$OUT/package/build-app.log" 2>&1 || { tail -11 "$OUT/package/build-app.log";exit 1; }
appdir=$(sed -n '1s/Internal build in //p' "$OUT/package/build-app.log")
echo "$appdir"
bash tools/qa/verify_macos_internal.sh "$appdir" > "$OUT/package/app-test.log" 2>&1 || { tail -10 "$OUT/package/app-test.log";exit 1; }
base=$(mktemp -d "$OUT/mac.XXXXXX")
mkdir "$base/TERRACE-Internal"
stage="$base/TERRACE-Internal"
ditto "$appdir/TERRACE.app" "$stage/TERRACE.app"
cp -p "$appdir/Play Internal.command" "$appdir/source.txt" docs/production/PHASE_73_PLAYTEST_GUIDE.md "$stage/"
cp -p tools/qa/PlayScenarios.command "$stage/Play Scenarios.command"
ditto "$OUT/Scenarios" "$stage/Scenarios"
ditto -c -k --sequesterRsrc --keepParent "$stage" "$OUT/TERRACE-P73-mac.zip"
ditto -x -k "$OUT/TERRACE-P73-mac.zip" "$base/recovered"
recovered="$base/recovered/TERRACE-Internal"
codesign --verify --deep --strict "$recovered/TERRACE.app"
test "$(cat "$recovered/source.txt")" = "$rev"
diff -rq "$OUT/Scenarios" "$recovered/Scenarios"
echo 'ZIP RESTORE AND SIGNATURE PASS' >> "$OUT/package/app-test.log"
tail -3 "$OUT/package/app-test.log"
bash tools/qa/verify_phase73_playtest.sh "$recovered" "$OUT/package/starts" >"$OUT/package/scenarios.log" 2>&1 || { tail -15 "$OUT/package/scenarios.log";exit 1; }
grep -c 'INTERNAL PLAYTEST PASS' "$OUT/package/scenarios.log"
