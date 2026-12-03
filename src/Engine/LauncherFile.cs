using System;
using System.IO;

namespace DisplayHaacks.Engine
{
    // Changes the Unity Launcher setting in the player's own DQ8MR_Data/globalgamemanagers, safely:
    //  - leaves the file alone if Mod Haacks has placed another mod's copy there (for example TimsRetroSessions'
    //    "Disable Unity Launcher"), so the two never fight over one file;
    //  - keeps a copy of the file as it was just before each change in UserData/DisplayHaacks;
    //  - writes a temporary copy first, checks it, then copies it over the real file and checks that too.
    public static class LauncherFile
    {
        public const string BackupName = "globalgamemanagers.before-change";
        public static Action<string> Log = delegate { };

        public static string FilePath(string gameDir)
        {
            return Path.Combine(Path.Combine(gameDir, "DQ8MR_Data"), "globalgamemanagers");
        }

        public static string BackupDir(string gameDir)
        {
            return Path.Combine(Path.Combine(gameDir, "UserData"), "DisplayHaacks");
        }

        // The Mod Haacks mod that decides DQ8MR_Data/globalgamemanagers, or null. From ModHaacks/state.txt:
        //   "placed <tab> <mod> <tab> <relative path> <tab> <sha256>"  - its copy is in the game folder now;
        //   "want <tab> <mod> <tab> on"                                - switched on, placed at the next exit or start,
        //     counted when that mod's folder (ModHaacks/<mod>/) holds a DQ8MR_Data/globalgamemanagers.
        public static string PlacedByModHaacks(string gameDir)
        {
            string root = Path.Combine(gameDir, "ModHaacks");
            string state = Path.Combine(root, "state.txt");
            if (!File.Exists(state)) return null;
            try
            {
                foreach (string line in File.ReadAllLines(state))
                {
                    string[] p = line.Split('\t');
                    if (p.Length == 4 && p[0] == "placed")
                    {
                        string target = p[2].Replace('\\', '/').Trim('/');
                        if (string.Equals(target, "DQ8MR_Data/globalgamemanagers", StringComparison.OrdinalIgnoreCase)) return p[1];
                    }
                    else if (p.Length == 3 && p[0] == "want" && p[2] == "on" && HasLauncherFile(Path.Combine(root, p[1])))
                    {
                        return p[1];
                    }
                }
            }
            catch (Exception e)
            {
                Log("could not read " + state + ": " + e.Message);
            }
            return null;
        }

        private static bool HasLauncherFile(string modDir)
        {
            if (modDir.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || !Directory.Exists(modDir)) return false;
            foreach (string f in Directory.GetFiles(modDir, "globalgamemanagers", SearchOption.AllDirectories))
            {
                if (string.Equals(Path.GetFileName(Path.GetDirectoryName(f)), "DQ8MR_Data", StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        public static LauncherSetting ReadNow(string gameDir)
        {
            return LauncherSetting.Read(File.ReadAllBytes(FilePath(gameDir)));
        }

        // Returns true once the file holds the wanted setting. Throws if the file is busy or can't be changed safely;
        // nothing is changed in that case.
        public static bool Apply(string gameDir, bool hidden)
        {
            string path = FilePath(gameDir);
            string owner = PlacedByModHaacks(gameDir);
            if (owner != null) throw new Exception("Mod Haacks has placed \"" + owner + "\" at " + path + "; switch that mod off in Mod Haacks first");
            byte[] now = File.ReadAllBytes(path);
            LauncherSetting s = LauncherSetting.Read(now);
            if (s.LauncherHidden == hidden && s.Resizable == hidden)
            {
                Log("Unity Launcher already " + (hidden ? "hidden" : "shown") + " in " + path);
                return true;
            }
            byte[] wanted = LauncherSetting.With(now, hidden);

            string dir = BackupDir(gameDir);
            Directory.CreateDirectory(dir);
            string backup = Path.Combine(dir, BackupName);
            File.WriteAllBytes(backup, now);
            if (!Same(File.ReadAllBytes(backup), now)) throw new Exception("backup check failed: " + backup);
            Log("kept a copy of " + path + " (as it was before this change) at " + backup);

            string tmp = path + ".dhtmp";
            File.WriteAllBytes(tmp, wanted);
            try
            {
                if (!Same(File.ReadAllBytes(tmp), wanted)) throw new Exception("temporary copy check failed: " + tmp);
                File.Copy(tmp, path, true);
            }
            finally
            {
                try { File.Delete(tmp); } catch (Exception) { }
            }
            if (!Same(File.ReadAllBytes(path), wanted)) throw new Exception("after writing, " + path + " doesn't hold what was written; the copy at " + backup + " is the file from before");
            Log("Unity Launcher " + (hidden ? "hidden (displayResolutionDialog 2, resizableWindow on)" : "shown (displayResolutionDialog 1, resizableWindow off)") + " in " + path + "; takes effect next start");
            return true;
        }

        private static bool Same(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }
    }
}
