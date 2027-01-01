using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

// Runs the already-built executable's real WPF types and controller on
// Windows. No app binaries, artwork, or release settings are modified.
internal static class VisualRegression
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static object Field(object instance, string name) { return instance.GetType().GetField(name, Members).GetValue(instance); }
    private static object Property(object instance, string name) { return instance.GetType().GetProperty(name, Members).GetValue(instance, null); }
    private static object Invoke(object instance, string name, params object[] args) { return instance.GetType().GetMethod(name, Members).Invoke(instance, args); }
    private static void Set(object instance, string name, object value) { instance.GetType().GetField(name, Members).SetValue(instance, value); }
    private static object Create(Assembly a, string name, params object[] args)
    {
        return Activator.CreateInstance(a.GetType("Sob7iBuddy." + name, true), Members, null, args, CultureInfo.InvariantCulture);
    }
    private static void Assert(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static string N(double x) { return x.ToString("F3", CultureInfo.InvariantCulture); }
    private static Brush BrushOf(byte r, byte g, byte b) { return new SolidColorBrush(Color.FromRgb(r, g, b)); }

    [STAThread]
    private static int Main(string[] args)
    {
        Application app = null;
        IDisposable controller = null;
        try
        {
            string exe = Path.GetFullPath(args[0]), output = Path.GetFullPath(args[1]);
            Directory.CreateDirectory(output);
            Assembly assembly = Assembly.LoadFrom(exe);
            app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            object settings = Create(assembly, "BuddySettings");
            Set(settings, "Height", 250);
            Set(settings, "AutoWalk", false);
            Set(settings, "AutoUpdate", false);
            Set(settings, "HideInFullscreen", false);
            object updater = Create(assembly, "UpdateService", Path.GetDirectoryName(exe));
            controller = (IDisposable)Create(assembly, "BuddyController", app, settings, updater);
            Window buddy = (Window)Field(controller, "buddy");
            object physics = Field(controller, "drop");
            var root = (FrameworkElement)buddy.Content;
            var capture = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(40) };
            var clock = new Stopwatch();
            var airFrames = new HashSet<object>();
            var snackFrames = new HashSet<object>();
            var reminderFrames = new HashSet<object>();
            bool popupSeen = false, scheduledShown = false;
            var poses = new HashSet<string>();
            int scenario = -1, frame = 0, result = 0, gamePhase = 0;
            object simulatedGame = null;
            bool touched = false;
            Rect area = Rect.Empty;
            double floor = 0, landedAt = -1, idleAt = -1, previousTop = 0;
            StreamWriter csv = null;
            string folder = null;
            string[] names = { "standard-drop", "instant-top-release", "smart-gaming", "water-reminder", "stretch-reminder", "custom-reminder" };
            double[] times = { 2.5, 3.6, 6.8, 3.3, 3.5, 1.7 };

            Action startCase = delegate
            {
                if (csv != null) { csv.Dispose(); csv = null; }
                scenario++;
                if (scenario >= names.Length) { capture.Stop(); app.Shutdown(); return; }
                folder = Path.Combine(output, names[scenario]);
                Directory.CreateDirectory(folder);
                csv = new StreamWriter(Path.Combine(folder, "telemetry.csv"));
                csv.WriteLine("frame,seconds,pose,left,top,floor,airborne,landing,alpha_count,alpha_left,alpha_top,alpha_right,alpha_bottom");
                frame = 0; airFrames.Clear(); snackFrames.Clear(); reminderFrames.Clear(); popupSeen = false; scheduledShown = false; poses.Clear(); touched = false; landedAt = idleAt = -1; gamePhase = 0;
                area = (Rect)Invoke(buddy, "AreaAtCurrentPosition");
                floor = Math.Max(area.Top, area.Bottom - buddy.Height);
                buddy.Left = area.Left + Math.Max(0, (area.Width - buddy.Width) / 2);
                buddy.Top = scenario >= 2 ? floor : (scenario == 0 ? Math.Max(area.Top, floor - 300) : area.Top);
                previousTop = buddy.Top;
                clock.Restart();
                if (scenario == 2)
                {
                    // Keep real WPF/controller behavior, supplying only a
                    // deterministic process observation for the test.
                    Set(controller, "nextGameCheck", double.MaxValue);
                    simulatedGame = Create(assembly, "GameProcess", 12345, "VALORANT-Win64-Shipping", "");
                    Invoke(controller, "ApplyGamingObservation", (double)Property(controller, "Now"), simulatedGame, false);
                    return;
                }
                if (scenario >= 3)
                {
                    // Only idle time is simulated so lack of runner input
                    // cannot hide the reminder. Water exercises live scheduling.
                    Set(controller, "readSystemIdleSeconds", new Func<double>(delegate { return 0; }));
                    Set(controller, "normalModeSince", (double)Property(controller, "Now"));
                    if (scenario == 3)
                    {
                        // Exercise the actual config grid: edit the disabled
                        // preset's interval and click Save without checking On.
                        using (var dialog = (Forms.Form)Create(assembly, "ReminderSettingsDialog", Field(settings, "Reminders")))
                        {
                            Exception dialogError = null;
                            dialog.Shown += delegate
                            {
                                dialog.BeginInvoke(new Action(delegate
                                {
                                    try
                                    {
                                        var table = (Forms.DataGridView)Field(dialog, "table");
                                        Assert(!Convert.ToBoolean(table.Rows[0].Cells[0].Value), "Water starts disabled.");
                                        table.CurrentCell = table.Rows[0].Cells[3];
                                        if (!table.IsCurrentCellInEditMode) table.BeginEdit(true);
                                        var editor = table.EditingControl as Forms.TextBox;
                                        Assert(editor != null, "Interval editor did not open.");
                                        editor.Text = "1";
                                        dialog.AcceptButton.PerformClick();
                                        Assert(dialog.DialogResult == Forms.DialogResult.OK, "Save did not close config.");
                                    }
                                    catch (Exception ex) { dialogError = ex; dialog.Close(); }
                                }));
                            };
                            Assert(dialog.ShowDialog() == Forms.DialogResult.OK && dialogError == null,
                                "Editing and saving a one-minute reminder failed: " + dialogError);
                            var definitions = (System.Collections.IList)Property(dialog, "Result");
                            Assert((bool)Field(definitions[0], "Enabled") && (int)Field(definitions[0], "Minutes") == 1,
                                "Editing interval did not opt in and save.");
                            Invoke(controller, "ApplyReminderSettings", definitions);
                        }
                        // A manual mood and paused animation must not suppress
                        // the scheduled card. No preview or scheduler time jump.
                        Set(controller, "manualPose", Enum.Parse(assembly.GetType("Sob7iBuddy.Pose"), "Gaming"));
                        Set(controller, "paused", true);
                        clock.Restart();
                        return;
                    }
                    object kind = Enum.Parse(assembly.GetType("Sob7iBuddy.ReminderKind"), scenario == 3 ? "Water" : scenario == 4 ? "Stretch" : "Custom");
                    Set(controller, "manualPose", null);
                    if (scenario < 5) Invoke(controller, "PreviewReminder", kind);
                    else
                    {
                        Set(controller, "reaction", null);
                        object definition = Create(assembly, "ReminderDefinition", "visual-custom", kind, "Time for my custom break!", 15, true);
                        Invoke(Field(controller, "reminders"), "Preview", definition);
                    }
                    return;
                }
                Assert(floor - buddy.Top >= 100, "Runner display too short for this visual case.");
                // Invoke the same release callback used by the captured mouse
                // in the production window. Case 2 injects rapid upward motion.
                Invoke(controller, "BeginDrop", 0.0, scenario == 0 ? 0.0 : -1150.0);
                Assert((bool)Property(physics, "Airborne"), "Drop did not enter airborne state.");
                if (scenario == 1)
                    Assert(Math.Abs((double)Property(physics, "VelocityY")) < 0.01, "Quick ceiling release ricocheted.");
            };

            capture.Tick += delegate
            {
                try
                {
                    double seconds = clock.Elapsed.TotalSeconds;
                    if (scenario == 3 && !scheduledShown)
                    {
                        var scheduledPopup = Field(controller, "reminderPopup") as Window;
                        if (scheduledPopup == null || !scheduledPopup.IsVisible)
                        {
                            Assert(seconds < 75, "No automatic water reminder within 75 seconds of active use.");
                            return;
                        }
                        Assert(seconds >= 59 && seconds <= 75, "One-minute schedule fired at unexpected time: " + N(seconds));
                        Assert((bool)Field(controller, "paused"), "Animation pause was unexpectedly cleared.");
                        Assert(scheduledPopup.Topmost, "Scheduled reminder is not above ordinary windows.");
                        Console.WriteLine("One-minute water reminder appeared automatically after " + N(seconds) +
                            "s with animation paused/manual mood. No preview used.");
                        Set(controller, "paused", false);
                        scheduledShown = true;
                        clock.Restart();
                        return;
                    }
                    if (scenario == 2)
                    {
                        double now = (double)Property(controller, "Now");
                        if (gamePhase == 0 && seconds >= 0.7)
                        {
                            // Condense the waiting period in the visual preview;
                            // the full five-second debounce is covered by tests.
                            Invoke(controller, "ApplyGamingObservation", now - 5.1, null, true);
                            Invoke(controller, "ApplyGamingObservation", now, null, true);
                            gamePhase = 1;
                        }
                        if (gamePhase == 1 && seconds >= 3.6)
                        {
                            Invoke(controller, "ApplyGamingObservation", now, simulatedGame, true);
                            gamePhase = 2;
                        }
                        if (gamePhase == 2 && seconds >= 4.5)
                        {
                            // Simulate a gamepad session with no keyboard/mouse input.
                            Set(controller, "readSystemIdleSeconds", new Func<double>(delegate { return 500; }));
                            Invoke(controller, "ApplyGamingObservation", now, null, false);
                            gamePhase = 3;
                        }
                        if (gamePhase == 3 && seconds >= 5.5)
                        {
                            Assert(poses.Contains("Idle") && !poses.Contains("Sleep"),
                                "Game exit must visibly restore normal idle, never instant sleep.");
                            // Advance the 75-second grace period only in the visual
                            // test so the preview stays short; policy is tested separately.
                            Set(controller, "normalModeSince", now - 76.0);
                            gamePhase = 4;
                        }
                    }
                    bool airborne = (bool)Property(physics, "Airborne");
                    bool landing = (bool)Property(physics, "Landing");
                    string pose = Convert.ToString(Field(buddy, "displayed"), CultureInfo.InvariantCulture);
                    poses.Add(pose);
                    if (pose == "Fall") airFrames.Add(Field(buddy, "displayedFrame"));
                    if (pose == "Snack") snackFrames.Add(Field(buddy, "displayedFrame"));
                    if (pose == "Water" || pose == "Stretch") reminderFrames.Add(Field(buddy, "displayedFrame"));
                    Assert(buddy.Top >= previousTop - 0.8, "Plain fall moved upward.");
                    Assert(buddy.Top <= floor + 0.8, "Window crossed the floor.");
                    previousTop = buddy.Top;
                    if (landing && !touched) { touched = true; landedAt = seconds; }
                    if (touched)
                    {
                        Assert(!airborne && Math.Abs(buddy.Top - floor) < 0.8, "Landing bounced or left the floor.");
                        if (!landing && idleAt < 0) idleAt = seconds;
                    }

                    // Capture the live production WPF root, including its actual
                    // transforms; composite at the real Y coordinate on a neutral
                    // preview background with a reference taskbar at work-area end.
                    root.UpdateLayout();
                    int w = (int)Math.Ceiling(root.ActualWidth), h = (int)Math.Ceiling(root.ActualHeight);
                    Assert(w > 0 && h > 0, "Window root was not arranged.");
                    var source = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                    source.Render(root);
                    byte[] pixels = new byte[w*h*4];
                    source.CopyPixels(pixels, w*4, 0);
                    int count = 0, l = w, t = h, r = -1, b = -1;
                    for (int y = 0; y < h; y++)
                        for (int x = 0; x < w; x++)
                            if (pixels[(y*w+x)*4+3] >= 40)
                            { count++; l = Math.Min(l,x); t = Math.Min(t,y); r = Math.Max(r,x); b = Math.Max(b,y); }
                    Assert(count > 1000, "Actual WPF sprite was blank.");
                    int width = Math.Max(490, w+48), height = (int)Math.Ceiling(area.Height)+24;
                    var visual = new DrawingVisual();
                    using (DrawingContext dc = visual.RenderOpen())
                    {
                        dc.DrawRectangle(BrushOf(18,24,34), null, new Rect(0,0,width,height));
                        dc.DrawRectangle(BrushOf(36,44,57), null, new Rect(0,area.Height,width,24));
                        dc.DrawLine(new Pen(BrushOf(92,115,140),1), new Point(0,area.Height), new Point(width,area.Height));
                        dc.DrawImage(source, new Rect((width-w)/2.0, buddy.Top-area.Top, w, h));
                        if (scenario >= 3)
                        {
                            var popup = Field(controller, "reminderPopup") as Window;
                            if (popup != null && popup.IsVisible)
                            {
                                var popupRoot = (FrameworkElement)popup.Content;
                                popupRoot.UpdateLayout();
                                int pw = (int)Math.Ceiling(popupRoot.ActualWidth), ph = (int)Math.Ceiling(popupRoot.ActualHeight);
                                Assert(pw > 0 && ph > 0, "Reminder card not arranged.");
                                var popupBitmap = new RenderTargetBitmap(pw,ph,96,96,PixelFormats.Pbgra32);
                                popupBitmap.Render(popupRoot);
                                dc.DrawImage(popupBitmap, new Rect((width-w)/2.0+popup.Left-buddy.Left,popup.Top-area.Top,pw,ph));
                                popupSeen = true;
                            }
                        }
                    }
                    var bmp = new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
                    bmp.Render(visual);
                    var png = new PngBitmapEncoder();
                    png.Frames.Add(BitmapFrame.Create(bmp));
                    using (var stream = File.Create(Path.Combine(folder, "frame-" + frame.ToString("D4") + ".png"))) png.Save(stream);
                    csv.WriteLine(string.Join(",", new[] { frame.ToString(), N(seconds), pose, N(buddy.Left), N(buddy.Top), N(floor),
                        airborne.ToString(), landing.ToString(), count.ToString(), l.ToString(), t.ToString(), r.ToString(), b.ToString() }));
                    frame++;
                    if (seconds < times[scenario]) return;
                    if (scenario == 2)
                    {
                        Assert(poses.Contains("Gaming") && poses.Contains("Snack"), "Gaming and snack poses not displayed.");
                        Assert(snackFrames.Count == 4, "Not all four snack artwork frames appeared.");
                        Assert(poses.Contains("Idle") && poses.Contains("Sleep"), "Normal idle and sleeping poses not displayed in order.");
                        Assert(Convert.ToString(Property(Field(controller, "gaming"), "State"), CultureInfo.InvariantCulture) == "Normal",
                            "Game session did not return to Normal.");
                        Console.WriteLine("Smart gaming: four snack frames, gaming, resumed gaming, normal idle, then sleep after simulated inactivity.");
                        startCase();
                        return;
                    }
                    if (scenario >= 3)
                    {
                        Assert(popupSeen, "Actual reminder card was not displayed.");
                        if (scenario < 5)
                            Assert(reminderFrames.Count == 2 && poses.Contains(scenario == 3 ? "Water" : "Stretch"),
                                "Both reminder animation frames must appear.");
                        else Assert(poses.Contains("Idle"), "Custom reminder should use normal character pose.");
                        // Use the same callback the buttons invoke.
                        Invoke(controller, "DismissReminder", scenario == 4);
                        Assert(!((Window)Field(controller, "reminderPopup")).IsVisible, "Reminder button did not dismiss card.");
                        if (scenario == 3)
                        {
                            double remaining = (double)Invoke(Field(controller, "reminders"), "RemainingSeconds", "water");
                            Assert(remaining >= 59 && remaining <= 60, "Done did not reset the one-minute interval.");
                            Assert(Field(controller, "manualPose") != null, "Reminder destroyed manual mood.");
                        }
                        Console.WriteLine(names[scenario] + ": actual popup and pose displayed; dismissal succeeded.");
                        startCase();
                        return;
                    }
                    Assert(touched && !(bool)Property(physics, "Active"), "Drop did not finish.");
                    Assert(airFrames.Count == 4, "Not all four real airborne artwork frames were displayed: " + airFrames.Count);
                    Assert(poses.Contains("Land") && poses.Contains("Recover") && poses.Contains("Idle"), "Landing/recovery/idle sequence incomplete.");
                    Assert(idleAt > landedAt && idleAt-landedAt > 0.65, "Grounded reaction was too brief.");
                    Console.WriteLine(names[scenario] + ": " + frame + " WPF captures, " + airFrames.Count +
                        " distinct fall frames, contact=" + N(landedAt) + "s, recovery=" + N(idleAt-landedAt) + "s.");
                    startCase();
                }
                catch (Exception ex)
                {
                    result = 1;
                    Console.Error.WriteLine(ex);
                    capture.Stop();
                    app.Shutdown();
                }
            };
            app.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(delegate
            {
                try { startCase(); capture.Start(); }
                catch (Exception ex) { result = 1; Console.Error.WriteLine(ex); app.Shutdown(); }
            }));
            app.Run();
            if (csv != null) csv.Dispose();
            return result;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        finally { if (controller != null) controller.Dispose(); }
    }
}
