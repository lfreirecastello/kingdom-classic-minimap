#!/usr/bin/env bash
set -euo pipefail
base="$(cd "$(dirname "$0")" && pwd)"
if [[ $# -eq 0 ]]; then
    set -- "$HOME/.local/share/Steam/steamapps/common/Kingdom/Kingdom.x86"
fi
# Steam may supply a legacy runtime container and its reaper before the game.
# Run the native player on the host with the selected compatibility libraries;
# retain Steam's launch/reaper pair for normal app lifecycle tracking.
if [[ "$(basename "$1")" == "steam-launch-wrapper" ]]; then
    arguments=("$@")
    for index in "${!arguments[@]}"; do
        if [[ "$(basename "${arguments[$index]}")" == "Kingdom.x86" &&
              "$index" -gt 0 && "${arguments[$((index-1))]}" == "--" ]]; then
            if [[ "${#arguments[@]}" -ge 6 && "$(basename "${arguments[2]}")" == "reaper" &&
                  "${arguments[5]}" == "--" ]]; then
                exec "${arguments[@]:0:6}" "$base/launch-linux.sh" "${arguments[@]:index}"
            fi
            exec "$base/launch-linux.sh" "${arguments[@]:index}"
        fi
    done
    echo "Kingdom Classic was not found in the Steam launch command." >&2
    exit 1
fi
game="$(realpath "$1")"
shift
if [[ "$(basename "$game")" != "Kingdom.x86" || ! -x "$game" ]]; then
    echo "Expected the native Kingdom Classic executable. Use launch-linux.sh /path/to/Kingdom.x86 [game arguments]." >&2
    exit 1
fi
# Select the older ALSA library bundled with the installed Steam Legacy Runtime,
# while keeping the game's graphics and other libraries on the host.
runtime=""
for candidate in "$(dirname "$(dirname "$game")")/SteamLinuxRuntime/steam-runtime" \
    "$HOME/.local/share/Steam/steamapps/common/SteamLinuxRuntime/steam-runtime" \
    "$HOME/.steam/steam/steamapps/common/SteamLinuxRuntime/steam-runtime" \
    "${STEAM_RUNTIME:-}"; do
    if [[ -n "$candidate" && -f "$candidate/usr/lib/i386-linux-gnu/libasound.so.2" ]]; then
        runtime="$candidate/usr/lib/i386-linux-gnu"
        break
    fi
done
# LD_PRELOAD uses spaces as separators even when the env assignment is quoted.
# A temporary path with no spaces supports Steam libraries and mod folders with spaces.
compat_dir="$(mktemp -d /tmp/classic-minimap-runtime.XXXXXXXX)"
trap 'rm -rf -- "$compat_dir"' EXIT
ln -s "$base/libunity-classic-compat.so" "$compat_dir/libunity-classic-compat.so"
if [[ -n "$runtime" ]]; then
    ln -s "$runtime/libasound.so.2" "$compat_dir/libasound.so"
    ln -s "$runtime/libasound.so.2" "$compat_dir/libasound.so.2"
    export LD_LIBRARY_PATH="$compat_dir${LD_LIBRARY_PATH:+:$LD_LIBRARY_PATH}"
    # The legacy ALSA library cannot load modern PipeWire ALSA modules.
    # Where a PulseAudio-compatible server exists, use the matching legacy Pulse module.
    if [[ -S "${XDG_RUNTIME_DIR:-/run/user/$(id -u)}/pulse/native" &&
          -f "$runtime/alsa-lib/libasound_module_pcm_pulse.so" &&
          -f "$runtime/libpulse.so.0" ]]; then
        for library in libpulse.so.0 libpulsecommon-1.1.so libjson.so.0 \
            libsndfile.so.1 libasyncns.so.0 libFLAC.so.8 libvorbisenc.so.2 libvorbis.so.0 libogg.so.0; do
            if [[ -f "$runtime/$library" ]]; then
                ln -s "$runtime/$library" "$compat_dir/$library"
            fi
        done
        cat > "$compat_dir/alsa.conf" <<CONFIG
pcm_type.pulse {
    lib "$runtime/alsa-lib/libasound_module_pcm_pulse.so"
}
ctl_type.pulse {
    lib "$runtime/alsa-lib/libasound_module_ctl_pulse.so"
}
pcm.!default {
    type pulse
    hint { show on description "Default audio" }
}
ctl.!default { type pulse }
CONFIG
        export ALSA_CONFIG_PATH="$compat_dir/alsa.conf"
    fi
fi
cd "$(dirname "$game")"
env LD_PRELOAD="$compat_dir/libunity-classic-compat.so${LD_PRELOAD:+:$LD_PRELOAD}" \
    SteamAppId="${SteamAppId:-368230}" SteamGameId="${SteamGameId:-368230}" \
    "$game" "$@"
