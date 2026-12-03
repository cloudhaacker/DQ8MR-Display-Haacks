using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using MelonLoader;
using DisplayHaacks.Engine;

namespace DisplayHaacks
{
    // The rows Display Haacks adds to the game's Settings > Video page, above VSync:
    //   Display mode    Fullscreen / Windowed                  left/right picks, Confirm applies, then "Keep?"
    //   Resolution      windowed: the sizes the monitor offers; fullscreen: the screen's own size only
    //   Monitor         1, 2, ... (only with 2+ monitors)      applies next start
    //   Unity Launcher  Shown / Hidden                         applies next start
    //
    // How: the Masterpiece Reborn toolkit keeps a list of option rows (ModOptions.All; its own VSync, Anti-aliasing,
    // Run in background... rows are in it). Each row has a label, its choices, and Get/Set. Display Haacks adds its
    // rows to that same list, so they look, move and click exactly like the game's own. The toolkit picks a row's page
    // from its label (SettingsScreen.VideoOrder); a small Harmony postfix there says "Video page, first group" for our
    // labels.
    //
    // Why pick-then-confirm (John's test of 0.1.0, 2026-12-03): going back to 2560 x 1440 fullscreen from windowed left
    // the screen black (the game kept running). A display change now happens only when the player presses Confirm on
    // the row, and a "Keep this display?" pop-up follows. Without "Keep" within 15 seconds, the old display comes back
    // by itself, so a black or unreadable screen fixes itself. Scrolling through sizes never asks anything.
    //
    // Under Wine (AYN Thor with DroidDeck Dual Screen), the window size belongs to DroidDeck, so only the
    // Unity Launcher row is added there.
    internal static class VideoRows
    {
        public const string ModeLabel = "Display mode";
        public const string ResolutionLabel = "Resolution";
        public const string MonitorLabel = "Monitor";
        public const string LauncherLabel = "Unity Launcher";
        public const string MonitorPref = "UnitySelectMonitor"; // Unity's own saved monitor choice, read at start
        public const string ApplyHint = " (Confirm to apply)";
        private const int VideoPage = 1; // SettingsScreen.Page.Video
        private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        internal static Action<string> Log = delegate (string s) { MelonLogger.Msg(s); }; // swapped by offline tests

        private static readonly List<string> labels = new List<string>();
        private static FieldInfo choicesField, labelField, inputField;
        private static IList optionList;
        private static MethodInfo rowAt;
        private static string gameDir;

        // Display mode and resolution: what the player has picked but not yet applied (-1 = nothing picked)
        private static List<Platform.Size> sizes = new List<Platform.Size>();
        private static int pendingSize = -1, pendingMode = -1;

        // Monitor
        private static int monitors, bootMonitor;

        // Unity Launcher
        private static string launcherOwner;
        private static bool launcherHiddenAtBoot, launcherWanted, launcherWaiting, launcherReadable;

        public static void Install(HarmonyLib.Harmony harmony, string game, bool displayRows)
        {
            gameDir = game;
            LauncherFile.Log = Log;
            Type options = GameApi.Find("DQ8MR.Mods.Toolkit.ModOptions");
            Type option = GameApi.Find("DQ8MR.Mods.Toolkit.ModOption");
            Type settings = GameApi.Find("DQ8MR.Mods.Toolkit.SettingsScreen");
            if (options == null || option == null || settings == null) throw new Exception("the toolkit's ModOptions or SettingsScreen is missing");
            MethodInfo add = options.GetMethod("Add", All, null, new[] { typeof(string), typeof(string[]), typeof(Func<int>), typeof(Action<int>), typeof(int) }, null);
            FieldInfo allField = options.GetField("All", All);
            choicesField = option.GetField("Choices", All);
            labelField = option.GetField("Label", All);
            inputField = settings.GetField("_input", All);
            rowAt = settings.GetMethod("RowAt", All);
            MethodInfo videoOrder = settings.GetMethod("VideoOrder", All, null, new[] { typeof(string) }, null);
            if (add == null || allField == null || choicesField == null || labelField == null || videoOrder == null || rowAt == null)
                throw new Exception("the toolkit's option rows changed shape");
            optionList = (IList)allField.GetValue(null);

            harmony.Patch(videoOrder, null, new HarmonyLib.HarmonyMethod(typeof(VideoRows).GetMethod("AfterVideoOrder", All)));
            Patch(harmony, settings, "SetPage", null, "AfterSetPage");

            if (displayRows)
            {
                // Confirm on Display mode / Resolution applies; the Keep pop-up takes the Settings screen's frames.
                Patch(harmony, settings, "Activate", "BeforeActivate", null);
                Patch(harmony, settings, "Tick", "BeforeTick", null);
                Patch(harmony, settings, "Draw", null, "AfterDraw");
                // The toolkit highlights whatever registered box the mouse is over, and the Settings rows register
                // theirs before the pop-up is drawn. While the pop-up is open, only its own buttons may register,
                // so a bumped mouse doesn't light up rows behind it (John's 0.2.1 test; Mod Haacks 0.7.1 had the same).
                Type clickType = GameApi.Find("DQ8MR.Mods.Toolkit.Clicks");
                MethodInfo clickAdd = clickType == null ? null : clickType.GetMethod("Add", All, null, new[] { typeof(UnityEngine.Rect), typeof(int) }, null);
                if (clickAdd != null) harmony.Patch(clickAdd, new HarmonyLib.HarmonyMethod(typeof(VideoRows).GetMethod("BeforeClicksAdd", All)), null);
                else Log("Clicks.Add not found; rows behind the Keep pop-up may still light up under the mouse");
                string problem;
                if (!KeepPopup.Init(out problem)) Log("the Keep pop-up can't be drawn (" + problem + "); a display change still goes back by itself after " + KeepPopup.Seconds + " s unless kept");

                RefreshSizes();
                Add(add, ModeLabel, ModeChoices(), GetMode, SetMode, 1);
                Add(add, ResolutionLabel, SizeChoices(), GetSize, SetSize, 2);
                Platform.Size screen;
                try { screen = Platform.ScreenSize(); } catch (Exception) { screen = Platform.Current(); }
                var offered = new List<string>();
                try { foreach (Platform.Size o in Platform.Offered()) if (!offered.Contains(o.ToString())) offered.Add(o.ToString()); } catch (Exception) { }
                Log("display now " + Describe(Platform.Current(), Platform.Fullscreen()) + ", screen size " + screen + " (fullscreen always uses it), windowed sizes offered: " + string.Join(", ", offered.ToArray()));
                Platform.Size cur = Platform.Current();
                if (Platform.Fullscreen() && (cur.W != screen.W || cur.H != screen.H))
                    Log("the game started fullscreen at " + cur + ", not the screen size; Resolution shows " + screen + " and Confirm on it switches to that");
                monitors = SafeMonitorCount();
                bootMonitor = Clamp(Platform.GetPref(MonitorPref, 0), monitors);
                if (monitors > 1)
                {
                    Add(add, MonitorLabel, MonitorChoices(), GetMonitor, SetMonitor, 3);
                    Log(monitors + " monitors; the game starts on monitor " + (bootMonitor + 1));
                }
                else
                {
                    Log(monitors + " monitor found, so no Monitor row");
                }
            }
            else
            {
                Log("running under Wine: DroidDeck decides the window size, so only the Unity Launcher row is added");
            }

            launcherOwner = LauncherFile.PlacedByModHaacks(gameDir);
            try
            {
                LauncherSetting s = LauncherFile.ReadNow(gameDir);
                launcherHiddenAtBoot = launcherWanted = s.LauncherHidden;
                launcherReadable = true;
                Log("Unity Launcher is " + (s.LauncherHidden ? "hidden" : "shown") + " (displayResolutionDialog " + s.Dialog + ", resizableWindow " + s.Resizable + ", Unity " + s.UnityVersion + ") in " + LauncherFile.FilePath(gameDir));
            }
            catch (Exception e)
            {
                Log("can't read the Unity Launcher setting, so its row only shows that: " + e.Message);
            }
            LogOwner();
            Add(add, LauncherLabel, LauncherChoices(), GetLauncher, SetLauncher, 4);
            Log("added " + string.Join(", ", labels.ToArray()) + " to Settings > Video");
        }

        private static void Patch(HarmonyLib.Harmony harmony, Type t, string method, string prefix, string postfix)
        {
            MethodInfo target = null;
            foreach (MethodInfo m in t.GetMethods(All)) if (m.Name == method && m.DeclaringType == t) target = m;
            if (target == null) throw new Exception("SettingsScreen." + method + " missing");
            harmony.Patch(target,
                prefix == null ? null : new HarmonyLib.HarmonyMethod(typeof(VideoRows).GetMethod(prefix, All)),
                postfix == null ? null : new HarmonyLib.HarmonyMethod(typeof(VideoRows).GetMethod(postfix, All)));
        }

        private static void Add(MethodInfo add, string label, string[] choices, Func<int> get, Action<int> set, int order)
        {
            add.Invoke(null, new object[] { label, choices, get, set, order });
            labels.Add(label);
        }

        private static object Row(string label)
        {
            foreach (object o in optionList) if ((string)labelField.GetValue(o) == label) return o;
            return null;
        }

        private static void SetChoices(string label, string[] choices)
        {
            object row = Row(label);
            if (row != null) choicesField.SetValue(row, choices);
        }

        // The label of the option row at a Settings list index, or null for the toolkit's own fixed rows.
        private static string LabelAt(object settings, int index)
        {
            object[] args = { index, 0 };
            int row = Convert.ToInt32(rowAt.Invoke(settings, args));
            if (row != -1) return null;
            int opt = (int)args[1];
            return opt >= 0 && opt < optionList.Count ? (string)labelField.GetValue(optionList[opt]) : null;
        }

        // Toolkit: VideoOrder(label) >= 0 puts a row on the Video page; 0 is the first group (with VSync). Our Order
        // numbers (1-4) are below VSync's (45), so our rows come first.
        private static void AfterVideoOrder(object[] __args, ref int __result)
        {
            string label = __args[0] as string;
            if (label != null && labels.Contains(label)) __result = 0;
        }

        // Any page change: a picked but unapplied display choice is dropped, and the rows re-read what is true now.
        private static void AfterSetPage(object[] __args)
        {
            try
            {
                if (pendingSize >= 0 || pendingMode >= 0) Log("left the Video page without pressing Confirm; display choice not applied");
                pendingSize = pendingMode = -1;
                windowedPick = new Platform.Size(0, 0);
                RefreshSizes();
                if (Convert.ToInt32(__args[0]) != VideoPage) return;
                if (labels.Contains(ResolutionLabel)) RefreshRows();
                string owner = LauncherFile.PlacedByModHaacks(gameDir);
                if (owner != launcherOwner)
                {
                    launcherOwner = owner;
                    LogOwner();
                }
                SetChoices(LauncherLabel, LauncherChoices());
            }
            catch (Exception e)
            {
                MelonLogger.Warning("could not refresh the Video rows: " + e.Message);
            }
        }

        // Confirm on Display mode or Resolution: apply what was picked and ask to keep it.
        private static bool BeforeActivate(object __instance, object[] __args, ref bool __result)
        {
            string label;
            try { label = LabelAt(__instance, (int)__args[0]); } catch (Exception) { return true; }
            if (label != ModeLabel && label != ResolutionLabel) return true;
            __result = true;
            if (pendingSize < 0 && pendingMode < 0) return false; // nothing picked: Confirm does nothing here
            Platform.Size from = Platform.Current();
            bool fromFull = Platform.Fullscreen();
            bool toFull = pendingMode >= 0 ? pendingMode == 0 : fromFull;
            Platform.Size to = pendingSize >= 0 && pendingSize < sizes.Count ? sizes[pendingSize] : from;
            if (toFull)
            {
                try { to = Platform.ScreenSize(); } catch (Exception) { }
            }
            pendingSize = pendingMode = -1;
            windowedPick = new Platform.Size(0, 0);
            if (to.W == from.W && to.H == from.H && toFull == fromFull)
            {
                RefreshRows();
                return false;
            }
            Log("display: " + Describe(from, fromFull) + " -> " + Describe(to, toFull) + " (Confirm pressed)");
            if (!SetDisplay(to, toFull)) { RefreshRows(); return false; }
            KeepPopup.Open(Describe(to, toFull), Describe(from, fromFull), delegate
            {
                Log("display kept: " + Describe(Platform.Current(), Platform.Fullscreen()));
                RefreshRows();
            }, delegate (string why)
            {
                Log("display going back to " + Describe(from, fromFull) + " (" + why + ")");
                SetDisplay(from, fromFull);
                RefreshRows();
            });
            return false;
        }

        // While the Keep pop-up is open it gets the Settings screen's frames, so Settings doesn't also react to input.
        private static bool BeforeTick(object __instance, ref bool __result)
        {
            if (!KeepPopup.IsOpen) return true;
            KeepPopup.Tick();
            if (!KeepPopup.IsOpen)
            {
                // The press that closed the pop-up must not also act on Settings.
                try { ToolkitUi.ResetNav(inputField.GetValue(__instance)); } catch (Exception) { }
            }
            __result = true;
            return false;
        }

        private static bool BeforeClicksAdd(object __instance)
        {
            return !KeepPopup.IsOpen || KeepPopup.Owns(__instance);
        }

        private static void AfterDraw(object[] __args)
        {
            if (KeepPopup.IsOpen) KeepPopup.Draw(__args[0]);
        }

        // A display change, then a look at the window a moment later (Unity resizes at the end of the frame).
        private static Platform.Size checkSize;
        private static bool checkFull;
        private static int checkStep = -1;
        private static float checkAt = -1;

        private static bool SetDisplay(Platform.Size size, bool full)
        {
            try
            {
                Log("  before: " + Platform.WindowInfo());
                if (Platform.Unmaximize()) Log("  the window was maximized (Windows then ignores size changes); restored it first");
                checkSize = size;
                checkFull = full;
                Platform.Size now = Platform.Current();
                if (full && Platform.Fullscreen() && (now.W != size.W || now.H != size.H))
                {
                    // John's tests (2026-12-03): fullscreen -> fullscreen at a bigger size (640x480 or 1600x900 ->
                    // 2560x1440) went black every time, while windowed -> fullscreen at that size always worked. In
                    // fullscreen the window stays screen-sized and only Unity's picture changes; going through a
                    // window for a moment takes the path that works.
                    Log("  fullscreen to fullscreen: going through windowed " + size + " first");
                    Platform.SetResolution(size.W, size.H, false);
                    checkStep = 10;
                    checkAt = Platform.Now() + 0.3f;
                    return true;
                }
                Platform.SetResolution(size.W, size.H, full);
                checkStep = 0;
                checkAt = Platform.Now() + 0.25f;
                return true;
            }
            catch (Exception e)
            {
                MelonLogger.Warning("Unity refused the display change: " + e.Message);
                return false;
            }
        }

        private static void CheckWindow()
        {
            if (checkStep < 0 || Platform.Now() < checkAt) return;
            string unity = "Unity " + Describe(Platform.Current(), Platform.Fullscreen());
            if (checkStep == 10)
            {
                Log("  in between: " + Platform.WindowInfo() + "; " + unity + "; now fullscreen");
                try { Platform.SetResolution(checkSize.W, checkSize.H, true); }
                catch (Exception e) { MelonLogger.Warning("Unity refused the display change: " + e.Message); }
                checkStep = 0;
                checkAt = Platform.Now() + 0.25f;
                return;
            }
            if (checkStep == 0)
            {
                Log("  after: " + Platform.WindowInfo() + "; " + unity);
                if (!checkFull && !Platform.InnerIs(checkSize.W, checkSize.H))
                {
                    Log("  the window's inside isn't " + checkSize + "; sizing the window to it");
                    Platform.FitWindowed(checkSize.W, checkSize.H);
                    checkStep = 1;
                    checkAt = Platform.Now() + 0.3f;
                    return;
                }
            }
            else
            {
                Log("  after sizing the window: " + Platform.WindowInfo() + "; " + unity);
            }
            checkStep = -1;
            RefreshRows();
        }

        // Called every frame by the mod: the Keep pop-up's countdown runs even when nothing can be seen or pressed.
        public static void Tick()
        {
            CheckWindow();
            KeepPopup.Countdown();
        }

        // ---- Display mode and Resolution rows ----

        private static string Describe(Platform.Size s, bool full) { return s + (full ? " fullscreen" : " windowed"); }

        private static void RefreshRows()
        {
            RefreshSizes();
            SetChoices(ResolutionLabel, SizeChoices());
            SetChoices(ModeLabel, ModeChoices());
        }

        // Fullscreen always uses the screen's own size (John, 2026-12-03). In this game "fullscreen" is a borderless
        // window covering the screen, so a smaller fullscreen size only stretched a smaller picture over it, and after
        // one had been used, going back to the screen's size went black twice before working (all his logs). Smaller
        // sizes stay available in Windowed, where they give a smaller window.
        private static bool EffectiveFull() { return pendingMode >= 0 ? pendingMode == 0 : Platform.Fullscreen(); }

        private static void RefreshSizes()
        {
            if (EffectiveFull())
            {
                Platform.Size screen;
                try { screen = Platform.ScreenSize(); } catch (Exception) { screen = Platform.Current(); }
                sizes = new List<Platform.Size> { screen };
                return;
            }
            var list = new List<Platform.Size>();
            List<Platform.Size> offered;
            try { offered = Platform.Offered(); } catch (Exception) { offered = new List<Platform.Size>(); }
            offered.Add(Platform.Current());
            foreach (Platform.Size s in offered)
            {
                if (s.W <= 0 || s.H <= 0) continue;
                bool dup = false;
                foreach (Platform.Size t in list) if (t.W == s.W && t.H == s.H) dup = true;
                if (!dup) list.Add(s);
            }
            list.Sort(delegate (Platform.Size a, Platform.Size b) { return a.W != b.W ? a.W.CompareTo(b.W) : a.H.CompareTo(b.H); });
            sizes = list;
        }

        // The picked-but-not-applied choice carries the hint, so the player knows Confirm is needed.
        private static string[] SizeChoices()
        {
            var c = new string[Math.Max(1, sizes.Count)];
            if (sizes.Count == 0) { c[0] = "?"; return c; }
            string tag = EffectiveFull() ? " (screen size)" : "";
            for (int i = 0; i < sizes.Count; i++) c[i] = sizes[i] + tag + (i == pendingSize ? ApplyHint : "");
            return c;
        }

        private static string[] ModeChoices()
        {
            return new[] { "Fullscreen" + (pendingMode == 0 ? ApplyHint : ""), "Windowed" + (pendingMode == 1 ? ApplyHint : "") };
        }

        private static string[] Plain(string[] choices)
        {
            for (int i = 0; i < choices.Length; i++) choices[i] = choices[i].Replace(ApplyHint, "");
            return choices;
        }

        private static bool IsCurrentSize(int i)
        {
            Platform.Size now = Platform.Current();
            return sizes[i].W == now.W && sizes[i].H == now.H;
        }

        private static int CurrentSizeIndex()
        {
            for (int i = 0; i < sizes.Count; i++) if (IsCurrentSize(i)) return i;
            return 0;
        }

        // Back on today's value means nothing is picked any more.
        private static void Tidy()
        {
            if (pendingMode == (Platform.Fullscreen() ? 0 : 1)) pendingMode = -1;
            if (pendingSize >= 0 && pendingSize < sizes.Count && IsCurrentSize(pendingSize)) pendingSize = -1;
            SetChoices(ModeLabel, ModeChoices());
            SetChoices(ResolutionLabel, SizeChoices());
        }

        private static int GetMode()
        {
            if (pendingMode >= 0) return pendingMode;
            return Platform.Fullscreen() ? 0 : 1;
        }

        // Switching the mode swaps the size list: fullscreen offers only the screen size (picked at once if the game
        // isn't at it), windowed offers every size, starting from today's.
        // The windowed size the player picked, kept while they flip Display mode back and forth on the page.
        private static Platform.Size windowedPick;

        private static void SetMode(int v)
        {
            pendingMode = v == (Platform.Fullscreen() ? 0 : 1) ? -1 : v;
            RefreshSizes();
            if (EffectiveFull()) pendingSize = IsCurrentSize(0) ? -1 : 0;
            else
            {
                pendingSize = -1;
                for (int i = 0; i < sizes.Count; i++) if (sizes[i].W == windowedPick.W && sizes[i].H == windowedPick.H) pendingSize = i;
            }
            Tidy();
        }

        private static int GetSize()
        {
            if (pendingSize >= 0 && pendingSize < sizes.Count) return pendingSize;
            return CurrentSizeIndex();
        }

        private static void SetSize(int v)
        {
            pendingSize = v;
            if (!EffectiveFull() && v >= 0 && v < sizes.Count) windowedPick = sizes[v];
            Tidy();
        }

        // ---- Monitor (next start) ----

        private static int SafeMonitorCount()
        {
            try { return Math.Max(1, Platform.MonitorCount()); } catch (Exception) { return 1; }
        }

        private static int Clamp(int v, int n) { return v < 0 || v >= n ? 0 : v; }

        private static string[] MonitorChoices()
        {
            int chosen = Clamp(Platform.GetPref(MonitorPref, 0), monitors);
            var c = new string[monitors];
            for (int i = 0; i < monitors; i++) c[i] = (i + 1) + (i == chosen && i != bootMonitor ? " (next start)" : "");
            return c;
        }

        private static int GetMonitor() { return Clamp(Platform.GetPref(MonitorPref, 0), monitors); }

        private static void SetMonitor(int v)
        {
            Platform.SetPref(MonitorPref, v);
            Log("monitor " + (v + 1) + " chosen (" + MonitorPref + " = " + v + "); the game moves there next start");
            SetChoices(MonitorLabel, MonitorChoices());
        }

        // ---- Unity Launcher (next start) ----

        private static void LogOwner()
        {
            if (launcherOwner != null) Log("Mod Haacks has \"" + launcherOwner + "\" switched on for DQ8MR_Data/globalgamemanagers, so that mod decides the Unity Launcher; the row shows it and doesn't change the file");
            else Log("no Mod Haacks mod is switched on for DQ8MR_Data/globalgamemanagers; the Unity Launcher row can change it");
        }

        private static string[] LauncherChoices()
        {
            if (launcherOwner != null) return new[] { "Set by Mod Haacks" };
            if (!launcherReadable) return new[] { "Unknown" };
            string next = launcherWanted != launcherHiddenAtBoot ? " (next start)" : "";
            return new[] { "Shown" + (launcherWanted ? "" : next), "Hidden" + (launcherWanted ? next : "") };
        }

        private static int GetLauncher()
        {
            if (launcherOwner != null || !launcherReadable) return 0;
            return launcherWanted ? 1 : 0;
        }

        private static void SetLauncher(int v)
        {
            launcherOwner = LauncherFile.PlacedByModHaacks(gameDir);
            if (launcherOwner != null || !launcherReadable)
            {
                Log("Unity Launcher row: " + (launcherOwner != null ? "\"" + launcherOwner + "\" (switched on in Mod Haacks) decides it; switch that mod off in Mod Haacks to use this row" : "the setting couldn't be read, so it isn't changed"));
                SetChoices(LauncherLabel, LauncherChoices());
                return;
            }
            bool hidden = v == 1;
            if (hidden == launcherWanted) return;
            launcherWanted = hidden;
            SetChoices(LauncherLabel, LauncherChoices());
            TryLauncher("now");
        }

        private static void TryLauncher(string when)
        {
            try
            {
                LauncherFile.Apply(gameDir, launcherWanted);
                launcherWaiting = false;
            }
            catch (Exception e)
            {
                launcherWaiting = true;
                Log("could not change the Unity Launcher " + when + " (" + e.Message + "); will try again when the game closes");
            }
        }

        public static void OnQuit()
        {
            // Quitting with the Keep pop-up open: the display Unity saves must be the one the player last kept.
            KeepPopup.CloseAsRevert("game closing");
            if (launcherWaiting) TryLauncher("at exit");
        }
    }
}
