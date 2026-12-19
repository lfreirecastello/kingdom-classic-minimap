# Classic Minimap test results

## V2 – Visual structure markers

- Built the release against the original Linux Unity 5.3 managed assemblies and verified installation on both official Steam depots. All **40 assertions** passed on each build, including the new layout, marker tiers, overlaps, zero camp counts and existing save compatibility.
- Real game window tested at **1920 × 1080** on Linux. An isolated test campaign used the game's own prefab upgrade, construction completion, damage and recruitment APIs to exercise the actual scene components. The test-only instrumentation is guarded at compile time and excluded from the release DLL.
- Confirmed red tower foundation → queued scaffold → built tier 1 → queued tier 2 → two filled levels. The same physical site remained represented throughout.
- Confirmed green wall foundation → queued → built → destroyed wreck → repaired → tier 2 upgrade and completion.
- Confirmed yellow farm site → queued → built → tier 2 upgrade and completion.
- Confirmed blue A/B shops, gold K, purple portals, coin chests, cyan merchant and white camp counts. Recruitment at the same camp changed its displayed count from 2 to 1, and actual spawning restored it to 2. A zero-count camp was also observed.
- In a controlled full-island stress case the scene contained 76 revealed markers and the layout retained all 76 in seven rows. No marker is suppressed for collision. The 100% reveal was confined to the isolated test session.
- Original exploration sidecars loaded without migration. The production Linux build loaded a separate copy of the user's 59%-explored campaign, showing all five shop-role letters, multi-level structures and numbered camps. Saved the copy with 611 explored cells and verified the original game save hash was unchanged.
- Production Windows gameplay through Proton at 1920 × 1080 restored 32% exploration, riding increased it to 35%, F8 hid and restored the overlay, and the menu hid it. Save + Quit wrote a valid sidecar with 359 explored cells. No minimap exceptions were observed in these tests.
- Native Windows remains unverified on this Linux machine. The official Windows executable was separately play-tested through Proton. No formal frame-time benchmark was performed.

- Camp badge follow-up: the count is now rendered as a centered pixel glyph inside the white square, with padding independent of Unity font alignment. Rebuilt both packages, passed 40 assertions on both depots, and inspected the live 1920×1080 native and Windows-through-Proton screenshots.

### V2 evidence retained locally

- Queued tower and actual scaffolding (`v2-hd-tower-queued.png`)
- Tower upgrade (`v2-hd-tower-upgrade.png`)
- Farm upgrade (`v2-hd-farm-upgrade.png`)
- All 76 markers and tier stacks (`v2-hd-full-map.png`)
- Camp after recruitment (`v2-hd-beggar-recruited.png`)
- Camp after spawn (`v2-hd-beggar-spawned.png`)
- Installed Linux release on copied campaign (`v2-hd-installed.png`)
- Windows production gameplay at 35% (`v2-hd-windows-explored.png`)
- Windows F8 hidden (`v2-hd-windows-hidden.png`)
- Centered camp counts in the installed release (`v2-camp-badges-detail.png`)
- Filtered real scene test log (`v2-live-states.log`)

## V1 – Original gameplay and compatibility validation


## Target builds

Steam Kingdom Classic build 1062187, Unity 5.3.4f1, legacy CLR 2 Mono. The original Linux and official Windows depots were tested independently. The Windows game was downloaded using Steam's depot downloader into a separate directory and run through Proton Experimental.

## Automated verification

- Compiled the plugin against the original installed Unity and game assemblies and the installer against .NET Framework 4.5.
- Passed all 30 assertions on both Linux and Windows game assemblies, including fog of war, world coordinate mapping, save fingerprinting, sidecar replacement, invalid/missing saves and all six injected hooks.
- Passed repeat installation, verification, recovery from a missing plugin, refusal to overwrite a modified game assembly, repeated uninstall, and byte-for-byte restoration for both builds.

## Observed native Linux gameplay

- Reproduced the same startup failure with the original game assembly and the patched one. The Unity 5.3 player falsely reported an existing game process; after fixing that check, the original game aborted during ALSA device discovery.
- Added a scoped Linux compatibility launcher using Steam's installed legacy ALSA and PulseAudio libraries. Verified launch of the actual installed Steam game and the active audio stream on PipeWire. The Steam launch option retains the startup fix.
- Played via desktop keyboard automation and captured the real window. Fog of war expanded from 3% to 19% in a copied campaign.
- Verified the moving monarch indicator, tower and castle markers, chest appearing after building the campfire, and shop marker after the shops opened. Landmark priority was adjusted so nearby tower sites cannot hide the castle.
- Verified F8 hide/show, menu hiding, and the map remaining hidden during the loader.
- Saved through the game's Save + Quit button, verified the separate sidecar and matching save hash, relaunched, and observed the restored map.
- Restarted an isolated campaign and verified fresh exploration.
- Increased the overlay's minimum scale and legend spacing after inspecting the first gameplay screenshots at 1280 × 720.
- Installed the final build into the user's actual game directory and verified the assembly and backup. The original user save was unchanged throughout; gameplay used an isolated test profile and a copy of that save.

## Observed Windows build through Proton

- Installed and verified the plugin against the official Windows depot.
- Launched the Windows executable through Proton Experimental with an isolated compatibility prefix.
- Played the game at 1280 × 720 and saw the minimap with exploration increasing from 6% to 10%.
- Verified F8 hide/show, Save + Quit, and a valid exploration sidecar with 104 explored cells.
- Relaunched and observed restored 10% exploration. Rechecked the final build after improving loading-screen visibility and marker priority. Rode farther through the world to 32%, confirming castle and beggar camp markers, and saved 331 explored cells.

## Remaining coverage

Native Windows execution was not available on the Linux test machine. Windows installer behavior was tested against the Windows depot using the cross-platform installer, but the installer and game still need a run directly on a Windows PC. A formal frame-time benchmark and individual visual confirmation of every landmark subtype remain outside the completed gameplay smoke tests.

## Screenshots

These evidence images are retained in the development workspace.

- Native Steam launch, camp and shops (`steam-launch-final.png`)
- Restored Linux exploration (`final-native-resumed.png`)
- New campaign with fresh exploration (`new-campaign.png`)
- Windows build under Proton (`final-windows-proton.png`)
- Windows route with beggar camps and 32% exploration (`windows-route-4.png`)
- Windows F8 hidden (`windows-proton-hidden.png`)

Source for the legacy Unity false-single-instance issue: Unity's [Linux bug discussion](https://discussions.unity.com/t/bug-in-unity-when-running-chrome-on-linux/646017). The game-specific fixes were verified locally.
