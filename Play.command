#!/bin/zsh
set -eu
cd "${0:A:h}"
client="$PWD/src/Terrace.Client"
godot="${GODOT_BIN:-/Applications/Godot.app/Contents/MacOS/Godot}"
library="${TERRACE_DEV_LIBRARY:-$PWD/Local-TERRACE/package/dev-library}"
if [[ ! -x "$godot" ]]; then
    echo "Install Godot 4.7.2 .NET or set GODOT_BIN to its executable." >&2
    exit 1
fi
if ! grep -Fxq 'config/use_custom_user_dir.macos.editor=true' "$client/project.godot" ||
   ! grep -Fxq 'config/custom_user_dir_name="TERRACE-Mac-981ab7f-Local"' "$client/project.godot"; then
    echo "Unexpected TERRACE save profile in $client/project.godot" >&2
    exit 1
fi
if [[ -f "$library/interface-v2/index.json" ]]; then
    export TERRACE_DEV_LIBRARY="${library:A}"
else
    echo "Local art kit unavailable. Using the default art lookup." >&2
fi
# Finder may start a login shell without the .NET SDK on PATH.
export PATH="$PATH:/usr/local/share/dotnet:/usr/local/bin:/opt/homebrew/bin"
if [[ ! -f "$client/.godot/mono/temp/bin/Debug/Terrace.Client.dll" ]]; then
    dotnet build Terrace.sln
fi
exec "$godot" --path "$client" --rendering-method gl_compatibility "$@"
