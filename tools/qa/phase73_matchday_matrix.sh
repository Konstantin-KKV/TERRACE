#!/usr/bin/env bash
# Run from the repository root with a fresh review directory. Uses isolated game profiles.
set -euo pipefail
out="${1:?Absolute path to a new QA directory}"
[[ "$out" == /* && ! -e "$out" ]] || exit 2
mkdir -p "$out"
export TERRACE_QA_DRAIN_MANAGED_SCENES=1
take() {
    local name="$1" lang="$2" size="$3"
    shift 3
    export TERRACE_CAPTURE_DIR="$out/$name"
    mkdir "$TERRACE_CAPTURE_DIR"
    export TERRACE_RECEIPT="$TERRACE_CAPTURE_DIR/review.json"
    local args=(--max-fps 75)
    if [[ "$name" == film ]]; then
        args=(--fixed-fps 24 --write-movie "$TERRACE_CAPTURE_DIR/movie.avi")
    fi
    local script=phase73_matchday_route
    case "$name" in
        NoHolders-*|Cancelled-*) script=phase8_project_outcomes_route ;;
    esac
    local f="$TERRACE_CAPTURE_DIR/run.log"
    "${GODOT_BIN:-godot}" --path src/Terrace.Client --windowed "${args[@]}" --resolution "$size" \
        --rendering-method gl_compatibility --audio-driver Dummy --quit-after 6500 \
        --script "$PWD/tools/qa/$script.gd" -- --qa-draw "--language=$lang" \
        "--window-size=$size" --procedural-audio --wave-eight "$@" > "$f" 2>&1 || { tail -16 "$f";return 1; }
    if grep -Eq 'ERROR:|Unhandled exception' "$f"; then tail -16 "$f"; return 1; fi
    if [[ "$script" == phase8_project_outcomes_route ]]; then
        local reason="${name%%-*}"
        if ! grep -F 'GODOT PROJECT OUTCOMES PASS' "$f" | grep -qF "reason=$reason revision=1 retained=20 paid=88 participants=0 reload=1" ||
           [[ ! -s "$TERRACE_RECEIPT" ]]; then tail -16 "$f"; return 1; fi
        local shot
        for shot in 03-lot-reserved 05-ground 06-reason 07-lot-retained 08-archive 09-print 10-programme; do
            [[ -s "$TERRACE_CAPTURE_DIR/$shot.png" ]] || { echo "Missing $name/$shot.png"; return 1; }
        done
    elif ! grep -q 'TERRACE DISPLAY CHAIN PASS' "$f" || [[ $(grep -c 'REVIEW PASS' "$f") != 2 ]]; then
        tail -16 "$f"; return 1
    fi
    if [[ " $* " == *" --journey "* && ! -s "$TERRACE_RECEIPT" ]]; then
        echo "Missing $name final campaign"; return 1
    fi
    echo "PASS $name"
}
case "${2:-matrix}" in
    film) take film ru 1920x1080 --journey --film ;;
    fallback) take fallback en 1280x720 --without-local-kit ;;
    outcomes)
        failed=0
        for lang in ru en; do
            size=1280x720
            if [[ "$lang" == en ]]; then size=1920x1080; fi
            take "NoHolders-$lang-$size" "$lang" "$size" || failed=1
            take "Cancelled-$lang-$size" "$lang" "$size" --withdrawal || failed=1
            take "full-$lang-$size" "$lang" "$size" --journey || failed=1
            take "partial-$lang-$size" "$lang" "$size" --journey --shortfall || failed=1
        done
        exit "$failed" ;;
    matrix)
        failed=0
        for size in 1280x720 1920x1080 2560x1440; do
            for lang in ru en; do
                take "full-$lang-$size" "$lang" "$size" --journey || failed=1
                take "partial-$lang-$size" "$lang" "$size" --shortfall || failed=1
            done
        done
        exit "$failed" ;;
    *) exit 2 ;;
esac
