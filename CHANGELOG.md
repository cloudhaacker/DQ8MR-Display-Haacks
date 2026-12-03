# Changelog

## 1.0.0 (2026-12-03)
- First public release (Nexus Mods). Same as 0.3.0, which John tested on Windows: every windowed size and every return to fullscreen worked.
- Rows: Display mode, Resolution (fullscreen = screen size), Unity Launcher, and Monitor with 2+ monitors (not yet tested).
- The DLL is now always called DisplayHaacks.dll, so an update replaces it (John's idea). The version is inside the file (MelonLoader log, Properties > Details) and in the zip's name.

## 0.3.0 (2026-12-03)
- John's test of 0.2.3: still black. Across all his logs, after a smaller fullscreen size had been used, the next two tries at 2560 x 1440 fullscreen went black whichever way, and the third worked; Windows reported the same window state for black and working tries.
- Decided with John: Fullscreen always uses the screen's own size. In Fullscreen, Resolution shows "2560 x 1440 (screen size)"; picking Windowed brings back every size. A windowed size picked on the page is remembered while Display mode is flipped back and forth.
- A game that starts fullscreen at a smaller size (saved from before) shows the screen size, and Confirm on it switches there.

## 0.2.3 (2026-12-03)
- John's test of 0.2.2: rows behind the pop-up stay dark under the mouse. Still black: 640 x 480 fullscreen -> 2560 x 1440 fullscreen. Across his logs every black screen came from fullscreen -> fullscreen at a bigger size (also 1600 x 900 -> 2560 x 1440), and every windowed -> 2560 x 1440 fullscreen worked.
- A fullscreen -> fullscreen size change now goes to windowed at the new size first, then fullscreen 0.3 s later. Going back after the Keep pop-up takes the same path.

## 0.2.2 (2026-12-03)
- John's test of 0.2.1: every windowed size now gets the right window, and going back to 2560 x 1440 fullscreen works (no black screen), from windowed and from 1600 x 900.
- Rows behind the Keep pop-up no longer light up when the mouse moves over them; only the pop-up's buttons react to the mouse while it is open.

## 0.2.1 (2026-12-03)
- John's test of 0.2.0: windowed sizes below the screen size kept a screen-sized window with the game drawn small in its bottom-left corner; going to 2560 x 1440 fullscreen still went black after a split second. Launcher comes back with Shift or Ctrl held at start.
- Before each display change the game window is un-maximized (a maximized window ignores size changes). A moment after a windowed change, the window's inside is checked and, if Windows kept it wrong, set to the chosen size and centred.
- The log now shows what Windows reports about the window before and after each change (inside and outside size, maximized, title bar or borderless, DPI, monitor and work area), to pin down the black screen.
- Keep pop-up: the cursor starts on Go back, and presses in its first half second are ignored, so a blind press on a black screen goes back.

## 0.2.0 (2026-12-03)
- John's test of 0.1.0: going back to 2560 x 1440 fullscreen from windowed left the screen black (game still running; fine after a restart).
- Display mode and Resolution no longer apply on their own. Left/right picks (shown with "(Confirm to apply)"), Confirm applies, then a "Keep this display?" pop-up. No answer within 15 seconds, Go back, or Back returns to the previous display, so a black screen fixes itself.
- Leaving the Video page drops an unapplied pick; quitting with the pop-up open goes back first.
- Unity Launcher row: also shows "Set by Mod Haacks" when a Mod Haacks mod carrying globalgamemanagers is switched on but not yet placed.

## 0.1.0 (2026-12-03)
- First version. Settings > Video gets four rows above VSync: Display mode (Fullscreen/Windowed), Resolution, Monitor (with two or more monitors, next start) and Unity Launcher (Shown/Hidden, next start).
- Display mode and Resolution apply about a second after the last press.
- The Unity Launcher row uses the values from TimsRetroSessions' "Disable Unity Launcher" mod, changed in place in the player's own globalgamemanagers, with a backup before each change. It leaves the file alone while Mod Haacks has another mod's copy placed there.
- Under Wine (DroidDeck on the AYN Thor) only the Unity Launcher row appears.
- Named Display Haacks (an early build was briefly called Video Haacks).
- Made by John (ideas, design, testing) and Claude (code).
