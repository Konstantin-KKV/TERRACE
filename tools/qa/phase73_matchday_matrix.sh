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
    local f="$TERRACE_CAPTURE_DIR/run.log"
    "${GODOT_BIN:-godot}" --path src/Terrace.Client --windowed "${args[@]}" --resolution "$size" \
        --rendering-method gl_compatibility --audio-driver Dummy --quit-after 6500 \
        --script "$PWD/tools/qa/phase73_matchday_route.gd" -- --qa-draw "--language=$lang" \
        "--window-size=$size" --procedural-audio --wave-eight "$@" > "$f" 2>&1 || { tail -16 "$f";return 1; }
    if grep -Eq 'ERROR:|Unhandled exception' "$f" || ! grep -q 'TERRACE DISPLAY CHAIN PASS' "$f" ||
        [[ $(grep -c 'REVIEW PASS' "$f") != 2 ]]; then tail -16 "$f";return 1;fi
    echo "PASS $name"
}
case "${2:-matrix}" in
    film) take film ru 1920x1080 --journey --film ;;
    fallback) take fallback en 1280x720 --without-local-kit ;;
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
