// Offline checks of the Unity Launcher setting against real files.
// Usage: mono LauncherTests.exe ORIGINAL_GLOBALGAMEMANAGERS [TIMS_GLOBALGAMEMANAGERS]
using System;
using System.IO;
using DisplayHaacks.Engine;

class LauncherTests
{
    static int failed;

    static void Check(bool ok, string what)
    {
        Console.WriteLine((ok ? "pass " : "FAIL ") + what);
        if (!ok) failed++;
    }

    static int Diff(byte[] a, byte[] b)
    {
        if (a.Length != b.Length) return -1;
        int n = 0;
        for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) n++;
        return n;
    }

    static int Main(string[] args)
    {
        byte[] orig = File.ReadAllBytes(args[0]);
        LauncherSetting s = LauncherSetting.Read(orig);
        Console.WriteLine("Unity " + s.UnityVersion + ", dialog at " + s.DialogOffset + " = " + s.Dialog + ", resizable at " + s.ResizableOffset + " = " + s.Resizable);
        Check(s.Dialog == 1 && !s.Resizable && !s.LauncherHidden, "original game file: launcher shown, window not resizable");

        byte[] hidden = LauncherSetting.With(orig, true);
        LauncherSetting h = LauncherSetting.Read(hidden);
        Check(h.Dialog == 2 && h.Resizable && h.LauncherHidden, "hidden: dialog 2, resizable on");
        Check(Diff(orig, hidden) == 2, "hiding changes exactly 2 bytes (" + Diff(orig, hidden) + ")");
        byte[] back = LauncherSetting.With(hidden, false);
        Check(Diff(orig, back) == 0, "showing it again gives back the original byte for byte");
        Check(Diff(hidden, LauncherSetting.With(hidden, true)) == 0, "hiding twice changes nothing more");

        if (args.Length > 1)
        {
            byte[] tim = File.ReadAllBytes(args[1]);
            LauncherSetting t = LauncherSetting.Read(tim);
            Console.WriteLine("TimsRetroSessions' file: dialog " + t.Dialog + ", resizable " + t.Resizable + ", " + tim.Length + " bytes");
            Check(t.Dialog == h.Dialog && t.Resizable == h.Resizable, "our hidden values match TimsRetroSessions' values");
            Check(Diff(orig, tim) != 2, "his file differs from this game's file beyond those 2 values (other content from another port build)");
        }

        // Damaged or foreign files must be refused, not patched.
        byte[] cut = new byte[orig.Length / 2];
        Array.Copy(orig, cut, cut.Length);
        bool refused = false;
        try { LauncherSetting.Read(cut); } catch (Exception e) { refused = true; Console.WriteLine("    cut file refused: " + e.Message); }
        Check(refused, "a cut-off file is refused");
        refused = false;
        try { LauncherSetting.Read(new byte[4096]); } catch (Exception e) { refused = true; Console.WriteLine("    zero file refused: " + e.Message); }
        Check(refused, "an empty file is refused");

        Console.WriteLine(failed == 0 ? "all passed" : failed + " failed");
        return failed == 0 ? 0 : 1;
    }
}
