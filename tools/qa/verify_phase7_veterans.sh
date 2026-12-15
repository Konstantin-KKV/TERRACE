#!/usr/bin/env bash
# Requires the built solution and a real display. Each run uses fresh copies.
set -euo pipefail
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd -P)"
cd "$root"
harness=tools/Terrace.SimulationHarness/bin/Debug/net8.0/Terrace.SimulationHarness.dll
reports="$(mktemp -d "${TMPDIR:-/tmp}/terrace-veterans.XXXXXX")"
reports="$(cd "$reports" && pwd -P)"
printf 'Veteran evidence in %s\n' "$reports"

if [[ $# == 0 ]]; then
    dotnet "$harness" --career-horizon 50 2026 "$reports/defer" defer > "$reports/defer.log"
    grep -F 'CAREER HORIZON PASS' "$reports/defer.log"
    python3 -B tools/qa/check_career_continuity.py "$reports/defer" > "$reports/checkpoints.csv"
    home="$reports/defer/defer-50.json"
elif [[ $# == 1 && "$1" == /* && -f "$1" ]]; then
    home="$1"
else
    echo 'Supply either no argument or an absolute path to the deferred QA checkpoint.' >&2
    exit 2
fi
dotnet "$harness" --away-story-slot "$reports/away.json" | tee "$reports/away.log"

for subject in away home home-wide; do
    resolution=1280x720
    export TERRACE_QA_CAREER_SLOT="$reports/away.json"
    [[ "$subject" == home* ]] && export TERRACE_QA_CAREER_SLOT="$home"
    # The journal can land on the last row of a newly built page at this width.
    [[ "$subject" == home-wide ]] && resolution=1600x900
    for language in ru en; do
        export TERRACE_CAPTURE_DIR="$reports/$subject-$language"
        mkdir "$TERRACE_CAPTURE_DIR"
        log="$TERRACE_CAPTURE_DIR/runtime.log"
        args=("--language=$language")
        [[ "$language" == en ]] && args+=(--keyboard)
        if ! "${GODOT_BIN:-godot}" --path src/Terrace.Client --windowed --resolution "$resolution" \
            --rendering-method gl_compatibility --audio-driver Dummy --max-fps 100 \
            --script "$root/tools/qa/veteran_story_route.gd" --quit-after 9000 \
            -- "${args[@]}" > "$log" 2>&1 || grep -Eq 'ERROR:|Missing interface key:|Unhandled exception' "$log" \
            || ! grep -F 'GODOT VETERAN STORY PASS' "$log"; then
            tail -30 "$log"
            exit 1
        fi
        if [[ "$subject" == away ]]; then
            grep -E 'VETERAN STORY OFFER .* (Organising an away trip|Организация выезда) ' "$log"
        else
            grep -E 'VETERAN STORY OFFER .* (Stand displays|Оформление трибуны) ' "$log"
        fi
    done
done
