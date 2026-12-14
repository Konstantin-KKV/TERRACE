#!/usr/bin/env bash
# Export and inspect a private Windows x64 QA build.
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd -P)"
godot="${GODOT_BIN:-godot}"
destination="${1:-$root/artifacts/windows-qa-x64}"
mkdir -p "$destination"
destination="$(cd "$destination" && pwd -P)"
managed="$destination/data_Terrace.Client_windows_x86_64"

manifest="${destination}.sha256.json"
for existing in "$destination/TERRACE.exe" "$destination/TERRACE.pck" "$managed" "$manifest"; do
    if [[ -e "$existing" ]]; then
        printf 'Build output already exists at %s. Use a fresh output directory.\n' "$existing" >&2
        exit 1
    fi
done

python3 "$root/tools/qa/check_release_assets.py" "$root/src/Terrace.Client" "$root/docs/assets/RUNTIME_EXPORT_ALLOWLIST.json"

"$godot" --headless --path "$root/src/Terrace.Client" \
    --export-release "Windows QA x64" "$destination/TERRACE.exe"

python3 - "$destination" "$managed" <<'PY'
import json
from pathlib import Path
import struct
import sys

output = Path(sys.argv[1])
managed = Path(sys.argv[2])
with (output / "TERRACE.exe").open("rb") as executable:
    if executable.read(2) != b"MZ":
        raise SystemExit("Export has no Windows executable header.")
    executable.seek(0x3c)
    location, = struct.unpack("<I", executable.read(4))
    executable.seek(location)
    if executable.read(6) != b"PE\0\0\x64\x86":
        raise SystemExit("Export is not a Windows x64 executable.")

with (output / "TERRACE.pck").open("rb") as pack:
    if pack.read(4) != b"GDPC":
        raise SystemExit("Export has no readable Godot resource pack header.")

required = (
    "Terrace.Client.dll", "Terrace.Core.dll", "Terrace.Simulation.dll",
    "Terrace.Persistence.dll", "Terrace.Application.dll",
    "GodotSharp.dll", "hostfxr.dll", "coreclr.dll",
)
for name in required:
    path = managed / name
    if not path.is_file() or path.stat().st_size == 0:
        raise SystemExit(f"Missing managed runtime file: {name}")
dependencies = json.loads((managed / "Terrace.Client.deps.json").read_text())
if not dependencies["runtimeTarget"]["name"].endswith("/win-x64"):
    raise SystemExit("The packaged .NET runtime is not Windows x64.")
PY

probe_output="$("$godot" --headless --main-pack "$destination/TERRACE.pck" \
    --script "$root/tools/qa/windows_resource_pack.gd" --quit-after 120)"
printf '%s\n' "$probe_output"
case "$probe_output" in
    *"GODOT PACK PASS"*) printf 'Windows QA output at %s\n' "$destination" ;;
    *) printf 'The exported resource pack probe did not finish.\n' >&2; exit 1 ;;
esac

# Keep the original digests separate so a copied game can be checked against them.
python3 "$root/tools/qa/verify_windows_export.py" "$destination" "$manifest" --create
printf 'Trusted transfer manifest at %s\n' "$manifest"
