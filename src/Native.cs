using System;
using System.Diagnostics;
using System.ComponentModel;
using System.Security;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using Forms = System.Windows.Forms;

namespace Sob7iBuddy
{
    internal static class Native
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x80;
        private const int WS_EX_APPWINDOW = 0x40000;
        private const int WS_EX_NOACTIVATE = 0x08000000;

        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
        private static extern int GetWindowLong(IntPtr hwnd, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
        private static extern int SetWindowLong(IntPtr hwnd, int index, int value);
        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")]
        private static extern bool GetLastInputInfo(ref LASTINPUTINFO input);
        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint desiredAccess, bool inheritHandle, uint processId);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder path, ref int size);
        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hwnd, StringBuilder name, int maxCount);
        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
        [StructLayout(LayoutKind.Sequential)]
        private struct LASTINPUTINFO { public uint size; public uint tick; }
        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int left, top, right, bottom; }

        public static void ConfigureToolWindow(Window window)
        {
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            int styles = GetWindowLong(hwnd, GWL_EXSTYLE);
            SetWindowLong(hwnd, GWL_EXSTYLE, (styles | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE) & ~WS_EX_APPWINDOW);
            // SWP_FRAMECHANGED, NOSIZE, NOMOVE, NOZORDER, NOACTIVATE.
            SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, 0x0037);
        }

        public static TimeSpan SystemIdle
        {
            get
            {
                var info = new LASTINPUTINFO { size = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO)) };
                if (!GetLastInputInfo(ref info)) return TimeSpan.Zero;
                return TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - info.tick));
            }
        }

        // Read only process identity and executable location using the minimum
        // query-only Windows permission. Never inject or inspect game memory.
        public static GameProcess ForegroundProcess(IntPtr ownWindow)
        {
            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == ownWindow) return null;
            uint pid;
            GetWindowThreadProcessId(fg, out pid);
            if (pid == 0) return null;
            try
            {
                using (var process = Process.GetProcessById((int)pid))
                {
                    string name = process.ProcessName;
                    string path = "";
                    const uint queryLimited = 0x1000;
                    IntPtr handle = OpenProcess(queryLimited, false, pid);
                    if (handle != IntPtr.Zero)
                    {
                        try
                        {
                            var buffer = new StringBuilder(2048);
                            int length = buffer.Capacity;
                            if (QueryFullProcessImageName(handle, 0, buffer, ref length)) path = buffer.ToString();
                        }
                        finally { CloseHandle(handle); }
                    }
                    return new GameProcess((int)pid, name, path);
                }
            }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
            catch (Win32Exception) { return null; }
            catch (SecurityException) { return null; }
        }

        public static bool GameStillRunning(GameProcess game)
        {
            if (game == null) return false;
            try
            {
                using (var process = Process.GetProcessById(game.Id))
                {
                    return string.Equals(GameRecognition.Normalize(process.ProcessName), game.Name, StringComparison.OrdinalIgnoreCase);
                }
            }
            catch (ArgumentException) { return false; }
            catch (InvalidOperationException) { return false; }
            // A protected game can temporarily refuse identity queries.
            // Keep its last known state until Windows confirms it is gone.
            catch (Win32Exception) { return true; }
            catch (SecurityException) { return true; }
        }

        public static bool ForegroundIsFullscreen(IntPtr ownWindow)
        {
            var fg = GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == ownWindow) return false;
            var name = new StringBuilder(128);
            GetClassName(fg, name, name.Capacity);
            string cls = name.ToString();
            if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd") return false;
            RECT r;
            if (!GetWindowRect(fg, out r)) return false;
            var foregroundScreen = Forms.Screen.FromHandle(fg);
            if (ownWindow != IntPtr.Zero && !string.Equals(foregroundScreen.DeviceName,
                Forms.Screen.FromHandle(ownWindow).DeviceName, StringComparison.OrdinalIgnoreCase)) return false;
            var screen = foregroundScreen.Bounds;
            return r.left <= screen.Left + 2 && r.top <= screen.Top + 2
                && r.right >= screen.Right - 2 && r.bottom >= screen.Bottom - 2;
        }
    }
}
