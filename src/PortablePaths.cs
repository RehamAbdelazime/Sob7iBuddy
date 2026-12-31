using System;
using System.IO;
using System.Reflection;
using System.Security;

namespace Sob7iBuddy
{
    internal static class PortablePaths
    {
        // Always derive storage from the executable, not the current working directory.
        public static string Root
        {
            get
            {
                string location = Assembly.GetExecutingAssembly().Location;
                return string.IsNullOrEmpty(location)
                    ? AppDomain.CurrentDomain.BaseDirectory
                    : Path.GetDirectoryName(location);
            }
        }
        public static string SettingsPath { get { return Path.Combine(Root, "Sob7iBuddy.settings.txt"); } }
        public static void Log(string directory, string message)
        {
            try
            {
                File.AppendAllText(Path.Combine(directory, "Sob7iBuddy.update.log"),
                    DateTime.Now.ToString("s") + " " + message + Environment.NewLine);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (SecurityException) { }
            catch (ArgumentException) { }
        }

        // If the portable directory is not writable, report a diagnostic in
        // the local temp directory rather than losing the error altogether.
        public static string WriteError(string operation, Exception exception)
        {
            string diagnostic = "Startup stage: " + operation + Environment.NewLine + exception;
            try
            {
                string file = Path.Combine(Root, "error.log");
                File.WriteAllText(file, diagnostic);
                return file;
            }
            catch { }
            try
            {
                string file = Path.Combine(Path.GetTempPath(), "Sob7iBuddy-error.log");
                File.WriteAllText(file, diagnostic);
                return file;
            }
            catch { return null; }
        }
    }
}
