# Display Haacks: project state and handoff

Read this first when picking the project up in a new session.

## Current state (2026-12-03)
- **0.2.3 built, tested offline, awaiting John's test.** John's test of 0.2.2 (log 14:09-14:11): hover behind the pop-up fixed. Black screen again at 14:10:34, 640x480 fullscreen -> 2560x1440 fullscreen (reverted by the countdown). Pattern across all logs: black only for fullscreen -> fullscreen growing to native (also 13:47:25, 1600x900 -> 2560x1440); windowed -> fullscreen 2560x1440 always fine (14:10:17, 14:11:01, 14:11:31, 13:59:35); fullscreen shrinking (2560 -> 640) fine. In fullscreen the borderless window stays 2560x1440 and only Unity's back buffer changes. 0.2.3: SetDisplay with full -> full and a size change does SetResolution(new, windowed), then 0.3 s later (checkStep 10) SetResolution(new, fullscreen), logging the in-between state. If black persists: try only for growing sizes with a longer pause, or windowed at the old size first.
- **0.2.2 built, tested offline, awaiting John's test.** John's test of 0.2.1 (log 13:57-13:59): fixed. The log shows why: going fullscreen -> windowed at 2560 x 1440 leaves Windows' window at 2560x1440 outer with only 2538x1384 inside (title bar and borders take the rest), and Unity's next change then misbehaved (small picture bottom-left, black fullscreen). FitWindowed sizes the window so its inside matches (outer 2582x1496 for 2560x1440 at DPI 144); smaller sizes now come out exact and centred, and both returns to 2560 x 1440 fullscreen were shown and kept. Remaining in 0.2.1: rows behind the Keep pop-up lit up under the mouse (toolkit Clicks.Add tracks hover for any registered rect). 0.2.2: Harmony prefix on Clicks.Add skips every tracker but the pop-up's own while it is open (same fix as Mod Haacks 0.7.1).
- **0.2.1 built, tested offline, awaiting John's test.** John's test of 0.2.0 (log 13:45-13:48): Confirm, Keep, Go back, Back and the 15 s countdown all work. Two problems: (1) windowed below 2560 x 1440 kept a screen-sized window (title bar visible) with the game small in the bottom-left: Unity resized its back buffer but Windows didn't resize the window, typical of a maximized window; (2) fullscreen at 2560 x 1440 (native) from windowed or from 1600 x 900 fullscreen goes black after a split second, every time; a restart at that size is fine. John's desktop scaling is above 100%. Launcher hidden comes back with Shift or Ctrl held at start.
  - 0.2.1 (GameWindow.cs, Win32 user32): un-maximize before SetResolution; 0.25 s later log window state and, for windowed, SetWindowPos so the client area is the chosen size, centred in the work area; log again. Keep pop-up cursor starts on Go back; input ignored for 0.5 s after opening. Next for the black screen if it remains: read the before/after lines (maximized? borderless? sizes vs monitor?), then try e.g. fullscreen in two steps (windowed at native, then fullscreen) or Screen.fullScreen alone.
- **0.2.0 built, tested offline (44 checks), awaiting John's test.** John's Windows test of 0.1.0 (3 logs, 13:05-13:12): rows appeared (1 monitor, so no Monitor row), every resize logged as done, launcher Hidden/Shown wrote the file and took effect on restart (13:10 start read dialog 2, 13:11 start read dialog 1). Problem: going back to 2560 x 1440 fullscreen from windowed (or from 1600 x 900 fullscreen) sometimes left a black screen; Unity reported the size as reached, the game kept running, and the next start was fine at that size. Which exact step goes black is not pinned down.
  - 0.2.0 (John's idea, refined): left/right only picks ("(Confirm to apply)" on the picked value), Confirm (SettingsScreen.Activate prefix) applies both picks, then KeepPopup "Keep this display?" (Keep / Go back; Back = Go back; 15 s countdown from OnUpdate reverts with no answer). Pop-up drawn in a SettingsScreen.Draw postfix with the toolkit skin (ToolkitUi copied from Mod Haacks), input taken in a Tick prefix. Unapplied picks are dropped on SetPage; OnQuit reverts if the pop-up is open.
  - Mod Haacks gave no conflict for Disable Unity Launcher vs Display Haacks: Mod Haacks can't know a DLL mod edits globalgamemanagers. Display Haacks' side now also treats a switched-on (not yet placed) Mod Haacks mod with DQ8MR_Data/globalgamemanagers as the owner. The Mod Haacks side (a declared-files line in mod.txt, or a known list) is noted in Mod Haacks' HANDOFF on `next`.
- **0.1.0 built, tested offline, awaiting John's Windows test.** Started from the Mod Haacks HANDOFF entry of 2026-12-03 (branch `next` of cloudhaacker/DQ8MR-Mod-Haacks-Menu): display settings as their own small mod, not part of Mod Haacks.
- Rows on Settings > Video, above VSync: Display mode (Fullscreen/Windowed), Resolution, Monitor (only with 2+ monitors, next start, Unity's `UnitySelectMonitor` pref), Unity Launcher (Shown/Hidden, next start). Under Wine only the Unity Launcher row.
- How the rows get there: the toolkit's own option list `DQ8MR.Mods.Toolkit.ModOptions.Add(label, choices, Func<int> get, Action<int> set, order)` (internal, so called through reflection). The toolkit chooses a row's page by label in `SettingsScreen.VideoOrder`/`OptionPage`; a Harmony postfix on `VideoOrder` returns 0 for our labels (Video page, first group). Our Order values 1-4 sort before VSync (45) and Run in background (47). A postfix on `SetPage(Video)` refreshes the resolution list. No drawing or input code of our own.
- Display mode and Resolution apply 0.8 s after the last press (`VideoRows.Tick` from `OnUpdate`), so scrolling doesn't resize at every step. The row keeps showing the choice until Unity has resized (up to 2 s), then re-reads.
- Unity Launcher: changes only `PlayerSettings.displayResolutionDialog` (1 shown, 2 hidden by default) and `resizableWindow` (off/on) in the player's own `DQ8MR_Data/globalgamemanagers` (Engine/LauncherSetting.cs parses SerializedFile 17, finds PlayerSettings, then the field run around displayResolutionDialog; must match exactly once). On John's file: offsets 4388 and 4425. Backup of the file before each change in `UserData/DisplayHaacks/globalgamemanagers.before-change`; temp write + verify; if busy, retried at quit. Refuses while Mod Haacks' state.txt says it has placed a file there.
- Credit: TimsRetroSessions' "Disable Unity Launcher" mod (John's copy: `Disable_Unity_Launcher_7_1_2026-10-26...rar`) supplied the values (dialog 2, resizable on). Compared 2026-12-03: his PlayerSettings differs from John's in exactly those 2 bytes, but his file's ScriptMapper (shader list) has 4272 entries vs the current port's 4269, so it comes from another port build. That is why Display Haacks patches in place instead of shipping a file. Nexus page: https://www.nexusmods.com/dragonquestviii/mods/7 (linked in the README).
- Name decided by John (2026-12-03): "Display Haacks" ("Video Haacks" was an earlier name he dropped). Repo cloudhaacker/DQ8MR-Display-Haacks, DLL DisplayHaacks-verX.Y.Z.dll, backups in UserData/DisplayHaacks.

## To test (John, Windows)
1. Settings > Video shows Framerate, Display mode, Resolution, (Monitor), Unity Launcher, then VSync and the rest.
2. Windowed <-> Fullscreen and a few resolutions; values persist after a restart.
3. Unity Launcher: Mod Haacks' Disable Unity Launcher switched off first (or the row says "Set by Mod Haacks"); Hidden -> restart -> no launcher; which key held at start brings it back (Shift/Alt/Ctrl?); Shown -> restart -> launcher back.
4. With two monitors: Monitor 2 -> restart -> game on monitor 2.
5. Send `MelonLoader/Latest.log` (Display Haacks lines log every step with full paths).

## Ideas not started
- Quality level row: probably little effect, since the port does its own AA and shadows; check `QualitySettings.names` in a log first.
- A "keep this resolution?" countdown that reverts after 10 s if not confirmed (common in PC games); only worth it if a bad resolution ever leaves the screen unusable.
- A `mod.txt` so Mod Haacks shows Display Haacks with a description and category.

## Working agreements
- John has the ideas, designs and tests; Claude writes the code and explains in plain language. Say so plainly in READMEs, release notes and posts.
- One fix per release (small bundles only if John agrees). Each release: bump `Version` in `src/DisplayHaacksMod.cs`, update this file and `CHANGELOG.md`, run `tests/run.sh`, commit as cloudhaacker with the session's attribution trailer, push with `git -c push.negotiate=true push`, send John the DLL zipped.
- Read John's logs in full before diagnosing. Start each reply with one sentence saying what comes next. Explain any GitHub steps.
- Must work wherever the game runs: Windows and Wine (AYN Thor via DroidDeck Dual Screen). Use `Path.Combine`.
- Design goal (John): everything should look like it was always part of the game. Use the toolkit's own rows; no custom drawing.

## Safety rules
- Never disturb the live game: rows only through the toolkit's ModOptions list.
- Never lose a user's files: backup before every change to globalgamemanagers, verify every write, change nothing if the layout isn't recognised.
- Never touch `DQ8MR_Data/Managed` or save files. Log every step with full paths.

## Setup
- Game: DQ8MR (port build of 2026-12-02), Unity 2017.4.8f1, Mono x64, D3D11 fullscreen mode "Fullscreen Window". MelonLoader 0.5.7 Open-Beta with HarmonyX.
- Build: `./build.sh MANAGED_DIR MELONLOADER_DIR out` (needs `mcs` and `mono`). Tests: `tests/run.sh MANAGED_DIR MELONLOADER_DIR ORIGINAL_GGM [TIMS_GGM]` (the VideoRows test stands in for Unity's screen and skips `Clicks.Take`, which needs the engine).

## Release history
- 0.1.0 (2026-12-03): Display mode, Resolution, Monitor and Unity Launcher rows.
- 0.2.0 (2026-12-03): pick, Confirm, Keep this display? with 15 s automatic go-back.
- 0.2.1 (2026-12-03): un-maximize and size the window, window state in the log, pop-up starts on Go back.
- 0.2.2 (2026-12-03): rows behind the Keep pop-up don't light up under the mouse.
- 0.2.3 (2026-12-03): fullscreen -> fullscreen size changes go through windowed.
