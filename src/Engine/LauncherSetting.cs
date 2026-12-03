using System;
using System.IO;

namespace DisplayHaacks.Engine
{
    // Reads and changes the two Unity settings that decide whether the "Unity Launcher" (the resolution dialog that
    // opens before the game) appears: PlayerSettings.displayResolutionDialog and PlayerSettings.resizableWindow, kept in
    // DQ8MR_Data/globalgamemanagers.
    //
    // Credit: TimsRetroSessions worked out which settings to change for his "Disable Unity Launcher" mod. His mod ships a
    // whole replacement globalgamemanagers. This class changes only those two values in the player's own copy, so the
    // rest of the file (which the Masterpiece Reborn port updates, for example its shader list) stays as the port made it.
    //
    // displayResolutionDialog: 0 = never shown, 1 = shown (the game's default), 2 = hidden unless a key is held at start
    // (TimsRetroSessions' choice, kept here). resizableWindow: whether a window can be resized by dragging its edges.
    //
    // Pure .NET, no Unity, so the offline tests can run it against real files.
    public class LauncherSetting
    {
        public const int Shown = 1;
        public const int HiddenByDefault = 2;

        public int DialogOffset { get; private set; }     // absolute file offset of displayResolutionDialog (int32)
        public int ResizableOffset { get; private set; }  // absolute file offset of resizableWindow (bool)
        public int Dialog { get; private set; }
        public bool Resizable { get; private set; }
        public string UnityVersion { get; private set; }

        // Finds the two values. Throws with a plain reason if the file isn't laid out the way Unity 2017.4 writes it;
        // callers then leave the file alone.
        public static LauncherSetting Read(byte[] file)
        {
            var s = new LauncherSetting();
            int start, size;
            s.UnityVersion = FindPlayerSettings(file, out start, out size);
            int dialogAt = FindDialog(file, start, size);
            s.DialogOffset = dialogAt;
            s.ResizableOffset = ResizableFrom(file, dialogAt, start + size);
            s.Dialog = I32(file, s.DialogOffset);
            s.Resizable = file[s.ResizableOffset] == 1;
            return s;
        }

        // A copy of the file with the launcher shown (the game's own values) or hidden (TimsRetroSessions' values).
        public static byte[] With(byte[] file, bool hidden)
        {
            LauncherSetting s = Read(file);
            byte[] copy = (byte[])file.Clone();
            int dialog = hidden ? HiddenByDefault : Shown;
            copy[s.DialogOffset] = (byte)dialog;
            copy[s.DialogOffset + 1] = 0;
            copy[s.DialogOffset + 2] = 0;
            copy[s.DialogOffset + 3] = 0;
            copy[s.ResizableOffset] = (byte)(hidden ? 1 : 0);
            return copy;
        }

        public bool LauncherHidden { get { return Dialog != Shown; } }

        // ---- SerializedFile (format 17, Unity 2017.x): header, type list, object table ----

        private static string FindPlayerSettings(byte[] f, out int start, out int size)
        {
            if (f.Length < 64) throw new Exception("file too small");
            uint metadataSize = BE32(f, 0), fileSize = BE32(f, 4), version = BE32(f, 8), dataOffset = BE32(f, 12);
            if (version != 17) throw new Exception("serialized file version " + version + " (expected 17, Unity 2017)");
            if (fileSize != f.Length) throw new Exception("header says " + fileSize + " bytes, file has " + f.Length);
            if (f[16] != 0) throw new Exception("big-endian data (expected little-endian)");
            if (dataOffset >= f.Length || metadataSize == 0) throw new Exception("bad header");
            int p = 20;
            int z = Array.IndexOf(f, (byte)0, p);
            if (z < 0 || z - p > 32) throw new Exception("no Unity version string");
            string unity = System.Text.Encoding.ASCII.GetString(f, p, z - p);
            if (!unity.StartsWith("2017.")) throw new Exception("Unity " + unity + " (expected 2017.x)");
            p = z + 1;
            p += 4; // target platform
            bool typeTree = f[p++] != 0;
            if (typeTree) throw new Exception("file has type trees (not what a game build writes)");
            int typeCount = I32(f, p); p += 4;
            if (typeCount <= 0 || typeCount > 10000) throw new Exception("bad type count " + typeCount);
            int[] classIds = new int[typeCount];
            for (int i = 0; i < typeCount; i++)
            {
                int classId = I32(f, p); p += 4;
                p += 1;               // isStrippedType
                p += 2;               // scriptTypeIndex
                if (classId == 114) p += 16; // script id
                p += 16;              // old type hash
                classIds[i] = classId;
            }
            int objectCount = I32(f, p); p += 4;
            if (objectCount <= 0 || objectCount > 1000000) throw new Exception("bad object count " + objectCount);
            p = (p + 3) & ~3;
            int found = 0;
            start = size = 0;
            for (int i = 0; i < objectCount; i++)
            {
                if (p + 20 > f.Length) throw new Exception("object table runs past the end");
                p += 8; // path id
                uint byteStart = LE32(f, p); p += 4;
                uint byteSize = LE32(f, p); p += 4;
                int typeIndex = I32(f, p); p += 4;
                if (typeIndex < 0 || typeIndex >= typeCount) throw new Exception("bad type index " + typeIndex);
                if (classIds[typeIndex] != 129) continue; // 129 = PlayerSettings
                long s = (long)dataOffset + byteStart;
                if (s + byteSize > f.Length) throw new Exception("PlayerSettings runs past the end");
                start = (int)s; size = (int)byteSize; found++;
            }
            if (found != 1) throw new Exception(found + " PlayerSettings objects (expected 1)");
            return unity;
        }

        // In Unity 2017.4 the fields just before displayResolutionDialog are:
        //   defaultScreenWidth, defaultScreenHeight, defaultScreenWidthWeb, defaultScreenHeightWeb (ints),
        //   m_StereoRenderingPath, m_ActiveColorSpace (ints), m_MTRendering, mobileMTRenderingBaked (bytes, padded)
        //   m_StackTraceTypes (count, then that many ints, each 0-4)
        //   iosShowActivityIndicatorOnLoading, androidShowActivityIndicatorOnLoading, tizenShowActivityIndicatorOnLoading (ints, -1 to 4)
        //   iosAppInBackgroundBehavior (int, -1 to 3)
        //   displayResolutionDialog (int, 0-2)
        // and after it come 9 one-byte switches. The layout must match at exactly one place, or nothing is changed.
        private static int FindDialog(byte[] f, int start, int size)
        {
            int end = start + size, hit = -1, hits = 0;
            for (int p = start; p + 4 <= end; p += 4)
            {
                int n = I32(f, p);
                if (n < 1 || n > 16) continue;
                int q = p + 4;
                if (q + n * 4 + 20 + 9 > end) continue;
                bool ok = true;
                for (int i = 0; i < n && ok; i++) ok = InRange(I32(f, q + i * 4), 0, 4);
                q += n * 4;
                for (int i = 0; i < 3 && ok; i++) ok = InRange(I32(f, q + i * 4), -1, 4);
                q += 12;
                ok = ok && InRange(I32(f, q), -1, 3);
                q += 4;
                ok = ok && InRange(I32(f, q), 0, 2);
                for (int i = 0; i < 9 && ok; i++) ok = f[q + 4 + i] <= 1;
                // Before the count: the four default window sizes, m_StereoRenderingPath, m_ActiveColorSpace,
                // then m_MTRendering and mobileMTRenderingBaked (one byte each) and two bytes of padding.
                int b = p - 28;
                ok = ok && b >= start;
                for (int i = 0; i < 4 && ok; i++) ok = InRange(I32(f, b + i * 4), 64, 16384);
                ok = ok && InRange(I32(f, b + 16), 0, 3) && InRange(I32(f, b + 20), 0, 1);
                ok = ok && f[b + 24] <= 1 && f[b + 25] <= 1 && f[b + 26] == 0 && f[b + 27] == 0;
                if (ok)
                {
                    try { ResizableFrom(f, q, end); } catch (Exception) { ok = false; }
                }
                if (ok) { hit = q; hits++; }
            }
            if (hits != 1) throw new Exception("found the launcher setting " + hits + " times (expected once)");
            return hit;
        }

        // After displayResolutionDialog: 9 switches, padding, androidBlitType (int), 8 switches, padding,
        // deferSystemGesturesMode (int), then hideHomeButton, submitAnalytics, usePlayerLog, bakeCollisionMeshes,
        // forceSingleInstance, resizableWindow.
        private static int ResizableFrom(byte[] f, int dialogAt, int end)
        {
            int p = dialogAt + 4 + 9;
            p = Align(f, p);
            if (!InRange(I32(f, p), 0, 3)) throw new Exception("androidBlitType out of range");
            p += 4;
            for (int i = 0; i < 8; i++, p++) if (f[p] > 1) throw new Exception("switch out of range after androidBlitType");
            p = Align(f, p);
            if (!InRange(I32(f, p), 0, 15)) throw new Exception("deferSystemGesturesMode out of range");
            p += 4;
            for (int i = 0; i < 6; i++) if (f[p + i] > 1) throw new Exception("switch out of range near resizableWindow");
            int at = p + 5;
            if (at >= end) throw new Exception("resizableWindow past the end of PlayerSettings");
            return at;
        }

        // Unity pads to 4 bytes with zeros; non-zero padding means the layout isn't what we expect.
        private static int Align(byte[] f, int p)
        {
            while ((p & 3) != 0)
            {
                if (f[p] != 0) throw new Exception("unexpected byte where Unity pads");
                p++;
            }
            return p;
        }

        private static bool InRange(int v, int lo, int hi) { return v >= lo && v <= hi; }
        private static int I32(byte[] f, int p) { return f[p] | (f[p + 1] << 8) | (f[p + 2] << 16) | (f[p + 3] << 24); }
        private static uint LE32(byte[] f, int p) { return (uint)I32(f, p); }
        private static uint BE32(byte[] f, int p) { return (uint)((f[p] << 24) | (f[p + 1] << 16) | (f[p + 2] << 8) | f[p + 3]); }
    }
}
