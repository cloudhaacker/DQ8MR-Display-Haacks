# Display Haacks

**Resolution, window mode and monitor choices inside Dragon Quest VIII: Masterpiece Reborn's own Settings > Video page (PC).**

Unity shows a launcher window (the "Unity Launcher") before the game starts. That window is the only place to pick a resolution, windowed or fullscreen, and a monitor. Many players hide the launcher with a mod, and then they can't change those settings anymore. Display Haacks moves the choices into the game's Video page, next to VSync and the other display settings, and adds a row that hides or shows the launcher itself.

> **How this is made:** John (cloudhaacker) has the ideas, designs and tests everything. Claude, an AI by Anthropic, writes the code. Nothing here is presented as hand-written by John.

## The rows

Settings > Video, above VSync:

| Row | Choices | When it applies |
|---|---|---|
| Display mode | Fullscreen, Windowed | Pick with left/right, press Confirm to apply, then Keep |
| Resolution | Windowed: the sizes your monitor offers. Fullscreen: your screen's own size | Pick with left/right, press Confirm to apply, then Keep |
| Monitor | 1, 2, ... (only shown with two or more monitors) | Next start |
| Unity Launcher | Shown, Hidden | Next start |

- Scrolling through Display mode and Resolution changes nothing yet: the picked value shows "(Confirm to apply)". Press Confirm on either row to apply both.
- After applying, a **Keep this display?** pop-up appears, with the cursor on Go back. Choose Keep to stay. Go back, Back, or **no answer within 15 seconds** returns to the display you had. So if a change ever leaves the screen black or unreadable, just wait: it comes back by itself.
- Leaving the Video page without pressing Confirm drops the pick.
- Unity remembers the display mode and resolution by itself, so the next start uses them, with or without the launcher.
- **Fullscreen always uses your screen's own size.** In this game, fullscreen is a borderless window covering the screen (Unity 2017.4's "fullscreen window"), so a smaller fullscreen size only stretched a smaller, blurrier picture over it. And after one had been used, going back to the screen's own size went black on the next tries. Smaller sizes are in Windowed, where they give a smaller window.
- **Under Wine** (for example DroidDeck on the AYN Thor), DroidDeck decides the window size, so only the Unity Launcher row appears there.

## The Unity Launcher row, and credit to TimsRetroSessions

The values for hiding the launcher come from **TimsRetroSessions' ["Disable Unity Launcher" mod](https://www.nexusmods.com/dragonquestviii/mods/7)**. He worked out which two settings in `DQ8MR_Data/globalgamemanagers` to change: the launcher becomes "hidden unless a key is held at start", and the window becomes resizable by dragging its edges. Thank you, Tim.

Display Haacks uses the same two values, with one difference in how they get there. His mod is a complete replacement `globalgamemanagers` file. That file also holds other things the Masterpiece Reborn port updates (for example its list of shaders), so a replacement made from a different port build carries that build's content along. The copy tested here came from a different build than the current port (its shader list has 4,272 entries; the current port has 4,269). Display Haacks changes only those two values in **your own** copy of the file and leaves everything else as the port made it.

How it does that safely:
- It checks the file is laid out the way Unity 2017.4 writes it, and changes nothing if not.
- It keeps a copy of the file from before each change in `UserData/DisplayHaacks/globalgamemanagers.before-change`.
- It writes a temporary copy first, checks it, then puts it in place and checks it again.
- If a Mod Haacks mod that carries its own copy of the file (for example Disable Unity Launcher) is switched on, or its copy is in place, the row says "Set by Mod Haacks" and leaves the file alone. Switch that mod off in Mod Haacks to use the row instead.

If the launcher is hidden and you want it once, **hold Shift or Ctrl while the game starts** (tested by John on Windows).

## Requirements

- [Dragon Quest VIII - Masterpiece Reborn](https://www.nexusmods.com/dragonquestviii/mods/1) by the Masterpiece Reborn Team (the PC port), Unity 2017.4.8f1 build
- MelonLoader 0.5.7 Open-Beta ("MelonLoader for DQ8" on the Dragon Quest VIII Nexus)

## Install

1. Put `DisplayHaacks.dll` in the game's `Mods` folder. To update, replace it with the new one (the name never changes; the version shows in MelonLoader's log and in the file's Properties > Details).
2. If you use Mod Haacks with TimsRetroSessions' Disable Unity Launcher, you can keep it or switch it off and use the Unity Launcher row instead. Both work; only one decides at a time.

To remove: set the Unity Launcher row to Shown first if you want the launcher back, then delete the DLL.

## Status

| Version | What | State |
|---|---|---|
| 0.1.0 | Display mode, Resolution, Monitor and Unity Launcher rows | John's Windows test 2026-12-03: rows, resizing and the launcher row work; one black screen going back to 2560 x 1440 fullscreen |
| 0.2.0 | Pick, Confirm, then "Keep this display?" with automatic go-back after 15 s; launcher row also sees a switched-on (not yet placed) Mod Haacks launcher mod | John's test 2026-12-03: pop-up, Keep, Go back, Back and the countdown all work; launcher returns with Shift or Ctrl. Still: smaller windowed sizes stayed screen-sized (game drawn small, bottom-left), and fullscreen at 2560 x 1440 went black after a split second |
| 0.2.1 | Window un-maximized before each change, windowed size checked and corrected, window state logged; pop-up cursor starts on Go back and ignores presses for half a second | John's test 2026-12-03: all windowed sizes right, fullscreen at 2560 x 1440 no longer black. Left: rows behind the pop-up light up under the mouse |
| 0.2.2 | Rows behind the Keep pop-up no longer light up under the mouse | John's test 2026-12-03: fixed. Left: 640 x 480 fullscreen -> 2560 x 1440 fullscreen went black |
| 0.2.3 | Fullscreen to fullscreen at another size goes through windowed for a moment | John's test 2026-12-03: still black. Every log: after a smaller fullscreen size, the next two tries at the screen's size go black, the third works |
| 0.3.0 | Fullscreen always at the screen's own size; smaller sizes only in Windowed (John's decision) | John's test 2026-12-03: every windowed size and every return to fullscreen worked |
| 1.0.0 | First public release on Nexus Mods | Same code as 0.3.0 |

Not yet tested: the Monitor row (needs two monitors).

## Building

```
./build.sh MANAGED_DIR MELONLOADER_DIR [OUT_DIR]
tests/run.sh MANAGED_DIR MELONLOADER_DIR ORIGINAL_GLOBALGAMEMANAGERS [TIMS_GLOBALGAMEMANAGERS]
```

Needs `mcs` and `mono`. `MANAGED_DIR` is the game's `DQ8MR_Data/Managed`; `MELONLOADER_DIR` holds `MelonLoader.dll` and `0Harmony.dll`.

## Related

- [Mod Haacks](https://github.com/cloudhaacker/DQ8MR-Mod-Haacks-Menu): one in-game place to switch DQ8MR mods on and off. Display Haacks can be switched off there.

## License

MIT. See LICENSE.
