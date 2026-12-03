using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using MelonLoader;
using DisplayHaacks.Engine;

namespace DisplayHaacks
{
    // The rows Display Haacks adds to the game's Settings > Video page, above VSync:
    //   Display mode    Fullscreen / Windowed                  applies about a second after the last press
    //   Resolution      the sizes the monitor offers           applies about a second after the last press
    //   Monitor         1, 2, ... (only with 2+ monitors)      applies next start
    //   Unity Launcher  Shown / Hidden                         applies next start
    //
    // How: the Masterpiece Reborn toolkit keeps a list of option rows (ModOptions.All; its own VSync, Anti-aliasing,
    // Run in background... rows are in it). Each row has a label, its choices, and Get/Set. Display Haacks adds its rows
    // to that same list, so they look, move and click exactly like the game's own. The toolkit picks a row's page from
    // its label (SettingsScreen.VideoOrder); a small Harmony postfix there says "Video page, first group" for our labels.
    //
    // Why the delay on Display mode and Resolution: every change resizes the window, so scrolling through ten sizes
    // would resize ten times. Waiting until the player stops pressing applies only the one they stop on.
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
        public const float ApplyDelay = 0.8f;
        private const int VideoPage = 1; // SettingsScreen.Page.Video
        private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        internal static Action<string> Log = delegate (string s) { MelonLogger.Msg(s); }; // swapped by offline tests

        private static readonly List<string> labels = new List<string>();
        private static FieldInfo choicesField, labelField;
        private static IList optionList;
        private static string gameDir;

        // Display mode and resolution
        private static List<Platform.Size> sizes = new List<Platform.Size>();
        private static int pendingSize = -1, pendingMode = -1;
        private static float applyAt = -1, settleUntil = -1;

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
            MethodInfo videoOrder = settings.GetMethod("VideoOrder", All, null, new[] { typeof(string) }, null);
            MethodInfo setPage = null;
            foreach (MethodInfo m in settings.GetMethods(All)) if (m.Name == "SetPage" && m.DeclaringType == settings) setPage = m;
            if (add == null || allField == null || choicesField == null || labelField == null || videoOrder == null || setPage == null)
                throw new Exception("the toolkit's option rows changed shape");
            optionList = (IList)allField.GetValue(null);

            harmony.Patch(videoOrder, null, new HarmonyLib.HarmonyMethod(typeof(VideoRows).GetMethod("AfterVideoOrder", All)));
            harmony.Patch(setPage, null, new HarmonyLib.HarmonyMethod(typeof(VideoRows).GetMethod("AfterSetPage", All)));

            if (displayRows)
            {
                RefreshSizes();
                Add(add, ModeLabel, new[] { "Fullscreen", "Windowed" }, GetMode, SetMode, 1);
                Add(add, ResolutionLabel, SizeChoices(), GetSize, SetSize, 2);
                Log("display now " + Platform.Current() + (Platform.Fullscreen() ? " fullscreen" : " windowed") + ", monitor offers " + SizeChoicesText());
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
            if (launcherOwner != null) Log("Mod Haacks has placed \"" + launcherOwner + "\" at DQ8MR_Data/globalgamemanagers, so that mod decides the Unity Launcher; the row shows it and doesn't change the file");
            Add(add, LauncherLabel, LauncherChoices(), GetLauncher, SetLauncher, 4);
            Log("added " + string.Join(", ", labels.ToArray()) + " to Settings > Video");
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

        // Toolkit: VideoOrder(label) >= 0 puts a row on the Video page; 0 is the first group (with VSync). Our Order
        // numbers (1-4) are below VSync's (45), so our rows come first.
        private static void AfterVideoOrder(object[] __args, ref int __result)
        {
            string label = __args[0] as string;
            if (label != null && labels.Contains(label)) __result = 0;
        }

        // The Video page is being built: re-read the sizes in case the window was dragged or the monitor changed.
        private static void AfterSetPage(object[] __args)
        {
            try
            {
                if (Convert.ToInt32(__args[0]) != VideoPage || !labels.Contains(ResolutionLabel)) return;
                if (pendingSize < 0) RefreshSizes();
                SetChoices(ResolutionLabel, SizeChoices());
            }
            catch (Exception e)
            {
                MelonLogger.Warning("could not refresh the resolution list: " + e.Message);
            }
        }

        // ---- Display mode and Resolution ----

        private static void RefreshSizes()
        {
            var list = new List<Platform.Size>();
            Platform.Size now = Platform.Current();
            List<Platform.Size> offered;
            try { offered = Platform.Offered(); } catch (Exception) { offered = new List<Platform.Size>(); }
            offered.Add(now);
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

        private static string[] SizeChoices()
        {
            var c = new string[sizes.Count];
            for (int i = 0; i < sizes.Count; i++) c[i] = sizes[i].ToString();
            return c.Length > 0 ? c : new[] { "?" };
        }

        private static string SizeChoicesText() { return string.Join(", ", SizeChoices()); }

        private static int GetMode()
        {
            if (pendingMode >= 0) return pendingMode;
            return Platform.Fullscreen() ? 0 : 1;
        }

        private static void SetMode(int v)
        {
            pendingMode = v;
            applyAt = Platform.Now() + ApplyDelay;
        }

        private static int GetSize()
        {
            if (pendingSize >= 0 && pendingSize < sizes.Count) return pendingSize;
            Platform.Size now = Platform.Current();
            for (int i = 0; i < sizes.Count; i++) if (sizes[i].W == now.W && sizes[i].H == now.H) return i;
            return 0;
        }

        private static void SetSize(int v)
        {
            pendingSize = v;
            applyAt = Platform.Now() + ApplyDelay;
        }

        // Called every frame by the mod.
        public static void Tick()
        {
            float now = applyAt > 0 || settleUntil > 0 ? Platform.Now() : 0;
            if (applyAt > 0 && now >= applyAt)
            {
                applyAt = -1;
                Platform.Size size = pendingSize >= 0 && pendingSize < sizes.Count ? sizes[pendingSize] : Platform.Current();
                bool full = pendingMode >= 0 ? pendingMode == 0 : Platform.Fullscreen();
                Log("display: " + Platform.Current() + (Platform.Fullscreen() ? " fullscreen" : " windowed") + " -> " + size + (full ? " fullscreen" : " windowed"));
                try
                {
                    Platform.SetResolution(size.W, size.H, full);
                }
                catch (Exception e)
                {
                    MelonLogger.Warning("Unity refused the display change: " + e.Message);
                }
                // Unity changes the window during the next frames; keep showing the choice until it has.
                settleUntil = now + 2f;
            }
            if (settleUntil > 0 && applyAt < 0)
            {
                bool done = true;
                if (pendingSize >= 0 && pendingSize < sizes.Count)
                {
                    Platform.Size cur = Platform.Current();
                    done = cur.W == sizes[pendingSize].W && cur.H == sizes[pendingSize].H;
                }
                if (pendingMode >= 0) done = done && Platform.Fullscreen() == (pendingMode == 0);
                if (done || now > settleUntil)
                {
                    if (!done) Log("display is now " + Platform.Current() + (Platform.Fullscreen() ? " fullscreen" : " windowed") + " (not exactly what was asked; Unity or Windows picked the nearest)");
                    else Log("display is now " + Platform.Current() + (Platform.Fullscreen() ? " fullscreen" : " windowed"));
                    pendingSize = pendingMode = -1;
                    settleUntil = -1;
                    RefreshSizes();
                    SetChoices(ResolutionLabel, SizeChoices());
                }
            }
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
            if (launcherOwner != null || !launcherReadable)
            {
                Log("Unity Launcher row: " + (launcherOwner != null ? "\"" + launcherOwner + "\" (placed by Mod Haacks) decides it; switch that mod off in Mod Haacks to use this row" : "the setting couldn't be read, so it isn't changed"));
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
            if (launcherWaiting) TryLauncher("at exit");
        }
    }
}
