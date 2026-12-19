#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
game_dir="${1:-$HOME/.local/share/Steam/steamapps/common/Kingdom}"
managed="$game_dir/Kingdom_Data/Managed"
game_assembly="$managed/Assembly-CSharp.dll"
if [[ -f "$game_assembly.classic-minimap.original" ]]; then
    game_assembly="$game_assembly.classic-minimap.original"
fi
# All three dependency paths can be supplied explicitly for other development environments.
mono_root="${WINE_MONO_ROOT:-/opt/wine-cachyos/share/wine/mono/wine-mono-10.4.1}"
compiler="${CSC_PATH:-$mono_root/lib/mono/4.5/csc.exe}"
framework="${FRAMEWORK_REFS:-$mono_root/lib/mono/4.5-api}"
cecil="${CECIL_PATH:-$mono_root/lib/mono/gac/Mono.Cecil/0.11.1.0__0738eb9f132ed756/Mono.Cecil.dll}"
mkdir -p dist
runtime=dist/ClassicMinimapInstaller.runtimeconfig.json
cat > "$runtime" <<'JSON'
{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"8.0.0"},"rollForward":"LatestMajor"}}
JSON
csc=(dotnet exec --runtimeconfig "$runtime" "$compiler" -nologo -noconfig -nostdlib -optimize)
"${csc[@]}" -langversion:3 -target:library -out:dist/ClassicMinimap.dll \
    -r:"$managed/mscorlib.dll" -r:"$managed/System.dll" -r:"$managed/System.Core.dll" \
    -r:"$managed/UnityEngine.dll" -r:"$game_assembly" src/Exploration.cs src/Markers.cs src/SceneMarkers.cs src/Minimap.cs
cp "$cecil" dist/Mono.Cecil.dll
"${csc[@]}" -r:"$framework/mscorlib.dll" -r:"$framework/System.dll" -r:"$framework/System.Core.dll" \
    -r:dist/Mono.Cecil.dll -out:dist/ClassicMinimapInstaller.exe src/Installer.cs

gcc -m32 -Wall -Wextra -shared -fPIC -pthread -ldl \
    -o dist/libunity-classic-compat.so src/UnityLinuxCompat.c
