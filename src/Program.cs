using System;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace Sob7iBuddy
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "--apply-update")
            {
                UpdateService.RunHelper(args);
                return 0;
            }
            bool fromWindowsStartup = args.Length > 0 && args[0] == StartupRegistration.Argument;
            bool smoke = args.Length > 0 && (args[0] == "--portable-smoke-test" || args[0] == "--signed-smoke-test");
            bool signedSmoke = smoke && args[0] == "--signed-smoke-test";
            string step = "single-instance initialization";
            try
            {
                bool first;
                using (var mutex = new Mutex(true, @"Local\Sob7iBuddy.SingleInstance", out first))
                {
                    if (!first)
                    {
                        if (!smoke && !fromWindowsStartup)
                            MessageBox.Show("Sob7i Buddy is already running. Check the system tray.",
                                "Sob7i Buddy", MessageBoxButton.OK, MessageBoxImage.Information);
                        return smoke ? 1 : 0;
                    }
                    try
                    {
                        step = "portable settings";
                        var settings = BuddySettings.Load();
                        step = "update verifier initialization";
                        var updater = new UpdateService(PortablePaths.Root);
                        if (signedSmoke && !updater.Configured)
                            throw new InvalidOperationException("Signed build could not initialize its embedded update trust.");
                        step = "pending update recovery";
                        if (!smoke && settings.AutoUpdate && (args.Length == 0 || args[0] != "--skip-update-once")
                            && updater.LaunchInstaller(true)) return 0;
                        if (smoke)
                        {
                            // Smoke tests run with a clean isolated copy of the EXE,
                            // never use the network or install an update.
                            settings.Save();
                            settings.AutoUpdate = false;
                        }
                        step = "WPF window and embedded artwork";
                        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                        using (var controller = new BuddyController(app, settings, updater))
                        {
                            step = "desktop message loop";
                            if (smoke)
                            {
                                var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
                                timer.Tick += delegate { timer.Stop(); app.Shutdown(); };
                                timer.Start();
                            }
                            app.Run();
                        }
                    }
                    finally { mutex.ReleaseMutex(); }
                }
                return 0;
            }
            catch (Exception ex)
            {
                string log = PortablePaths.WriteError(step, ex);
                if (!smoke)
                {
                    string message = "Sob7i Buddy could not start.\nStage: " + step + "\n" + ex.GetBaseException().Message;
                    if (log != null) message += "\n\nDiagnostic log: " + log;
                    MessageBox.Show(message, "Sob7i Buddy", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                return 1;
            }
        }
    }
}
