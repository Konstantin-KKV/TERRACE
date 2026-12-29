#!/usr/bin/env bash
# Private QA only. No signing service, upload or installed game is needed.
set -euo pipefail
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd -P)"
cd "$root"
test "$(git rev-parse --show-toplevel)" = "$root"
test "$(uname -s)" = Darwin
rev="$(git rev-parse HEAD)"
clean_source() {
    test "$(git rev-parse HEAD)" = "$rev"
    test -z "$(git status --porcelain --untracked-files=all -- src tools/qa docs/assets Directory.Build.* Terrace.sln)" ||
        { echo 'Commit the intended build sources or use a clean recovery checkout.' >&2; exit 2; }
}
clean_source
export TERRACE_DEV_LIBRARY="${TERRACE_DEV_LIBRARY:-$root/Local-TERRACE/package/dev-library}"
mkdir -p Local-TERRACE/p9
out="$(mktemp -d "$root/Local-TERRACE/p9/macos.XXXXXX")"
echo "Private Mac evidence in $out"
python3 -B tools/qa/check_release_assets.py src/Terrace.Client docs/assets/RUNTIME_EXPORT_ALLOWLIST.json \
    --check-library "$TERRACE_DEV_LIBRARY" >"$out/assets.log"
DebugType=none DebugSymbols=false bash tools/qa/build_macos_internal.sh >"$out/build.log" 2>&1 ||
    { tail -12 "$out/build.log"; exit 1; }
build="$(sed -n '1s/Internal build in //p' "$out/build.log")"
test -n "$build" && test "$(cat "$build/source.txt")" = "$rev"
clean_source
python3 -B tools/qa/phase9_macos.py "$build" "$out/evidence"
clean_source
echo "Verified $rev locally. Internal use only."
