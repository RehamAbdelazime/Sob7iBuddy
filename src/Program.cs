using System;
using System.IO;
using System.Threading;
using System.Windows;

namespace Sob7iBuddy
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "--apply-update")
            {
                UpdateService.RunHelper(args);
                return;
            }
            bool first;
            using (var mutex = new Mutex(true, @"Local\Sob7iBuddy.SingleInstance", out first))
            {
                if (!first)
                {
                    MessageBox.Show("Sob7i Buddy is already running. Check the system tray.",
                        "Sob7i Buddy", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                try
                {
                    var settings = BuddySettings.Load();
                    var updater = new UpdateService(PortablePaths.Root);
                    if (settings.AutoUpdate && (args.Length == 0 || args[0] != "--skip-update-once")
                        && updater.LaunchInstaller(true)) return;
                    var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                    using (var controller = new BuddyController(app, settings, updater))
                    {
                        app.Run();
                    }
                }
                catch (Exception ex)
                {
                    try
                    {
                        var directory = PortablePaths.Root;
                        File.WriteAllText(Path.Combine(directory, "error.log"), ex.ToString());
                    }
                    catch { }
                    MessageBox.Show("Sob7i Buddy could not start.\n" + ex.Message,
                        "Sob7i Buddy", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                finally { mutex.ReleaseMutex(); }
            }
        }
    }
}
