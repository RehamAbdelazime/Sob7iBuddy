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
        private const int WS_EX_TRANSPARENT = 0x20;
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
        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr hwnd, uint command);
        [StructLayout(LayoutKind.Sequential)]
        private struct LASTINPUTINFO { public uint size; public uint tick; }

        public static void ConfigureToolWindow(Window window)
        {
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            int styles = GetWindowLong(hwnd, GWL_EXSTYLE);
            SetWindowLong(hwnd, GWL_EXSTYLE, (styles | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE) & ~WS_EX_APPWINDOW);
            // SWP_FRAMECHANGED, NOSIZE, NOMOVE, NOZORDER, NOACTIVATE.
            SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, 0x0037);
        }

        // A layered desktop window with WS_EX_TRANSPARENT lets Windows
        // route pointer input to the window underneath, without input hooks.
        public static bool SetClickThrough(IntPtr hwnd, bool enabled)
        {
            if (hwnd == IntPtr.Zero) return false;
            int existing = GetWindowLong(hwnd, GWL_EXSTYLE);
            int desired = enabled ? existing | WS_EX_TRANSPARENT : existing & ~WS_EX_TRANSPARENT;
            if (existing != desired)
            {
                SetWindowLong(hwnd, GWL_EXSTYLE, desired);
                SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, 0x0037);
            }
            return (GetWindowLong(hwnd, GWL_EXSTYLE) & WS_EX_TRANSPARENT) != 0;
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

        public static IntPtr ForegroundWindowForProcess(int gameId)
        {
            IntPtr foreground = GetForegroundWindow();
            if (foreground == IntPtr.Zero || gameId <= 0) return IntPtr.Zero;
            uint pid;
            GetWindowThreadProcessId(foreground, out pid);
            return pid == (uint)gameId ? foreground : IntPtr.Zero;
        }

        // A borderless game may move itself to the top of the ordinary window
        // stack. Only raise our own topmost window if that exact game is above
        // it on the same monitor. Never activate a window, inject, hook or
        // interact with the game's rendering process.
        public static void KeepAboveWindow(IntPtr own, IntPtr gameWindow)
        {
            if (own == IntPtr.Zero || gameWindow == IntPtr.Zero || own == gameWindow) return;
            if (!string.Equals(Forms.Screen.FromHandle(own).DeviceName,
                Forms.Screen.FromHandle(gameWindow).DeviceName, StringComparison.OrdinalIgnoreCase)) return;
            const uint previous = 3; // GW_HWNDPREV
            IntPtr candidate = GetWindow(own, previous);
            for (int i = 0; candidate != IntPtr.Zero && i < 256; i++)
            {
                if (candidate == gameWindow)
                {
                    // HWND_TOPMOST, SWP_NOACTIVATE | SWP_NOOWNERZORDER |
                    // SWP_NOSIZE | SWP_NOMOVE. Do not steal keyboard focus.
                    SetWindowPos(own, new IntPtr(-1), 0, 0, 0, 0, 0x0213);
                    return;
                }
                candidate = GetWindow(candidate, previous);
            }
        }
    }
}
