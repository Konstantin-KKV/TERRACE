#!/usr/bin/env bash
# Run only with an idle editor. Source files and installed resources are read in place.
set -eu
root="$(cd "$(dirname "$0")/../.." && pwd -P)"
cd "$root"
test "$(git rev-parse --show-toplevel)" = "$root"
: "${GODOT_BIN:?set the mono Godot executable}"
: "${TERRACE_DEV_LIBRARY:?set the internal art library for the performance comparison}"
: "${1:?supply a fresh absolute folder below Local-TERRACE}"
case "$1" in "$root"/Local-TERRACE/*) ;; *) echo "Use an isolated Local-TERRACE directory" >&2; exit 1 ;; esac
dest="$(python3 -B - "$1" <<'PY_FOLDER'
from pathlib import Path
import sys
base = Path.cwd() / "Local-TERRACE"
target = Path(sys.argv[1]).resolve()
if base.is_symlink() or base not in target.parents:
    raise SystemExit("Outside local QA workspace")
print(target)
PY_FOLDER
)"
mkdir "$dest"
git rev-parse HEAD > "$dest/revision"
git diff --exit-code HEAD -- src > "$dest/sources.diff"
export TERRACE_TRACE_BENCH=1 TERRACE_QA_DRAIN_MANAGED_SCENES=1
profiles=()
fail=0
run_terrace_profile() {
    local pixels="$1" sky="$2" mode="$3" control="${4:-}"
    local label="$pixels-$sky-$mode$control"
    local flags=("--$mode")
    if [[ "$sky" == night ]]; then flags+=(--night-projection); fi
    if [[ "$control" == -control ]]; then flags+=(--no-cues); fi
    export TERRACE_CAPTURE_DIR="$dest/$label"
    mkdir "$TERRACE_CAPTURE_DIR"
    local log="$TERRACE_CAPTURE_DIR/run.log"
    if "$GODOT_BIN" --path src/Terrace.Client --windowed --resolution "$pixels" \
      --rendering-method gl_compatibility --audio-driver Dummy --quit-after 20000 \
      --script "$root/tools/qa/phase9_stand_profile.gd" -- --language=ru --window-size="$pixels" \
      --club-print --unfurl --expanded-end --profile-stand --keep-cap "${flags[@]}" > "$log" 2>&1 &&
      ! grep -Eq 'ERROR:|Unhandled exception' "$log" &&
      python3 -B tools/qa/phase9_stand.py "$TERRACE_CAPTURE_DIR" > "$TERRACE_CAPTURE_DIR/check.log" 2>&1
    then
        profiles+=("$TERRACE_CAPTURE_DIR")
        printf '%s ' "$label"
        tail -1 "$TERRACE_CAPTURE_DIR/check.log"
    else
        fail=1
        echo "Review $label"
        tail -4 "$log" | cut -c1-160
    fi
}
for mode in all-effects still-crowd reduced-smoke; do
    for pixels in 2560x1440 1280x720 1920x1080; do
        run_terrace_profile "$pixels" night "$mode"
        run_terrace_profile "$pixels" day "$mode"
    done
done
run_terrace_profile 1920x1080 night all-effects -control
git diff --exit-code "$(cat "$dest/revision")" -- src > "$dest/final.diff"
if [[ $fail -ne 0 ]]; then exit 1; fi
python3 -B tools/qa/phase9_stand.py --full --csv "$dest/results.csv" "${profiles[@]}"
