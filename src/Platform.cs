using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace DisplayHaacks
{
    // Everything Display Haacks asks Unity about the screen, in one place. Each piece is a swappable delegate so the
    // offline tests (which run without Unity's engine) can stand in for the real screen.
    internal static class Platform
    {
        public struct Size
        {
            public int W, H;
            public Size(int w, int h) { W = w; H = h; }
            public override string ToString() { return W + " x " + H; }
        }

        // Window or render size now.
        public static Func<Size> Current = delegate { return new Size(Screen.width, Screen.height); };
        public static Func<bool> Fullscreen = delegate { return Screen.fullScreen; };
        // Sizes the monitor offers (Unity lists each size once per refresh rate) plus the desktop size.
        public static Func<List<Size>> Offered = delegate
        {
            var list = new List<Size>();
            foreach (Resolution r in Screen.resolutions) list.Add(new Size(r.width, r.height));
            Resolution desk = Screen.currentResolution;
            list.Add(new Size(desk.width, desk.height));
            return list;
        };
        // The screen's own size (fullscreen always uses it). From Windows' monitor info; else the largest size offered.
        public static Func<Size> ScreenSize = delegate
        {
            int w, h;
            if (GameWindow.MonitorSize(out w, out h)) return new Size(w, h);
            Size best = Current();
            foreach (Size s in Offered()) if ((long)s.W * s.H > (long)best.W * best.H) best = s;
            return best;
        };
        public static Action<int, int, bool> SetResolution = delegate (int w, int h, bool full) { Screen.SetResolution(w, h, full); };
        public static Func<int> MonitorCount = delegate { return Display.displays.Length; };
        public static Func<string, int, int> GetPref = delegate (string k, int d) { return PlayerPrefs.GetInt(k, d); };
        public static Action<string, int> SetPref = delegate (string k, int v) { PlayerPrefs.SetInt(k, v); PlayerPrefs.Save(); };
        public static Func<float> Now = delegate { return Time.unscaledTime; };
        // The game window as Windows sees it (GameWindow.cs); the tests stand in for these too.
        public static Func<string> WindowInfo = delegate { return GameWindow.Describe(); };
        public static Func<bool> Unmaximize = delegate { return GameWindow.Unmaximize(); };
        public static Func<int, int, bool> InnerIs = delegate (int w, int h) { return GameWindow.InnerIs(w, h); };
        public static Action<int, int> FitWindowed = delegate (int w, int h) { GameWindow.FitWindowed(w, h); };

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi)]
        private static extern IntPtr GetModuleHandle(string name);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi)]
        private static extern IntPtr GetProcAddress(IntPtr module, string name);

        private static int wine = -1;

        // Wine's ntdll has wine_get_version; Windows' does not (same check as Mod Haacks' Restarter).
        public static bool UnderWine()
        {
            if (wine < 0)
            {
                try
                {
                    IntPtr ntdll = GetModuleHandle("ntdll.dll");
                    wine = ntdll != IntPtr.Zero && GetProcAddress(ntdll, "wine_get_version") != IntPtr.Zero ? 1 : 0;
                }
                catch (Exception)
                {
                    wine = 0;
                }
            }
            return wine == 1;
        }
    }
}
