#!/usr/bin/env bash
set -euo pipefail
base="$(cd "$(dirname "$0")" && pwd)"
action="${1:-install}"
game="${2:-$HOME/.local/share/Steam/steamapps/common/Kingdom}"
if ! command -v dotnet >/dev/null; then
    echo "The Linux installer requires the .NET 8 runtime." >&2
    exit 1
fi
exec dotnet "$base/ClassicMinimapInstaller.exe" "$action" "$game"
