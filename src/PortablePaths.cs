using System;
using System.IO;

namespace Sob7iBuddy
{
    internal static class PortablePaths
    {
        public static string Root { get { return Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory); } }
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
        }
    }
}
