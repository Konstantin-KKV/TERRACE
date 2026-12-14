#!/usr/bin/env bash
# The app creates a throwaway profile per pair, never opening ordinary saves.
set -euo pipefail
out="$(cd "${1:?Pass the directory created by build_macos_internal.sh}" && pwd -P)"
app="$out/TERRACE.app"
codesign --verify --deep --strict "$app"
lipo -archs "$app/Contents/MacOS/TERRACE"
results="$(mktemp -d "$out/check.XXXXXX")"
echo "Export evidence in $results"
export TERRACE_QA_TRACE_ART=yes
for mode in art fallback; do
    export TERRACE_CHECK_PROFILE="$(uuidgen | tr -d '-' | tr '[:upper:]' '[:lower:]')"
    unset TERRACE_CHECK_DIGEST
    for stage in SAVE RELOAD; do
        log="$results/$mode-$stage.log"
        args=(--windowed --resolution 1280x720 --audio-driver Dummy --max-fps 75 --quit-after 600)
        if [[ "$mode" == fallback ]]; then args+=(-- --without-local-kit); fi
        "$out/Play Internal.command" "${args[@]}" >"$log" 2>&1 || { tail -18 "$log"; exit 1; }
        if grep -Eq 'ERROR:|SCRIPT ERROR|Unhandled exception' "$log" || ! grep -F "EXPORTED $stage PASS" "$log"; then
            tail -18 "$log"; exit 1
        fi
        if [[ "$mode" == art ]]; then
            grep -q 'TERRACE local art catalog ready' "$log"
        elif grep -Eq 'TERRACE (QA ART|local art catalog ready)' "$log"; then
            echo "Unexpected external art in fallback run"; exit 1
        fi
        digest="$(sed -n 's/^EXPORTED CAMPAIGN 2026-07-02 bytes_sha256=\([a-f0-9]*\)$/\1/p' "$log")"
        test "${#digest}" -eq 64
        if [[ "$stage" == RELOAD ]]; then test "$digest" == "$TERRACE_CHECK_DIGEST"; fi
        export TERRACE_CHECK_DIGEST="$digest"
        frame="$(sed -n 's/^EXPORTED FRAME //p' "$log")"
        [[ "$frame" == */terrace-internal-check-"$TERRACE_CHECK_PROFILE"/*.png && -s "$frame" ]]
        cp -n "$frame" "$results/$mode-$stage.png"
    done
done
