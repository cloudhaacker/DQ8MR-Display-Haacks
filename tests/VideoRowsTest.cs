// Offline check of the Video page rows against the game's real Assembly-CSharp, with a stand-in screen.
// Usage: mono VideoRowsTest.exe MANAGED_DIR MELONLOADER_DIR out/DisplayHaacks-verX.dll ORIGINAL_GLOBALGAMEMANAGERS
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;

class VideoRowsTest
{
    const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    static int failed;
    static float clock;
    static string lastSet = "";

    static void Check(bool ok, string what)
    {
        Console.WriteLine((ok ? "pass " : "FAIL ") + what);
        if (!ok) failed++;
    }

    static int Main(string[] a)
    {
        string managed = a[0], melon = a[1];
        AppDomain.CurrentDomain.AssemblyResolve += (snd, e) =>
        {
            string n = new AssemblyName(e.Name).Name + ".dll";
            foreach (var d in new[] { managed, melon, Path.GetDirectoryName(a[2]) })
            {
                var p = Path.Combine(d, n);
                if (File.Exists(p)) return Assembly.LoadFrom(p);
            }
            return null;
        };
        var game = Assembly.LoadFrom(Path.Combine(managed, "Assembly-CSharp.dll"));
        var mod = Assembly.LoadFrom(a[2]);

        // A game folder holding a copy of the real globalgamemanagers.
        string dir = Path.Combine(Path.GetTempPath(), "dh-game-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(dir, "DQ8MR_Data"));
        string ggm = Path.Combine(Path.Combine(dir, "DQ8MR_Data"), "globalgamemanagers");
        File.Copy(a[3], ggm);

        // Stand-in screen: 1280x720 windowed, a monitor offering three sizes (with a repeat), two monitors.
        var plat = mod.GetType("DisplayHaacks.Platform");
        var sizeT = plat.GetNestedType("Size", All);
        Func<int, int, object> size = (w, h) => Activator.CreateInstance(sizeT, w, h);
        object current = size(1280, 720);
        bool full = false;
        var prefs = new Dictionary<string, int>();
        Set(plat, "Current", Make(plat, "Current", () => current));
        Set(plat, "Fullscreen", (Func<bool>)(() => full));
        Set(plat, "Offered", Make(plat, "Offered", () =>
        {
            var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(sizeT));
            list.Add(size(1920, 1080)); list.Add(size(1280, 720)); list.Add(size(1920, 1080)); list.Add(size(2560, 1440));
            return list;
        }));
        Set(plat, "SetResolution", (Action<int, int, bool>)((w, h, f) => { lastSet = w + "x" + h + (f ? " full" : " window"); current = size(w, h); full = f; }));
        Set(plat, "MonitorCount", (Func<int>)(() => 2));
        Set(plat, "GetPref", (Func<string, int, int>)((k, d) => prefs.ContainsKey(k) ? prefs[k] : d));
        Set(plat, "SetPref", (Action<string, int>)((k, v) => prefs[k] = v));
        Set(plat, "Now", (Func<float>)(() => clock));

        var rows = mod.GetType("DisplayHaacks.VideoRows");
        rows.GetField("Log", All).SetValue(null, (Action<string>)(msg => Console.WriteLine("    | " + msg)));
        var harmonyAsm = Assembly.LoadFrom(Path.Combine(melon, "0Harmony.dll"));
        var harmony = Activator.CreateInstance(harmonyAsm.GetType("HarmonyLib.Harmony"), "test");
        Invoke(rows.GetMethod("Install", All), null, harmony, dir, true);

        var settings = game.GetType("DQ8MR.Mods.Toolkit.SettingsScreen");
        var videoOrder = settings.GetMethod("VideoOrder", All);
        var optionPage = settings.GetMethod("OptionPage", All);
        Check((int)videoOrder.Invoke(null, new object[] { "Resolution" }) == 0, "VideoOrder(\"Resolution\") = 0 (first group of the Video page)");
        Check(Convert.ToInt32(optionPage.Invoke(null, new object[] { "Unity Launcher" })) == 1, "OptionPage(\"Unity Launcher\") = Video");
        Check((int)videoOrder.Invoke(null, new object[] { "Something else" }) == -1, "other labels untouched (-1)");

        // Build the Video page the way the game does. Clicks.Take reads Unity's frame counter, which needs the engine,
        // so for this test only it is skipped.
        var hmT = harmonyAsm.GetType("HarmonyLib.HarmonyMethod");
        MethodInfo patch = null;
        foreach (var m in harmonyAsm.GetType("HarmonyLib.Harmony").GetMethods())
            if (m.Name == "Patch" && m.GetParameters().Length == 6 && m.GetParameters()[1].ParameterType == hmT) patch = m;
        patch.Invoke(harmony, new object[] {
            game.GetType("DQ8MR.Mods.Toolkit.Clicks").GetMethod("Take", All),
            Activator.CreateInstance(hmT, typeof(VideoRowsTest).GetMethod("SkipOriginal")), null, null, null, null });
        object s = FormatterServices.GetUninitializedObject(settings);
        var entryT = game.GetType("DQ8MR.Mods.Toolkit.SettingsScreen+Entry");
        settings.GetField("_rows", All).SetValue(s, Activator.CreateInstance(typeof(List<>).MakeGenericType(entryT)));
        settings.GetField("_input", All).SetValue(s, FormatterServices.GetUninitializedObject(game.GetType("DQ8MR.Mods.Toolkit.NavInput")));
        settings.GetField("_clicks", All).SetValue(s, FormatterServices.GetUninitializedObject(game.GetType("DQ8MR.Mods.Toolkit.Clicks")));
        var pageT = game.GetType("DQ8MR.Mods.Toolkit.SettingsScreen+Page");
        Invoke(settings.GetMethod("SetPage", All), s, Enum.ToObject(pageT, 1));
        IList list2 = (IList)settings.GetField("_rows", All).GetValue(s);
        var optAll = (IList)game.GetType("DQ8MR.Mods.Toolkit.ModOptions").GetField("All", All).GetValue(null);
        var optT = game.GetType("DQ8MR.Mods.Toolkit.ModOption");
        string page = "";
        var index = new Dictionary<string, int>();
        for (int i = 0; i < list2.Count; i++)
        {
            int row = (int)entryT.GetField("Row", All).GetValue(list2[i]);
            int opt = (int)entryT.GetField("Option", All).GetValue(list2[i]);
            string name = row == -1 ? (string)optT.GetField("Label", All).GetValue(optAll[opt]) : Enum.ToObject(game.GetType("DQ8MR.Mods.Toolkit.SettingsScreen+Row"), row).ToString();
            index[name] = i;
            page += "[" + name + " " + Value(optT, row == -1 ? optAll[opt] : null) + "] ";
        }
        Console.WriteLine("Video page: " + page);
        Check(page.StartsWith("[Framerate ] [Display mode Windowed] [Resolution 1280 x 720] [Monitor 1] [Unity Launcher Shown]"), "Video page: Framerate, then our four rows with today's values");
        Check(page.EndsWith("[Back ] "), "Back stays last");

        // Right on Resolution: shows the next size at once, applies only after the pause.
        var change = settings.GetMethod("Change", All);
        var tick = rows.GetMethod("Tick", All);
        Invoke(change, s, index["Resolution"], 1);
        Invoke(change, s, index["Resolution"], 1);
        Check(Value(optT, Row(optAll, optT, "Resolution")) == "2560 x 1440", "two presses right: row shows 2560 x 1440");
        clock = 0.5f; Invoke(tick, null);
        Check(lastSet == "", "nothing applied while still pressing");
        Invoke(change, s, index["Display mode"], -1);
        clock = 1.0f; Invoke(tick, null);
        Check(lastSet == "", "pause restarts after Display mode press");
        clock = 1.4f; Invoke(tick, null);
        Check(lastSet == "2560x1440 full", "applied once after the pause: " + lastSet);
        clock = 1.5f; Invoke(tick, null);
        Check(Value(optT, Row(optAll, optT, "Display mode")) == "Fullscreen" && Value(optT, Row(optAll, optT, "Resolution")) == "2560 x 1440", "rows show the new display");

        // Monitor 2 for next start.
        Invoke(change, s, index["Monitor"], 1);
        Check(prefs.ContainsKey("UnitySelectMonitor") && prefs["UnitySelectMonitor"] == 1, "Monitor: UnitySelectMonitor saved as 1");
        Check(Value(optT, Row(optAll, optT, "Monitor")) == "2 (next start)", "Monitor row says 2 (next start)");

        // Unity Launcher: hide, file changed in place with a backup; show again restores it byte for byte.
        var lsT = mod.GetType("DisplayHaacks.Engine.LauncherSetting");
        Invoke(change, s, index["Unity Launcher"], 1);
        object st = lsT.GetMethod("Read").Invoke(null, new object[] { File.ReadAllBytes(ggm) });
        Check((int)lsT.GetProperty("Dialog").GetValue(st, null) == 2 && (bool)lsT.GetProperty("Resizable").GetValue(st, null), "Launcher hidden in the game folder's file");
        Check(Value(optT, Row(optAll, optT, "Unity Launcher")) == "Hidden (next start)", "row says Hidden (next start)");
        string backup = Path.Combine(Path.Combine(Path.Combine(dir, "UserData"), "DisplayHaacks"), "globalgamemanagers.before-change");
        Check(File.Exists(backup) && Same(File.ReadAllBytes(backup), File.ReadAllBytes(a[3])), "backup of the file from before the change kept");
        Invoke(change, s, index["Unity Launcher"], 1);
        Check(Same(File.ReadAllBytes(ggm), File.ReadAllBytes(a[3])), "shown again: file identical to the original");
        Check(Value(optT, Row(optAll, optT, "Unity Launcher")) == "Shown", "row says Shown");
        Check(!File.Exists(ggm + ".dhtmp"), "no temporary file left");

        // Mod Haacks owns the file: the engine reports it and refuses to write.
        Directory.CreateDirectory(Path.Combine(dir, "ModHaacks"));
        File.WriteAllText(Path.Combine(Path.Combine(dir, "ModHaacks"), "state.txt"), "want\tDisable Unity Launcher\ton\nplaced\tDisable Unity Launcher\tDQ8MR_Data/globalgamemanagers\tabc\n");
        var lf = mod.GetType("DisplayHaacks.Engine.LauncherFile");
        Check((string)lf.GetMethod("PlacedByModHaacks").Invoke(null, new object[] { dir }) == "Disable Unity Launcher", "sees Mod Haacks' Disable Unity Launcher in state.txt");
        bool refused = false;
        try { lf.GetMethod("Apply").Invoke(null, new object[] { dir, true }); } catch (TargetInvocationException e) { refused = true; Console.WriteLine("    | refused: " + e.InnerException.Message); }
        Check(refused && Same(File.ReadAllBytes(ggm), File.ReadAllBytes(a[3])), "won't change a file Mod Haacks placed");

        Directory.Delete(dir, true);
        Console.WriteLine(failed == 0 ? "all passed" : failed + " failed");
        return failed == 0 ? 0 : 1;
    }

    public static bool SkipOriginal() { return false; }

    static object Row(IList all, Type optT, string label)
    {
        foreach (object o in all) if ((string)optT.GetField("Label", All).GetValue(o) == label) return o;
        return null;
    }

    static string Value(Type optT, object o)
    {
        if (o == null) return "";
        var choices = (string[])optT.GetField("Choices", All).GetValue(o);
        int v = ((Func<int>)optT.GetField("Get", All).GetValue(o))();
        return choices[((v % choices.Length) + choices.Length) % choices.Length];
    }

    static bool Same(byte[] x, byte[] y)
    {
        if (x.Length != y.Length) return false;
        for (int i = 0; i < x.Length; i++) if (x[i] != y[i]) return false;
        return true;
    }

    static object Invoke(MethodInfo m, object target, params object[] args)
    {
        try { return m.Invoke(target, args); }
        catch (TargetInvocationException e) { throw new Exception(m.Name + ": " + e.InnerException, e.InnerException); }
    }

    static void Set(Type t, string field, object value) { t.GetField(field, All).SetValue(null, value); }

    // Func<Platform.Size> and Func<List<Platform.Size>> are built by reflection because Size lives in the mod.
    static Delegate Make(Type plat, string field, Func<object> body)
    {
        Type ft = plat.GetField(field, All).FieldType;
        var holder = new Holder { Body = body };
        var m = typeof(Holder).GetMethod("Call").MakeGenericMethod(ft.GetGenericArguments()[0]);
        return Delegate.CreateDelegate(ft, holder, m);
    }

    class Holder
    {
        public Func<object> Body;
        public T Call<T>() { return (T)Body(); }
    }
}
