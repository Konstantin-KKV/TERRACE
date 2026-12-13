#!/bin/sh
# A read-only identity check for the transferred Mac checkout. Run from any directory.
set -eu
project=$(CDPATH= cd -- "$(dirname -- "$0")/../.." && pwd -P)
root=$(git -C "$project" rev-parse --show-toplevel)
printf 'Project   %s\nGit root  %s\n' "$project" "$root"
test "$root" = "$project" && test -f "$project/src/Terrace.Client/project.godot" || exit 1
git -C "$root" status --short --branch
git -C "$root" log -1 --oneline
if ! git -C "$root" merge-base --is-ancestor 10ec85c HEAD; then
    echo "Missing the Mac wave 24 checkpoint in this checkout." >&2
    exit 1
fi
printf 'Mac baseline 10ec85c is present.\n'
