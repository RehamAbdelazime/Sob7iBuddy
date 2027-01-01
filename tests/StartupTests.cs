using System;
using System.IO;
using Microsoft.Win32;

namespace Sob7iBuddy
{
    internal static class StartupTests
    {
        private static void Assert(bool condition, string name)
        {
            if (!condition) throw new Exception(name);
        }

        public static int Main()
        {
            string keyPath = @"Software\Sob7iBuddyStartupTest-" + Guid.NewGuid().ToString("N");
            string firstExe = Path.Combine(Path.GetTempPath(), "Sob7i Buddy اختبار", "Sob7iBuddy.exe");
            string movedExe = Path.Combine(Path.GetTempPath(), "Moved Buddy Folder", "Sob7iBuddy.exe");
            try
            {
                var first = new StartupRegistration(firstExe, keyPath);
                var moved = new StartupRegistration(movedExe, keyPath);
                Assert(first.Status == StartupStatus.Off, "Default is off");
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(keyPath))
                    Assert(key == null, "Reading must not create autostart registration");
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(keyPath))
                    key.SetValue("UnrelatedProgram", "Keep me");

                first.SetEnabled(true);
                Assert(first.Status == StartupStatus.CurrentCopy, "Explicit opt-in registers current copy");
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(keyPath))
                {
                    Assert((string)key.GetValue(StartupRegistration.ValueName) ==
                        "\"" + firstExe + "\" --windows-startup", "Spaces/Unicode path is quoted; startup argument present");
                    Assert(key.GetValueKind(StartupRegistration.ValueName) == RegistryValueKind.String, "Run value stored as plain string");
                }
                first.SetEnabled(true);
                Assert(first.Status == StartupStatus.CurrentCopy, "Repeated enable is safe");
                Assert(moved.Status == StartupStatus.OtherCopy, "Moved copy sees old path");
                moved.SetEnabled(false);
                Assert(first.Status == StartupStatus.CurrentCopy, "Other copy cannot remove registration");
                moved.SetEnabled(true);
                Assert(moved.Status == StartupStatus.CurrentCopy && first.Status == StartupStatus.OtherCopy,
                    "Explicit enable from moved EXE replaces old path");
                moved.SetEnabled(false);
                Assert(moved.Status == StartupStatus.Off && first.Status == StartupStatus.Off, "Disable removes own entry");
                moved.SetEnabled(false);
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(keyPath))
                    Assert((string)key.GetValue("UnrelatedProgram") == "Keep me", "Other startup entries unchanged");
                Console.WriteLine("Startup registration: opt-in only, quoted path, Unicode, replacement after move, disable and isolation passed.");
                return 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
            finally { Registry.CurrentUser.DeleteSubKeyTree(keyPath, false); }
        }
    }
}
