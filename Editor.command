#!/bin/zsh
set -eu
exec "${0:A:h}/Play.command" --editor "$@"
