#!/usr/bin/env bash
# Requires the built client and a display. No user slots or prior run profiles are reused.
set -euo pipefail
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd -P)"
cd "$root"
reports="$(mktemp -d "${TMPDIR:-/tmp}/terrace-continuity.XXXXXX")"
reports="$(cd "$reports" && pwd -P)"
printf 'Continuity evidence in %s\n' "$reports"

run_route() {
    local route="$1" marker="$2" log
    shift 2
    export TERRACE_CAPTURE_DIR="$reports/$locale-$scenario-$stage"
    mkdir "$TERRACE_CAPTURE_DIR"
    log="$TERRACE_CAPTURE_DIR/runtime.log"
    "${GODOT_BIN:-godot}" --path src/Terrace.Client --windowed --resolution 1280x720 \
        --rendering-method gl_compatibility --audio-driver Dummy --max-fps 120 \
        --script "$root/tools/qa/$route.gd" --quit-after 9000 \
        -- "--language=$locale" --qa-draw "$@" >"$log" 2>&1 || { tail -30 "$log"; exit 1; }
    if grep -Eq 'ERROR:|SCRIPT ERROR|Unhandled exception' "$log" || ! grep -F "$marker" "$log"; then
        tail -30 "$log"; exit 1
    fi
}

for locale in ru en; do
    for scenario in season zero; do
        token="$(python3 -c 'import uuid; print(uuid.uuid4().hex[:24])')"
        args=("--continuity=$token")
        pass="GODOT CONTINUITY PASS"
        if [[ "$scenario" == zero ]]; then
            args+=(--zero-attendance)
            pass="GODOT NOT DISPLAYED PASS"
        fi
        stage=first
        run_route continuity_route 'CONTINUITY EXIT sha256=' "${args[@]}"
        digest="$(sed -n 's/^CONTINUITY EXIT sha256=\([a-f0-9]*\)$/\1/p' "$TERRACE_CAPTURE_DIR/runtime.log")"
        test "${#digest}" -eq 64
        stage=restart
        run_route continuity_route "$pass" "${args[@]}" "--reopen=$digest"
    done
    scenario=withdraw
    export TERRACE_RECEIPT="$reports/$locale-withdraw.json"
    args=(--venues --compare-revisions --withdraw-display)
    stage=first
    run_route terrace_display_chain_route 'GODOT DISPLAY WITHDRAWAL PASS' "${args[@]}"
    test -s "$TERRACE_RECEIPT"
    stage=restart
    run_route terrace_display_chain_route 'GODOT DISPLAY WITHDRAWAL RESTART PASS' "${args[@]}" --replay-journey
    unset TERRACE_RECEIPT
done
