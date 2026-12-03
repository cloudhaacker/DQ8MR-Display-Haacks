using System;
using System.Runtime.InteropServices;
using System.Text;

namespace DisplayHaacks
{
    // The game's own window, through Windows itself (Unity 2017 doesn't expose it).
    //
    // Why (John's test of 0.2.0, 2026-12-03): after Screen.SetResolution(1600, 900, windowed) the window stayed the
    // size of the screen with the game drawn small in its bottom-left corner. That is what Unity does when Windows
    // won't resize the window, most often because the window is maximized. So before every display change the window
    // is un-maximized, and after a windowed change its inner size is checked and, if Windows kept it wrong, set to
    // the chosen size and centred on its monitor. Every step logs what Windows reports (style, maximized, sizes, DPI)
    // so a remaining problem (such as the black screen going back to fullscreen) can be pinned down from the log.
    internal static class GameWindow
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; }

        private delegate bool EnumProc(IntPtr hwnd, IntPtr lParam);

        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc proc, IntPtr lParam);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, StringBuilder name, int max);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hwnd, int cmd);
        [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hwnd, out RECT r);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out RECT r);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong(IntPtr hwnd, int index);
        [DllImport("user32.dll")] private static extern bool AdjustWindowRectEx(ref RECT r, int style, bool menu, int exStyle);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
        [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
        [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr hwnd);

        private const int GWL_STYLE = -16, GWL_EXSTYLE = -20, SW_RESTORE = 9;
        private const int WS_MAXIMIZE = 0x01000000, WS_CAPTION = 0x00C00000, WS_POPUP = unchecked((int)0x80000000);
        private const uint SWP_NOZORDER = 0x0004, SWP_NOACTIVATE = 0x0010, MONITOR_DEFAULTTONEAREST = 2;

        private static IntPtr hwnd;

        private static IntPtr Find()
        {
            if (hwnd != IntPtr.Zero) return hwnd;
            uint me = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
            IntPtr found = IntPtr.Zero;
            EnumWindows(delegate (IntPtr h, IntPtr l)
            {
                uint pid;
                GetWindowThreadProcessId(h, out pid);
                if (pid != me || !IsWindowVisible(h)) return true;
                var cls = new StringBuilder(64);
                GetClassName(h, cls, cls.Capacity);
                if (cls.ToString() != "UnityWndClass") return true;
                found = h;
                return false;
            }, IntPtr.Zero);
            hwnd = found;
            return hwnd;
        }

        // One line for the log: what Windows says about the game window right now.
        public static string Describe()
        {
            try
            {
                IntPtr h = Find();
                if (h == IntPtr.Zero) return "window not found";
                RECT c, w;
                GetClientRect(h, out c);
                GetWindowRect(h, out w);
                int style = GetWindowLong(h, GWL_STYLE);
                string dpi = "?";
                try { dpi = GetDpiForWindow(h).ToString(); } catch (Exception) { }
                MONITORINFO mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
                GetMonitorInfo(MonitorFromWindow(h, MONITOR_DEFAULTTONEAREST), ref mi);
                return "window inner " + (c.Right - c.Left) + "x" + (c.Bottom - c.Top)
                    + ", outer " + (w.Right - w.Left) + "x" + (w.Bottom - w.Top) + " at " + w.Left + "," + w.Top
                    + (IsZoomed(h) ? ", MAXIMIZED" : "")
                    + ((style & WS_POPUP) != 0 ? ", borderless" : (style & WS_CAPTION) == WS_CAPTION ? ", title bar" : "")
                    + ", style 0x" + style.ToString("X8") + ", DPI " + dpi
                    + ", monitor " + (mi.rcMonitor.Right - mi.rcMonitor.Left) + "x" + (mi.rcMonitor.Bottom - mi.rcMonitor.Top)
                    + " (work area " + (mi.rcWork.Right - mi.rcWork.Left) + "x" + (mi.rcWork.Bottom - mi.rcWork.Top) + ")";
            }
            catch (Exception e)
            {
                return "window state unknown (" + e.Message + ")";
            }
        }

        // The size of the monitor the game window is on, in real pixels (the game is DPI-aware: John's log shows
        // 2560x1440 at DPI 144). False if Windows doesn't say.
        public static bool MonitorSize(out int w, out int h)
        {
            w = h = 0;
            IntPtr win = Find();
            if (win == IntPtr.Zero) return false;
            MONITORINFO mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
            if (!GetMonitorInfo(MonitorFromWindow(win, MONITOR_DEFAULTTONEAREST), ref mi)) return false;
            w = mi.rcMonitor.Right - mi.rcMonitor.Left;
            h = mi.rcMonitor.Bottom - mi.rcMonitor.Top;
            return w > 0 && h > 0;
        }

        // A maximized window ignores size changes; restore it first. Returns true if it was maximized.
        public static bool Unmaximize()
        {
            IntPtr h = Find();
            if (h == IntPtr.Zero || !IsZoomed(h)) return false;
            ShowWindow(h, SW_RESTORE);
            return true;
        }

        public static bool InnerIs(int w, int h)
        {
            IntPtr win = Find();
            if (win == IntPtr.Zero) return true;
            RECT c;
            GetClientRect(win, out c);
            return c.Right - c.Left == w && c.Bottom - c.Top == h;
        }

        // Sizes a windowed game window so its inside is w x h, centred in its monitor's work area (title bar kept on
        // screen when the window is taller than the work area).
        public static void FitWindowed(int w, int h)
        {
            IntPtr win = Find();
            if (win == IntPtr.Zero) return;
            if (IsZoomed(win)) ShowWindow(win, SW_RESTORE);
            int style = GetWindowLong(win, GWL_STYLE) & ~WS_MAXIMIZE;
            int ex = GetWindowLong(win, GWL_EXSTYLE);
            RECT r = new RECT { Left = 0, Top = 0, Right = w, Bottom = h };
            AdjustWindowRectEx(ref r, style, false, ex);
            int ow = r.Right - r.Left, oh = r.Bottom - r.Top;
            MONITORINFO mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
            GetMonitorInfo(MonitorFromWindow(win, MONITOR_DEFAULTTONEAREST), ref mi);
            int x = mi.rcWork.Left + Math.Max(0, ((mi.rcWork.Right - mi.rcWork.Left) - ow) / 2);
            int y = mi.rcWork.Top + Math.Max(0, ((mi.rcWork.Bottom - mi.rcWork.Top) - oh) / 2);
            SetWindowPos(win, IntPtr.Zero, x, y, ow, oh, SWP_NOZORDER | SWP_NOACTIVATE);
        }
    }
}
