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

        // The mod Mod Haacks has placed at DQ8MR_Data/globalgamemanagers, or null. Read from ModHaacks/state.txt,
        // whose lines look like "placed <tab> <mod> <tab> <relative path> <tab> <sha256>".
        public static string PlacedByModHaacks(string gameDir)
        {
            string state = Path.Combine(Path.Combine(gameDir, "ModHaacks"), "state.txt");
            if (!File.Exists(state)) return null;
            try
            {
                foreach (string line in File.ReadAllLines(state))
                {
                    string[] p = line.Split('\t');
                    if (p.Length != 4 || p[0] != "placed") continue;
                    string target = p[2].Replace('\\', '/').Trim('/');
                    if (string.Equals(target, "DQ8MR_Data/globalgamemanagers", StringComparison.OrdinalIgnoreCase)) return p[1];
                }
            }
            catch (Exception e)
            {
                Log("could not read " + state + ": " + e.Message);
            }
            return null;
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
