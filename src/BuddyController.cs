using System;
using System.Diagnostics;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace Sob7iBuddy
{
    internal sealed class BuddyController : IDisposable
    {
        private readonly Application app;
        private readonly BuddySettings settings;
        private readonly BuddyWindow buddy;
        private readonly UpdateService updater;
        private readonly Forms.ToolStripMenuItem autoUpdateItem, checkUpdateItem, installUpdateItem, startupItem;
        private StartupRegistration startupRegistration = StartupRegistration.ForCurrentExecutable();
        private bool updateRunning, updateReady;
        private double nextUpdateCheck = 3;
        private readonly Forms.NotifyIcon tray;
        private readonly Forms.ContextMenuStrip menu;
        private readonly Drawing.Icon icon;
        private readonly DispatcherTimer timer;
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly Random random = new Random();
        private readonly DropPhysics drop = new DropPhysics();
        private readonly GamingSession gaming = new GamingSession();
        private readonly ReminderScheduler reminders = new ReminderScheduler();
        private readonly PointerInteraction pointer = new PointerInteraction();
        private readonly ObsMonitor obs = new ObsMonitor();
        private Func<ObsState> readObsState;
        private Func<Point> readPointer;
        private ObsState obsState = ObsState.Disabled;
        private bool obsDialogOpen;
        private double obsAnimationStart;
        private readonly Forms.ToolStripMenuItem clickThroughItem, mouseInteractionItem;
        private ReminderPopup reminderPopup;
        private ReminderDefinition visibleReminder;
        private bool reminderDialogOpen;
        private double reminderAnimationStart, lastReminderTick;
        private double nextGameCheck, gameAnimationStart, normalModeSince;
        private Func<int, IntPtr> findGameForeground = Native.ForegroundWindowForProcess;
        private Func<double> readSystemIdleSeconds = delegate { return Native.SystemIdle.TotalSeconds; };
        private readonly Forms.ToolStripMenuItem smartGamingItem, removeGamesMenu;
        private static readonly TimeSpan NormalTick = TimeSpan.FromMilliseconds(50);
        private static readonly TimeSpan WalkingTick = TimeSpan.FromMilliseconds(33);
        private static readonly TimeSpan FallingTick = TimeSpan.FromMilliseconds(16);
        private readonly Forms.ToolStripMenuItem visibilityItem, walkItem, topItem, pauseItem;
        private readonly Forms.ToolStripMenuItem[] sizeItems = new Forms.ToolStripMenuItem[4];
        private readonly int[] sizes = { 100, 150, 200, 250 };

        private bool disposed, hidden, paused, walking;
        private Pose? manualPose, reaction;
        private double reactionStart, reactionEnd, walkEnd, nextWalk, lastFrame, nextGameLayerCheck, lastTap;
        private int tapCount, direction = 1;
        private double walkDistance;

        public BuddyController(Application application, BuddySettings options, UpdateService updateService)
        {
            app = application;
            settings = options;
            updater = updateService;
            reminders.Configure(settings.Reminders);
            buddy = new BuddyWindow(new SpriteLibrary(), settings);
            app.MainWindow = buddy;
            readObsState = delegate { return obs.State; };
            readPointer = buddy.PointerPosition;
            obs.Configure(settings.Obs);
            buddy.DragStarted += delegate
            {
                drop.Cancel();
                pointer.Reset();
                walking = false;
                reaction = null;
                manualPose = null;
                buddy.Display(Pose.Drag, 0, direction, buddy.DragVelocityX);
                if (timer != null) timer.Interval = FallingTick;
            };
            buddy.DragEnded += BeginDrop;
            buddy.Tapped += React;
            buddy.MenuRequested += ShowMenu;

            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Sob7iBuddy.Assets.sob7i.ico"))
            {
                if (stream == null) throw new InvalidOperationException("Tray icon missing.");
                using (var loaded = new Drawing.Icon(stream)) icon = (Drawing.Icon)loaded.Clone();
            }
            menu = new Forms.ContextMenuStrip();
            menu.Items.Add(new Forms.ToolStripMenuItem("Sob7i Buddy") { Enabled = false });
            menu.Items.Add(new Forms.ToolStripSeparator());
            visibilityItem = Item("Hide Sob7i", ToggleVisibility);
            pauseItem = Item("Pause animation", delegate { paused = !paused; walking = false; ScheduleWalk(); });
            walkItem = Item("Auto walk", delegate { settings.AutoWalk = !settings.AutoWalk; walking = false; ScheduleWalk(); Save(); });
            topItem = Item("Always on top", delegate { settings.Topmost = !settings.Topmost; buddy.Topmost = settings.Topmost; Save(); });
            smartGamingItem = Item("Smart Gaming Mode", delegate
            {
                settings.SmartGaming = !settings.SmartGaming;
                gaming.Reset();
                nextGameCheck = 0;
                gameAnimationStart = normalModeSince = Now;
                walking = false;
                ScheduleWalk();
                Save();
            });
            clickThroughItem = Item("Gaming click-through", delegate { settings.GamingClickThrough = !settings.GamingClickThrough; Save(); });
            mouseInteractionItem = Item("Mouse interaction", delegate { settings.MouseInteraction = !settings.MouseInteraction; pointer.Reset(); Save(); });
            Item("Streamer mode...", ConfigureObs);
            Item("Add game executable...", AddCustomGame);
            removeGamesMenu = new Forms.ToolStripMenuItem("Remove custom game");
            menu.Items.Add(removeGamesMenu);
            Item("Smart reminders...", ConfigureReminders);
            var sizeMenu = new Forms.ToolStripMenuItem("Size");
            for (int i = 0; i < sizes.Length; i++)
            {
                int size = sizes[i];
                var item = new Forms.ToolStripMenuItem(size + " px");
                item.Click += delegate
                {
                    drop.Cancel();
                    walking = false;
                    ScheduleWalk();
                    settings.Height = size;
                    buddy.SetSize(size);
                    buddy.DockToFloor();
                    Save();
                };
                sizeItems[i] = item;
                sizeMenu.DropDownItems.Add(item);
            }
            menu.Items.Add(sizeMenu);
            var mode = new Forms.ToolStripMenuItem("Mood / action");
            AddAction(mode, "Automatic", null);
            AddAction(mode, "Gaming", Pose.Gaming);
            AddAction(mode, "Snack break", Pose.Snack);
            AddAction(mode, "Drink water", Pose.Water);
            AddAction(mode, "Stretch", Pose.Stretch);
            AddAction(mode, "Sleep", Pose.Sleep);
            AddAction(mode, "Angry", Pose.Angry);
            AddAction(mode, "Celebrate", Pose.Celebrate);
            menu.Items.Add(mode);
            Item("Reset position", delegate { drop.Cancel(); hidden = false; walking = false; buddy.ResetPosition(); ScheduleWalk(); UpdateVisibility(); });
            menu.Items.Add(new Forms.ToolStripSeparator());
            startupItem = Item("Start with Windows", ToggleWindowsStartup);
            RefreshStartupItem();
            autoUpdateItem = Item("Automatic updates", delegate
            {
                settings.AutoUpdate = !settings.AutoUpdate;
                nextUpdateCheck = Now;
                Save();
            });
            checkUpdateItem = Item("Check for updates", delegate { CheckUpdates(true); });
            installUpdateItem = Item("Install update and restart", InstallNow);
            installUpdateItem.Enabled = false;
            menu.Items.Add(new Forms.ToolStripMenuItem("Version " + updater.CurrentVersion) { Enabled = false });
            Item("Exit", Exit);
            menu.Opening += delegate { RefreshMenu(); };
            tray = new Forms.NotifyIcon
            {
                Text = "Sob7i Buddy",
                Icon = icon,
                ContextMenuStrip = menu,
                Visible = true
            };
            tray.MouseDoubleClick += delegate(object s, Forms.MouseEventArgs e)
            {
                if (e.Button == Forms.MouseButtons.Left) ToggleVisibility();
            };
            buddy.Show();
            buddy.ResetPosition();
            ScheduleWalk();
            timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = NormalTick };
            timer.Tick += Tick;
            timer.Start();
        }

        private Forms.ToolStripMenuItem Item(string text, Action callback)
        {
            var item = new Forms.ToolStripMenuItem(text);
            item.Click += delegate { callback(); RefreshMenu(); };
            menu.Items.Add(item);
            return item;
        }

        private void AddAction(Forms.ToolStripMenuItem parent, string label, Pose? pose)
        {
            var item = new Forms.ToolStripMenuItem(label);
            item.Click += delegate
            {
                walking = false; paused = false; reaction = null; manualPose = pose;
                gameAnimationStart = Now;
                if (pose == Pose.Celebrate || pose == Pose.Angry) { manualPose = null; SetReaction(pose.Value, 3); }
                ScheduleWalk();
            };
            parent.DropDownItems.Add(item);
        }

        private void AddCustomGame()
        {
            // Register the actual game EXE (not a launcher). Only its filename
            // is saved, so the portable setting still works on another PC.
            using (var picker = new Forms.OpenFileDialog
            {
                Title = "Choose the actual game executable",
                Filter = "Game executable (*.exe)|*.exe",
                CheckFileExists = true,
                Multiselect = false,
                RestoreDirectory = true
            })
            {
                if (picker.ShowDialog() != Forms.DialogResult.OK) return;
                string name = GameRecognition.Normalize(picker.FileName);
                if (!GameRecognition.ValidCustomName(name)) return;
                settings.CustomGames.Add(name);
                nextGameCheck = 0;
                Save();
                Notify("Game added", name + " will activate Smart Gaming Mode when focused.");
            }
        }

        private void RefreshCustomGames()
        {
            removeGamesMenu.DropDownItems.Clear();
            var names = new System.Collections.Generic.List<string>(settings.CustomGames);
            names.Sort(StringComparer.OrdinalIgnoreCase);
            foreach (string name in names)
            {
                string selected = name;
                var item = new Forms.ToolStripMenuItem(selected);
                item.Click += delegate
                {
                    settings.CustomGames.Remove(selected);
                    gaming.Reset();
                    nextGameCheck = 0;
                    normalModeSince = Now;
                    ScheduleWalk();
                    Save();
                };
                removeGamesMenu.DropDownItems.Add(item);
            }
            removeGamesMenu.Enabled = names.Count > 0;
        }

        private void RefreshStartupItem()
        {
            try
            {
                StartupStatus status = startupRegistration.Status;
                startupItem.Checked = status == StartupStatus.CurrentCopy;
                startupItem.Enabled = true;
                startupItem.ToolTipText = status == StartupStatus.OtherCopy
                    ? "Another copy is registered. Click to start this copy with Windows."
                    : "Launch Sob7i Buddy when you sign in to this Windows account.";
            }
            catch (Exception)
            {
                // A restrictive Windows account must not prevent the portable app
                // from running. Disable just this option if the key cannot be read.
                startupItem.Checked = false;
                startupItem.Enabled = false;
                startupItem.ToolTipText = "Windows startup settings are unavailable.";
            }
        }

        private void ToggleWindowsStartup()
        {
            try
            {
                startupRegistration.SetEnabled(startupRegistration.Status != StartupStatus.CurrentCopy);
            }
            catch (Exception ex)
            {
                Notify("Windows startup", "Could not change the startup setting. " + ex.Message);
            }
        }

        private void RefreshMenu()
        {
            visibilityItem.Text = hidden ? "Show Sob7i" : "Hide Sob7i";
            pauseItem.Text = paused ? "Resume animation" : "Pause animation";
            pauseItem.Checked = paused;
            walkItem.Checked = settings.AutoWalk;
            smartGamingItem.Checked = settings.SmartGaming;
            clickThroughItem.Checked = settings.GamingClickThrough;
            mouseInteractionItem.Checked = settings.MouseInteraction;
            RefreshCustomGames();
            topItem.Checked = settings.Topmost;
            RefreshStartupItem();
            autoUpdateItem.Checked = settings.AutoUpdate;
            checkUpdateItem.Enabled = !updateRunning;
            checkUpdateItem.Text = updateRunning ? "Checking for updates..." : "Check for updates";
            installUpdateItem.Enabled = updateReady && !updateRunning;
            for (int i = 0; i < sizes.Length; i++) sizeItems[i].Checked = sizes[i] == settings.Height;
        }

        private void CheckUpdates(bool manual)
        {
            if (!updater.Configured)
            {
                if (manual) Notify("Updates", "This development build has no release signing key. Use the signed GitHub release for automatic updates.");
                return;
            }
            if (updateRunning) return;
            updateRunning = true;
            nextUpdateCheck = Now + 6 * 60 * 60;
            RefreshMenu();
            Task.Factory.StartNew(() => updater.CheckAndStage()).ContinueWith(task =>
            {
                if (app.Dispatcher.HasShutdownStarted) return;
                try
                {
                    app.Dispatcher.BeginInvoke(new Action(delegate
                    {
                        if (disposed) return;
                        updateRunning = false;
                        if (task.IsFaulted)
                        {
                            PortablePaths.Log(PortablePaths.Root, "Update check failed: " + task.Exception.GetBaseException().Message);
                            if (manual) Notify("Updates", "Could not check for a signed update. Try again later.");
                        }
                        else if (task.Result != null)
                        {
                            bool newlyReady = !updateReady;
                            updateReady = true;
                            if (newlyReady || manual) Notify("Update ready", "Version " + task.Result.Version.ToString(3)
                                + " downloaded and verified. Install on exit or choose Install update and restart.");
                        }
                        else if (manual) Notify("Updates", "Sob7i Buddy is up to date.");
                        RefreshMenu();
                    }));
                }
                catch (InvalidOperationException) { }
            });
        }

        private void Notify(string title, string message)
        {
            if (!disposed) tray.ShowBalloonTip(4000, title, message, Forms.ToolTipIcon.Info);
        }

        private void InstallNow()
        {
            if (!updateReady || updateRunning) return;
            Save();
            if (updater.LaunchInstaller(true)) Shutdown();
            else Notify("Update", "Could not start the update. Keep the portable folder writable and try again.");
        }

        private double Now { get { return clock.Elapsed.TotalSeconds; } }
        private void Save() { settings.Save(); }
        private void ShowMenu() { RefreshMenu(); menu.Show(Forms.Cursor.Position); }
        private void ScheduleWalk() { nextWalk = Now + random.Next(9, 22); }

        private Pose DropPose()
        {
            if (drop.Airborne) return Pose.Fall;
            if (drop.Landing) return drop.LandingElapsed < DropPhysics.ImpactDuration ? Pose.Land : Pose.Recover;
            return Pose.Idle;
        }

        private void BeginDrop(double vx, double vy)
        {
            walking = false;
            reaction = null;
            manualPose = null;
            drop.Begin(buddy.Left, buddy.Top, buddy.PhysicsBounds(), vx, vy);
            buddy.Left = drop.Left;
            buddy.Top = drop.Top;
            lastFrame = Now;
            if (!drop.Active) buddy.DockToFloor();
            buddy.Display(DropPose(), 0, direction, drop.VelocityX, drop.ImpactSpeed);
            if (timer != null) timer.Interval = drop.Active ? FallingTick : NormalTick;
            ScheduleWalk();
        }
        private void SetReaction(Pose pose, double duration) { reaction = pose; reactionStart = Now; reactionEnd = reactionStart + duration; walking = false; }
        private void React()
        {
            double now = Now;
            tapCount = now - lastTap < 1.0 ? tapCount + 1 : 1;
            lastTap = now;
            manualPose = null; paused = false;
            SetReaction(tapCount >= 3 ? Pose.Angry : Pose.Celebrate, tapCount >= 3 ? 3 : 1.4);
            ScheduleWalk();
        }

        private void ToggleVisibility()
        {
            hidden = !hidden;
            if (!hidden) buddy.ClampToCurrentScreen();
            UpdateVisibility();
            RefreshMenu();
        }

        private void ConfigureObs()
        {
            obsDialogOpen = true;
            HideReminder();
            try
            {
                using (var dialog = new ObsSettingsDialog(settings.Obs, readObsState()))
                    if (dialog.ShowDialog() == Forms.DialogResult.OK)
                    {
                        settings.Obs = dialog.Result;
                        obs.Configure(settings.Obs);
                        Save();
                    }
            }
            finally { obsDialogOpen = false; }
        }

        private void PollObs(double now)
        {
            ObsState next = readObsState();
            if (next == obsState) return;
            ObsState previous = obsState;
            obsState = next;
            if (!ObsOptions.IsLive(previous) && !ObsOptions.IsLive(next)) return;
            obsAnimationStart = now;
            walking = false; pointer.Reset();
            if (ObsOptions.IsLive(previous) && next == ObsState.Idle && buddy.IsVisible &&
                !paused && !manualPose.HasValue && !buddy.IsPressed && !drop.Active &&
                visibleReminder == null && gaming.State == GamingState.Normal)
                SetReaction(Pose.Wave, 1.6);
            if (!ObsOptions.IsLive(next)) ScheduleWalk();
        }

        private static Pose PointerPose(PointerMood mood)
        {
            if (mood == PointerMood.LookLeft) return Pose.LookLeft;
            if (mood == PointerMood.LookRight) return Pose.LookRight;
            if (mood == PointerMood.LookUp) return Pose.LookUp;
            if (mood == PointerMood.Startled) return Pose.Startled;
            if (mood == PointerMood.Wave) return Pose.Wave;
            return Pose.Idle;
        }

        private void ConfigureReminders()
        {
            reminderDialogOpen = true;
            HideReminder();
            try
            {
                using (var dialog = new ReminderSettingsDialog(settings.Reminders))
                    if (dialog.ShowDialog() == Forms.DialogResult.OK)
                    {
                        ApplyReminderSettings(dialog.Result);
                    }
            }
            finally { reminderDialogOpen = false; }
        }

        private void ApplyReminderSettings(System.Collections.Generic.List<ReminderDefinition> definitions)
        {
            settings.Reminders = definitions;
            reminders.Configure(definitions);
            lastReminderTick = Now;
            Save();
        }

        private bool CanPresentReminder(double idleSeconds)
        {
            return idleSeconds < SleepPolicy.IdleSeconds &&
                !(settings.SmartGaming && gaming.State == GamingState.Playing) &&
                obsState != ObsState.Live && buddy.IsVisible && !reminderDialogOpen && !obsDialogOpen && !buddy.IsPressed && !drop.Active;
        }

        private void HideReminder()
        {
            visibleReminder = null;
            if (reminderPopup != null && reminderPopup.IsVisible) reminderPopup.Hide();
        }

        private void DismissReminder(bool snooze)
        {
            reminders.Dismiss(snooze);
            HideReminder();
            ScheduleWalk();
            if (!snooze) SetReaction(Pose.Celebrate, 1.0);
        }

        private void PollReminders(double now, double idleSeconds)
        {
            // A long suspension never becomes a giant active-time increment.
            double elapsed = Math.Min(1.0, Math.Max(0, now - lastReminderTick));
            lastReminderTick = now;
            bool playing = settings.SmartGaming && gaming.State == GamingState.Playing;
            bool userHere = idleSeconds < SleepPolicy.IdleSeconds;
            bool count = userHere || playing || obsState == ObsState.Live;
            // Moods and animation pause are visual options, not a reminder mute.
            bool present = CanPresentReminder(idleSeconds);
            ReminderDefinition next = reminders.Advance(elapsed, count, present);
            if (next == null)
            {
                if (visibleReminder != null) HideReminder();
                return;
            }
            if (visibleReminder != next || reminderPopup == null || !reminderPopup.IsVisible)
            {
                visibleReminder = next;
                reminderAnimationStart = now;
                walking = false;
                reaction = null;
                if (reminderPopup == null)
                {
                    reminderPopup = new ReminderPopup();
                    reminderPopup.Dismissed += DismissReminder;
                }
                reminderPopup.Present(next, buddy);
            }
        }

        private void UpdateVisibility()
        {
            bool visible = !hidden;
            if (visible && !buddy.IsVisible) { buddy.Show(); buddy.DockToFloor(); ScheduleWalk(); }
            else if (!visible && buddy.IsVisible)
            {
                walking = false;
                HideReminder();
                buddy.Hide();
                drop.Cancel();
                if (timer != null) timer.Interval = NormalTick;
            }
        }

        private void ApplyGamingObservation(double now, GameProcess foreground, bool trackedGameRunning)
        {
            GamingState before = gaming.State;
            GamingState after = gaming.Observe(now, foreground, trackedGameRunning, settings.CustomGames);
            if (before != after)
            {
                gameAnimationStart = now;
                pointer.Reset();
                if (after == GamingState.Playing) reaction = null;
                walking = false;
                if (after == GamingState.Normal)
                {
                    normalModeSince = now;
                    ScheduleWalk();
                }
            }
        }

        private void PollGaming(double now)
        {
            if (now < nextGameCheck) return;
            nextGameCheck = now + 0.5;
            if (!settings.SmartGaming)
            {
                if (gaming.State != GamingState.Normal)
                {
                    gaming.Reset();
                    normalModeSince = now;
                    ScheduleWalk();
                }
                return;
            }
            GameProcess foreground = Native.ForegroundProcess(buddy.Handle);
            ApplyGamingObservation(now, foreground, Native.GameStillRunning(gaming.CurrentGame));
        }

        private void Tick(object sender, EventArgs e)
        {
            double now = Now, dt = Math.Min(0.12, Math.Max(0, now - lastFrame));
            lastFrame = now;
            if (settings.AutoUpdate && updater.Configured && !updateRunning && now >= nextUpdateCheck)
                CheckUpdates(false);
            // Track games even if the user manually hid the buddy. A screen-
            // filling game is not a reason to hide the mascot automatically.
            PollGaming(now);
            PollObs(now);
            IntPtr focusedGame = settings.SmartGaming && gaming.State == GamingState.Playing && gaming.CurrentGame != null
                ? findGameForeground(gaming.CurrentGame.Id) : IntPtr.Zero;
            buddy.SetClickThrough(settings.GamingClickThrough && buddy.IsVisible && focusedGame != IntPtr.Zero);
            if (now >= nextGameLayerCheck)
            {
                nextGameLayerCheck = now + 0.75;
                if (settings.Topmost && buddy.IsVisible && !menu.Visible && !reminderDialogOpen && !obsDialogOpen)
                    Native.KeepAboveWindow(buddy.Handle, focusedGame);
            }
            double idleSeconds = readSystemIdleSeconds();
            PollReminders(now, idleSeconds);
            if (!buddy.IsVisible) { pointer.Reset(); return; }
            bool canInteract = settings.MouseInteraction && !paused && !manualPose.HasValue && !walking &&
                (!reaction.HasValue || now >= reactionEnd) && visibleReminder == null &&
                gaming.State == GamingState.Normal && !ObsOptions.IsLive(obsState) && !buddy.IsPressed && !drop.Active &&
                !menu.Visible && !reminderDialogOpen && !obsDialogOpen && idleSeconds < SleepPolicy.IdleSeconds;
            Point cursor = canInteract ? readPointer() : new Point();
            var pointerMood = pointer.Observe(now, cursor.X - (buddy.Left + buddy.Width / 2),
                cursor.Y - (buddy.Top + buddy.Height - settings.Height * 0.72), settings.Height, canInteract);
            TimeSpan interval = drop.Active || buddy.IsDragging ? FallingTick : walking ? WalkingTick : NormalTick;
            if (timer.Interval != interval) timer.Interval = interval;
            Pose pose = Pose.Idle;
            // Dragging and gravity take precedence over moods and animation pause.
            if (buddy.IsDragging) pose = Pose.Drag;
            else if (buddy.IsPressed) { walking = false; pose = drop.Active ? DropPose() : (reaction ?? Pose.Idle); }
            else if (drop.Active)
            {
                drop.Step(dt, buddy.PhysicsBounds());
                buddy.Left = drop.Left;
                buddy.Top = drop.Top;
                pose = DropPose();
                if (!drop.Active)
                {
                    buddy.DockToFloor();
                    timer.Interval = NormalTick;
                    ScheduleWalk();
                }
            }
            else if (paused) pose = manualPose ?? Pose.Idle;
            else if (reaction.HasValue && now < reactionEnd) pose = reaction.Value;
            else if (visibleReminder != null)
            {
                walking = false;
                pose = visibleReminder.Kind == ReminderKind.Water ? Pose.Water :
                    visibleReminder.Kind == ReminderKind.Stretch ? Pose.Stretch : Pose.Idle;
            }
            else if (manualPose.HasValue) { reaction = null; pose = manualPose.Value; }
            else if (settings.SmartGaming && gaming.State != GamingState.Normal)
            {
                walking = false;
                reaction = null;
                pose = gaming.State == GamingState.Break ? Pose.Snack :
                    ObsOptions.IsLive(obsState) ? Pose.StreamGaming : Pose.Gaming;
            }
            else if (ObsOptions.IsLive(obsState))
            {
                walking = false;
                reaction = null;
                pose = obsState == ObsState.Break ? Pose.Snack : Pose.Streaming;
            }
            else if (SleepPolicy.ShouldSleep(now, idleSeconds, normalModeSince))
            {
                walking = false;
                nextWalk = Math.Max(nextWalk, now + 2.0);
                pose = Pose.Sleep;
            }
            else if (pointerMood != PointerMood.None)
            {
                walking = false;
                nextWalk = Math.Max(nextWalk, now + 1.0);
                pose = PointerPose(pointerMood);
            }
            else
            {
                reaction = null;
                if (walking && (!settings.AutoWalk || now >= walkEnd)) { walking = false; ScheduleWalk(); }
                if (!walking && settings.AutoWalk && now >= nextWalk)
                {
                    walking = true; walkEnd = now + random.Next(2, 6);
                    walkDistance = 0;
                    direction = random.Next(2) == 0 ? -1 : 1;
                }
                if (walking)
                {
                    Rect area = buddy.AreaAtCurrentPosition();
                    double maxLeft = Math.Max(area.Left, area.Right - buddy.Width);
                    double previous = buddy.Left;
                    double next = previous + direction * WalkAnimation.Speed(settings.Height) * dt;
                    // Turn once at a monitor edge, and keep facing the new travel
                    // direction throughout the stride; never alternate mirrors.
                    if (next < area.Left || next > maxLeft)
                    {
                        direction *= -1;
                        next = Math.Max(area.Left, Math.Min(maxLeft, previous + direction * WalkAnimation.Speed(settings.Height) * dt));
                    }
                    buddy.Left = next;
                    walkDistance += Math.Abs(next - previous);
                    pose = Pose.Walk;
                }
            }
            // Keep feet docked even if Windows moves/resizes the taskbar.
            // Do not snap while held or in flight.
            if (!buddy.IsPressed && !drop.Active)
            {
                double floor = buddy.FloorTop;
                if (Math.Abs(buddy.Top - floor) > 0.5) buddy.DockToFloor();
            }
            double phase = paused && !buddy.IsDragging && !drop.Active
                ? 0 : (pose == Pose.Celebrate ? Math.Max(0, now - reactionStart) : now);
            if ((pose == Pose.Gaming || pose == Pose.Snack || pose == Pose.StreamGaming) && !paused)
                phase = Math.Max(0, now - (gaming.State == GamingState.Normal ? obsAnimationStart : gameAnimationStart));
            if (pose == Pose.Streaming) phase = Math.Max(0, now - obsAnimationStart);
            if (pose == Pose.Startled || pose == Pose.Wave)
                phase = Math.Max(0, now - (reaction.HasValue && now < reactionEnd ? reactionStart : pointer.ReactionStart));
            if ((pose == Pose.Water || pose == Pose.Stretch) && !paused)
                phase = Math.Max(0, now - (visibleReminder != null ? reminderAnimationStart : gameAnimationStart));
            if (pose == Pose.Walk) phase = WalkAnimation.Phase(walkDistance, settings.Height);
            if (pose == Pose.Fall) phase = drop.AirElapsed;
            if (pose == Pose.Land || pose == Pose.Recover) phase = drop.LandingElapsed;
            buddy.Display(pose, phase, direction,
                pose == Pose.Drag ? buddy.DragVelocityX : drop.VelocityX, drop.ImpactSpeed);
        }

        private void Exit()
        {
            Save();
            if (settings.AutoUpdate && !updateRunning) updater.LaunchInstaller(false);
            Shutdown();
        }

        private void Shutdown()
        {
            timer.Stop();
            obs.Dispose();
            tray.Visible = false;
            if (reminderPopup != null) { reminderPopup.Close(); reminderPopup = null; }
            buddy.Close();
            app.Shutdown();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            obs.Dispose();
            timer.Stop();
            if (reminderPopup != null && !app.Dispatcher.HasShutdownStarted)
                reminderPopup.Close();
            tray.Visible = false; tray.Dispose(); menu.Dispose(); icon.Dispose();
        }
    }
}
