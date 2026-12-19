#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
game="${1:-$HOME/.local/share/Steam/steamapps/common/Kingdom}"
mono_root="${WINE_MONO_ROOT:-/opt/wine-cachyos/share/wine/mono/wine-mono-10.4.1}"
compiler="${CSC_PATH:-$mono_root/lib/mono/4.5/csc.exe}"
framework="${FRAMEWORK_REFS:-$mono_root/lib/mono/4.5-api}"
tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT
managed="$tmp/game/Kingdom_Data/Managed"
original="$game/Kingdom_Data/Managed/Assembly-CSharp.dll"
if [[ -f "$original.classic-minimap.original" ]]; then
    original="$original.classic-minimap.original"
fi
mkdir -p "$managed"
cp "$original" "$managed/Assembly-CSharp.dll"
cp "$game/Kingdom_Data/Managed/UnityEngine.dll" "$managed/"
cp dist/Mono.Cecil.dll "$tmp/"
installer=(dotnet dist/ClassicMinimapInstaller.exe)
"${installer[@]}" install "$tmp/game"
dotnet exec --runtimeconfig dist/ClassicMinimapInstaller.runtimeconfig.json "$compiler" \
    -nologo -noconfig -nostdlib -r:"$framework/mscorlib.dll" -r:"$framework/System.dll" \
    -r:"$framework/System.Core.dll" -r:dist/Mono.Cecil.dll -out:"$tmp/Tests.exe" tests/Tests.cs src/Exploration.cs src/Markers.cs
dotnet exec --runtimeconfig dist/ClassicMinimapInstaller.runtimeconfig.json "$tmp/Tests.exe" "$tmp" "$managed/Assembly-CSharp.dll"
"${installer[@]}" install "$tmp/game"
"${installer[@]}" verify "$tmp/game"
# Simulate an interrupted install in which the plugin was not copied.
rm "$managed/ClassicMinimap.dll"
"${installer[@]}" install "$tmp/game"
"${installer[@]}" verify "$tmp/game"
# A modified game assembly must never be silently overwritten.
cp "$managed/Assembly-CSharp.dll" "$tmp/patched.dll"
printf 'modified' >> "$managed/Assembly-CSharp.dll"
if "${installer[@]}" uninstall "$tmp/game"; then
    echo "FAIL: installer accepted a modified game assembly" >&2
    exit 1
fi
cmp "$managed/Assembly-CSharp.dll.classic-minimap.original" "$original"
cp "$tmp/patched.dll" "$managed/Assembly-CSharp.dll"
"${installer[@]}" uninstall "$tmp/game"
cmp "$managed/Assembly-CSharp.dll" "$original"
test ! -e "$managed/ClassicMinimap.dll"
"${installer[@]}" uninstall "$tmp/game"
echo "PASS: install, verify, recovery, modified-assembly protection, uninstall, and byte-for-byte restoration."
