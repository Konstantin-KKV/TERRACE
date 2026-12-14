#!/usr/bin/env bash
# Universal ad-hoc development app. Local visual studies remain outside the pack.
set -euo pipefail
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd -P)"
cd "$root"
test "$(git rev-parse --show-toplevel)" = "$root"
test "$(uname -s)" = Darwin
mkdir -p Local-TERRACE/production6
out="$(mktemp -d "$root/Local-TERRACE/production6/mac.XXXXXX")"
printf 'Internal build in %s\n' "$out"
app="$out/TERRACE.app"
godot="${GODOT_BIN:-/Applications/Godot.app/Contents/MacOS/Godot}"
git rev-parse HEAD >"$out/source.txt"
python3 tools/qa/check_release_assets.py src/Terrace.Client docs/assets/RUNTIME_EXPORT_ALLOWLIST.json
TerraceInternalQa=1 "$godot" --headless --path src/Terrace.Client --export-debug "macOS Internal" "$app" >"$out/export.log" 2>&1 ||
    { tail -20 "$out/export.log"; exit 1; }
if grep -Eq 'ERROR:|Failed to build project|error (CS|MSB|NU)[0-9]+' "$out/export.log"; then
    echo 'Export reported an error. Read export.log.' >&2
    exit 1
fi
test -x "$app/Contents/MacOS/TERRACE"
for arch in arm64 x86_64; do
    lipo "$app/Contents/MacOS/TERRACE" -verify_arch "$arch"
    test -s "$app/Contents/Resources/data_Terrace.Client_macos_${arch}/Terrace.Client.dll"
done
test -s "$app/Contents/Resources/TERRACE.pck"
codesign --verify --deep --strict "$app"
cat >"$out/Play Internal.command" <<'LAUNCH'
#!/bin/zsh
set -eu
cd "${0:A:h}"
# This script and adjacent app can be moved together. No source path is hardcoded.
library="${TERRACE_DEV_LIBRARY:-$PWD/../../package/dev-library}"
if [[ -f "$library/interface-v2/index.json" ]]; then
    export TERRACE_DEV_LIBRARY="${library:A}"
else
    echo "Internal plates unavailable. Using the built-in artwork."
fi
exec "$PWD/TERRACE.app/Contents/MacOS/TERRACE" --rendering-method gl_compatibility "$@"
LAUNCH
chmod +x "$out/Play Internal.command"
printf 'Verified internal universal app at %s\n' "$app"
