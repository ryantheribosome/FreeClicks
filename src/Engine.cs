using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace FreeClicks
{
    /// <summary>
    /// Posts mouse clicks straight to a window's message queue. Never touches the real cursor,
    /// foreground window or focus. Requires Windows 10 1607+ and a DPI aware caller.
    /// </summary>
    internal static class Engine
    {
        const uint WM_NCHITTEST = 0x84, WM_MOUSEMOVE = 0x200;
        const int HTTRANSPARENT = -1, HTCLIENT = 1;

        /// <summary>
        /// Clicks physical client pixel (x, y) of a top level window. Returns a description of the
        /// window that was posted to; this confirms dispatch, not that the app acted on it.
        /// </summary>
        public static string Click(IntPtr hwnd, int x, int y, string button)
        {
            bool left = string.Equals(button, "left", StringComparison.OrdinalIgnoreCase);
            if (!left && !string.Equals(button, "right", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Button must be left or right.", "button");

            POINT local;
            IntPtr target = Resolve(hwnd, x, y, out local);
            string info = string.Format("{0} click at {1},{2} posted to {3} client {4},{5}",
                left ? "left" : "right", x, y, Describe(target), local.X, local.Y);

            uint down = left ? 0x201u : 0x204u;
            IntPtr pos = Pack(local);
            Post(target, WM_MOUSEMOVE, 0, pos);
            Post(target, down, left ? 1 : 2, pos);
            Post(target, down + 1, 0, pos);
            return info;
        }

        // Validates the request and finds the receiving window without dispatching anything.
        static IntPtr Resolve(IntPtr hwnd, int x, int y, out POINT local)
        {
            if (!IsWindow(hwnd)) throw new ArgumentException("Window does not exist.", "hwnd");
            if (GetAncestor(hwnd, 2) != hwnd) throw new ArgumentException("Not a top level window.", "hwnd");
            if (!IsWindowVisible(hwnd)) throw new InvalidOperationException("Window is not visible.");
            if (IsIconic(hwnd)) throw new InvalidOperationException("Window is minimized.");
            if (!IsWindowEnabled(hwnd)) throw new InvalidOperationException("Window is disabled, possibly by a modal dialog.");

            RECT client;
            Check(GetClientRect(hwnd, out client), "GetClientRect");
            if (x < 0 || y < 0 || x >= client.Right || y >= client.Bottom)
                throw new ArgumentOutOfRangeException("x", string.Format(
                    "Point {0},{1} is outside client area {2}x{3}.", x, y, client.Right, client.Bottom));

            POINT screen = new POINT { X = x, Y = y };
            Check(ClientToScreen(hwnd, ref screen), "ClientToScreen");

            int hit;
            IntPtr target = Find(hwnd, screen, out local, out hit);
            if (target == IntPtr.Zero) throw new InvalidOperationException("Window is click-through at that point.");
            if (!IsWindowEnabled(target)) throw new InvalidOperationException("Target is disabled: " + Describe(target));
            // Scroll bars and captions run modal loops that follow the real cursor, so refuse them.
            if (hit != HTCLIENT) throw new InvalidOperationException(string.Format(
                "Point is not client area (hit test {0}) of {1}", hit, Describe(target)));
            return target;
        }

        // Deepest window at a physical screen point, walking siblings in z-order. Only this window's
        // own tree is examined, so other windows covering it are irrelevant.
        static IntPtr Find(IntPtr hwnd, POINT screen, out POINT local, out int hit)
        {
            local = new POINT();
            hit = HTTRANSPARENT;
            RECT r;
            if (!IsWindowVisible(hwnd) || !GetWindowRect(hwnd, out r) || !r.Contains(screen)) return IntPtr.Zero;
            // WS_EX_LAYERED | WS_EX_TRANSPARENT passes all input through.
            if ((GetWindowLong(hwnd, -20) & 0x80020) == 0x80020) return IntPtr.Zero;

            POINT inner = screen;
            if (GetClientRect(hwnd, out r) && ScreenToClient(hwnd, ref inner) && r.Contains(inner))
                for (IntPtr c = GetWindow(hwnd, 5); c != IntPtr.Zero; c = GetWindow(c, 2))
                {
                    IntPtr found = Find(c, screen, out local, out hit);
                    if (found != IntPtr.Zero) return found;
                }

            // Message coordinates are not DPI translated between processes, so work in the target's space.
            IntPtr old = SetThreadDpiAwarenessContext(GetWindowDpiAwarenessContext(hwnd));
            try
            {
                POINT logical = screen;
                PhysicalToLogicalPointForPerMonitorDPI(hwnd, ref logical);
                if (!InRegion(hwnd, logical)) return IntPtr.Zero;

                IntPtr result;
                if (SendMessageTimeout(hwnd, WM_NCHITTEST, IntPtr.Zero, Pack(logical), 2, 1000, out result) == IntPtr.Zero)
                    throw new Win32Exception(Marshal.GetLastWin32Error(), "Window did not answer hit test: " + Describe(hwnd));
                hit = unchecked((int)result.ToInt64());
                if (hit == HTTRANSPARENT) return IntPtr.Zero;

                local = logical;
                Check(ScreenToClient(hwnd, ref local), "ScreenToClient");
                return hwnd;
            }
            finally { if (old != IntPtr.Zero) SetThreadDpiAwarenessContext(old); }
        }

        static bool InRegion(IntPtr hwnd, POINT p)
        {
            IntPtr rgn = CreateRectRgn(0, 0, 0, 0);
            try
            {
                RECT r;
                // 0 means the window has no region, so its whole rectangle counts.
                return GetWindowRgn(hwnd, rgn) == 0 || !GetWindowRect(hwnd, out r)
                    || PtInRegion(rgn, p.X - r.Left, p.Y - r.Top);
            }
            finally { DeleteObject(rgn); }
        }

        static string Describe(IntPtr hwnd)
        {
            StringBuilder cls = new StringBuilder(256), text = new StringBuilder(128);
            GetClassName(hwnd, cls, cls.Capacity);
            GetWindowText(hwnd, text, text.Capacity);
            return string.Format("0x{0:X} [{1}] \"{2}\"", hwnd.ToInt64(), cls, text);
        }

        static IntPtr Pack(POINT p)
        {
            return new IntPtr(unchecked((p.Y << 16) | (p.X & 0xFFFF)));
        }

        static void Post(IntPtr hwnd, uint msg, int keys, IntPtr pos)
        {
            // Error 5 means the target runs at a higher integrity level, e.g. as administrator.
            Check(PostMessage(hwnd, msg, new IntPtr(keys), pos), "PostMessage 0x" + msg.ToString("X"));
        }

        static void Check(bool ok, string api)
        {
            if (ok) return;
            int error = Marshal.GetLastWin32Error();
            throw new Win32Exception(error, api + " failed: " + new Win32Exception(error).Message);
        }

        [StructLayout(LayoutKind.Sequential)]
        struct POINT { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        struct RECT
        {
            public int Left, Top, Right, Bottom;
            public bool Contains(POINT p) { return p.X >= Left && p.X < Right && p.Y >= Top && p.Y < Bottom; }
        }

        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint flags);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int index);
        [DllImport("user32.dll", SetLastError = true)] static extern bool GetClientRect(IntPtr h, out RECT r);
        [DllImport("user32.dll", SetLastError = true)] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll", SetLastError = true)] static extern bool ClientToScreen(IntPtr h, ref POINT p);
        [DllImport("user32.dll", SetLastError = true)] static extern bool ScreenToClient(IntPtr h, ref POINT p);
        [DllImport("user32.dll")] static extern bool PhysicalToLogicalPointForPerMonitorDPI(IntPtr h, ref POINT p);
        [DllImport("user32.dll")] static extern IntPtr GetWindowDpiAwarenessContext(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll")] static extern int GetWindowRgn(IntPtr h, IntPtr rgn);
        [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int l, int t, int r, int b);
        [DllImport("gdi32.dll")] static extern bool PtInRegion(IntPtr rgn, int x, int y);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int max);
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, IntPtr l, uint flags, uint ms, out IntPtr result);
    }
}
