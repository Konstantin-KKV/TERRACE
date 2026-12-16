#!/usr/bin/env bash
# Verify each real Continue case on a private copy. Keep the original slots untouched.
set -euo pipefail
stage="$(cd "${1:?Internal app directory}" && pwd -P)"
log="${2:?Fresh evidence path}"
mkdir "$log"
export TERRACE_VERIFY_PLAYTEST=1
number=0
for file in "$stage"/Scenarios/*.json; do
    number=$((number+1))
    name=$(basename "$file" .json)
    [[ "$name" == "$(printf '%02d' "$number")-"* ]]
    original="$(shasum -a 256 "$file")"
    flags=(--windowed --resolution 1280x720 --audio-driver Dummy --max-fps 75 --quit-after 1800)
    if [[ "$number" == 1 || "$number" == 10 ]]; then flags+=(-- --without-local-kit); fi
    "$stage/Play Scenarios.command" "$number" "${flags[@]}" >"$log/$name.log" 2>&1 || { tail -12 "$log/$name.log";exit 1; }
    [[ "$original" == "$(shasum -a 256 "$file")" ]]
    grep -F "INTERNAL PLAYTEST PASS $name " "$log/$name.log"
    if grep -Eq 'ERROR:|Unhandled exception' "$log/$name.log"; then exit 1; fi
    shot=$(sed -n 's/^EXPORTED FRAME //p' "$log/$name.log")
    [[ "$shot" == */terrace-review-*/reloaded.png && -s "$shot" ]]
    cp -n "$shot" "$log/$name.png"
done
test "$number" == 11
