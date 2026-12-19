# Kingdom Classic Minimap V2

An exploration minimap for Kingdom: Classic (Steam App 368230). Built against Steam Linux build 1062187, Unity 5.3.4f1, using the game's legacy CLR 2 managed assemblies. The same managed plugin and assembly patch have been tested with the official Windows build through Proton Experimental.

## Downloads

- [Windows installation package](dist/ClassicMinimap-Windows.zip)
- [Linux installation package](dist/ClassicMinimap-Linux.zip)
- [Source archive](dist/ClassicMinimap-Source.zip)
- [Short installation manual](INSTALL.md)

## Install

Close Kingdom Classic, extract the appropriate ZIP, and keep the extracted files together. To locate a custom Steam library, open the game's Properties, Installed Files, Browse.

- **Windows:** double-click `install-windows.cmd` and enter the game's directory when prompted. The installer uses .NET Framework 4.5 or later, available on modern Windows. You can drag a game folder onto the script or enter a directory manually.
- **Linux / Proton:** install the .NET 8 runtime if necessary, then run `bash linux.sh install "/path/to/steamapps/common/Kingdom"`. With the default Steam library, `bash linux.sh install` is sufficient.

Launch the game normally from Steam. On Linux, if Classic immediately closes, use the compatibility launcher described below. Installation keeps a verified backup of the original managed assembly. The installer patches the locally installed game; distribution packages contain no original game files. If Steam updates the game's files, verify the game in Steam before attempting to reinstall the mod.

## Linux startup compatibility

Kingdom Classic's Unity 5.3 player can incorrectly detect a running instance when Chromium-based processes are active. The same unmodified game also crashed during audio initialization on the tested Linux system with ALSA 1.2.16.1.

The Linux package includes `launch-linux.sh` and a 32-bit compatibility library. The launcher corrects the faulty process detection and, when available, uses the ALSA libraries from Steam's installed Legacy Runtime. The PulseAudio-compatible audio connection was verified on the tested PipeWire desktop. The launcher runs the native game on the host and retains Steam's process tracking. No system libraries are replaced.

In Steam, open Kingdom Classic's Properties, General, Launch Options and enter the full path to the extracted launcher followed by `%command%`:

```text
"/absolute/path/to/launch-linux.sh" %command%
```

Alternatively, run `bash launch-linux.sh "/path/to/Kingdom/Kingdom.x86"`. Keep the launcher and its shared library in the same folder. The startup workaround is for the native Linux executable only. For the Windows build through Proton, run the patched Windows game normally.

## Use

- The minimap appears in the upper-left corner when gameplay starts. The gold line marks the monarch, the green track is explored terrain, and dark track sections remain unexplored.
- Discovered towers use red squares, walls green, and farm buildings yellow. Outlines indicate a construction site or wreck, patterned squares indicate queued construction, and filled squares indicate completed levels. Higher tiers form a vertical stack, with a patterned top square while upgrading.
- Blue shop squares contain a role letter (A archer, B builder, F farmer, S shield, C catapult). White camp squares display the live number of available beggars, including zero. The kingdom keeps its gold K, portals retain their purple P, merchants use a cyan diamond, and chests use a gold coin.
- Closely spaced sites occupy extra rows, so the minimap retains every discovered marker. Markers refresh once per second and follow active scaffolding when the original building is temporarily inactive.
- Use **F8** to toggle the overlay. Exploration continues while hidden.
- Change width (340–760 at 1080p) and background opacity (0.3–1) in `classic-minimap.cfg` in the game's Unity persistent data directory. Restart the game to apply changes.
- Exploration is saved in a separate `.minimap` file whenever the game saves. Loading an existing game without a sidecar starts the minimap unexplored. Restored data is tied to the exact game save, so exploration from another or restarted campaign is not mixed in.

## Remove

Close the game first. Run `uninstall-windows.cmd` on Windows or `bash linux.sh uninstall [game-directory]` on Linux. The installer restores the byte-for-byte original assembly and removes the mod DLL. Exploration sidecars and configuration remain available for reinstalling. A small lock file remains in the Managed directory for safe installer concurrency. The Linux compatibility launcher is independent of the minimap and can remain configured to fix the original game startup. To remove the launcher, clear its Steam launch option.

## Build from source

A C# compiler is required, along with the original game Managed folder, .NET Framework 4.5 reference assemblies, Mono.Cecil 0.11.1, a .NET 8 runtime, and GCC with 32-bit C development support for the Linux compatibility library. The Linux build script can use the Roslyn compiler bundled in Wine Mono (as in this workspace) or a compiler built for .NET that can run through `dotnet exec`.

```sh
scripts/build.sh "/path/to/Kingdom"
```

Set `CSC_PATH`, `FRAMEWORK_REFS`, and `CECIL_PATH` if dependencies are installed at different locations. The script compiles the plugin using the game's original framework references and the installer using .NET Framework 4.5 references.

## Validation

```sh
scripts/test.sh "/path/to/Kingdom"
```

This copies the necessary managed game DLLs to a temporary directory, installs, checks the actual patched IL and exploration/save logic, exercises repeat installation and recovery, uninstalls and compares the restored assembly to the original.

Live gameplay was tested on native Linux and the official Windows build through Proton Experimental after desktop access was enabled. See TEST-RESULTS.md for the observed behavior and remaining native Windows validation.
