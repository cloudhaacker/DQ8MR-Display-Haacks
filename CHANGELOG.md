# Changelog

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
