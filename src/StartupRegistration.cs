using System;
using System.IO;
using System.Reflection;
using Microsoft.Win32;

namespace Sob7iBuddy
{
    internal enum StartupStatus { Off, CurrentCopy, OtherCopy }

    // Per-user opt-in Windows logon registration. Reading the preference never
    // writes anything; only an explicit tray action changes this one value.
    internal sealed class StartupRegistration
    {
        internal const string Argument = "--windows-startup";
        internal const string ValueName = "Sob7iBuddy";
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private readonly string keyPath;
        private readonly string command;

        public static StartupRegistration ForCurrentExecutable()
        {
            return new StartupRegistration(Assembly.GetExecutingAssembly().Location, RunKey);
        }

        // Separate key path lets tests exercise the real registry in an isolated
        // non-autostart test key, rather than registering any test executable.
        internal StartupRegistration(string exePath, string keyPath)
        {
            if (string.IsNullOrWhiteSpace(exePath) || !Path.IsPathRooted(exePath) ||
                exePath.IndexOf('"') >= 0) throw new ArgumentException("An absolute EXE path is required.", "exePath");
            this.keyPath = keyPath;
            command = "\"" + Path.GetFullPath(exePath) + "\" " + Argument;
        }

        private object ReadCommand(RegistryKey key)
        {
            return key == null ? null : key.GetValue(ValueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        }

        private bool IsCurrent(object value)
        {
            return string.Equals(value as string, command, StringComparison.OrdinalIgnoreCase);
        }

        public StartupStatus Status
        {
            get
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(keyPath, false))
                {
                    object value = ReadCommand(key);
                    if (value == null) return StartupStatus.Off;
                    return IsCurrent(value) ? StartupStatus.CurrentCopy : StartupStatus.OtherCopy;
                }
            }
        }

        public void SetEnabled(bool enabled)
        {
            if (enabled)
            {
                // Windows Run values have a documented 260-character command limit.
                if (command.Length > 260)
                    throw new InvalidOperationException("Move Sob7i Buddy to a shorter, permanent folder and try again.");
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(keyPath))
                {
                    if (key == null) throw new InvalidOperationException("Windows startup settings are unavailable.");
                    key.SetValue(ValueName, command, RegistryValueKind.String);
                }
            }
            else
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(keyPath, true))
                {
                    // Do not remove another portable copy's registration.
                    if (IsCurrent(ReadCommand(key))) key.DeleteValue(ValueName, false);
                }
            }
        }
    }
}
