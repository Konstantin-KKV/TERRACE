#!/usr/bin/env bash
# From a built checkout, run E03 on a real display in two separate Godot processes.
set -euo pipefail
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd -P)"
cd "$root"
reports="$(mktemp -d "${TMPDIR:-/tmp}/terrace-e03.XXXXXX")"
reports="$(cd "$reports" && pwd -P)"
printf 'E03 evidence in %s\n' "$reports"
for locale in ru en; do
    export TERRACE_RECEIPT="$reports/$locale.json"
    for mode in journey replay-journey; do
        export TERRACE_CAPTURE_DIR="$reports/$locale-$mode"
        mkdir "$TERRACE_CAPTURE_DIR"
        log="$TERRACE_CAPTURE_DIR/runtime.log"
        "${GODOT_BIN:-godot}" --path src/Terrace.Client --windowed --resolution 1280x720 \
            --rendering-method gl_compatibility --audio-driver Dummy --max-fps 100 \
            --script "$root/tools/qa/terrace_display_chain_route.gd" --quit-after 6000 \
            -- "--language=$locale" --compare-revisions "--$mode" >"$log" 2>&1 || { tail -30 "$log"; exit 1; }
        if grep -Eq 'ERROR:|SCRIPT ERROR|Unhandled exception' "$log"; then tail -30 "$log"; exit 1; fi
        if [[ "$mode" == journey ]]; then
            grep -F 'E03 17-24 report=' "$log"
            grep -F 'TERRACE DISPLAY CHAIN PASS' "$log"
            test -s "$TERRACE_RECEIPT"
        else
            grep -F 'GODOT E03 RESTART PASS' "$log"
            test -s "$TERRACE_CAPTURE_DIR/25-restarted.png"
        fi
    done
done
