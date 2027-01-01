using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forms = System.Windows.Forms;

namespace Sob7iBuddy
{
    internal sealed class BuddyWindow : Window
    {
        private readonly SpriteLibrary sprites;
        private readonly Image character;
        private readonly ScaleTransform scale = new ScaleTransform(1, 1);
        private readonly RotateTransform rotation = new RotateTransform();
        private readonly TranslateTransform shift = new TranslateTransform();
        private Pose? displayed;
        private BitmapSource displayedFrame;
        private Point downCursor, downWindow;
        private readonly Stopwatch pointerClock = Stopwatch.StartNew();
        private readonly ThrowTracker throwTracker = new ThrowTracker();
        private bool pressed, dragging, clickThrough;
        private int spriteHeight;

        public event Action DragStarted;
        public event Action<double, double> DragEnded;
        public double DragVelocityX { get { return throwTracker.VelocityX; } }
        public event Action Tapped;
        public event Action MenuRequested;
        public bool IsDragging { get { return dragging; } }
        public bool IsPressed { get { return pressed; } }
        public bool ClickThrough { get { return clickThrough; } }
        public void SetClickThrough(bool enabled)
        {
            if (clickThrough == enabled || (enabled && pressed)) return;
            clickThrough = Native.SetClickThrough(Handle, enabled);
        }
        public Point PointerPosition() { return CursorDip(); }
        public IntPtr Handle { get { return new WindowInteropHelper(this).Handle; } }

        public BuddyWindow(SpriteLibrary library, BuddySettings options)
        {
            sprites = library;
            Title = "Sob7i Buddy";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = options.Topmost;
            Focusable = false;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Cursor = Cursors.Hand;

            var transforms = new TransformGroup();
            transforms.Children.Add(scale);
            transforms.Children.Add(rotation);
            transforms.Children.Add(shift);
            character = new Image
            {
                Stretch = Stretch.Uniform,
                StretchDirection = StretchDirection.Both,
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Center,
                RenderTransformOrigin = new Point(0.5, 1),
                RenderTransform = transforms,
                SnapsToDevicePixels = true
            };
            RenderOptions.SetBitmapScalingMode(character, BitmapScalingMode.HighQuality);
            var root = new Grid { ClipToBounds = false };
            root.Children.Add(character);
            Content = root;
            SetSize(options.Height);
            Display(Pose.Idle, 0, 1);
            SourceInitialized += delegate { Native.ConfigureToolWindow(this); };
            MouseLeftButtonDown += OnMouseDown;
            MouseMove += OnMouseMove;
            MouseLeftButtonUp += OnMouseUp;
            LostMouseCapture += delegate { FinishPointer(false); };
            MouseRightButtonUp += delegate(object sender, MouseButtonEventArgs e)
            {
                if (clickThrough) return;
                e.Handled = true;
                if (MenuRequested != null) MenuRequested();
            };
        }

        public void SetSize(int height)
        {
            if (spriteHeight != 0 && !double.IsNaN(Top)) Top += spriteHeight - height;
            spriteHeight = height;
            // Extra space for the comic in-air rocking without clipping arms/hair.
            Width = height * 1.75;
            Height = height + Math.Max(22, Math.Ceiling(height * 0.18));
            if (displayed.HasValue && displayedFrame != null) FitSprite(displayed.Value, displayedFrame);
            if (IsLoaded) ClampToCurrentScreen();
        }

        public void Display(Pose pose, double phase, int direction, double motionX = 0, double impactSpeed = 0)
        {
            BitmapSource frame = sprites.Frame(pose, phase);
            if (displayed != pose || displayedFrame != frame)
            {
                character.Source = frame;
                FitSprite(pose, frame);
                displayedFrame = frame;
                displayed = pose;
            }
            bool walking = pose == Pose.Walk;
            bool flip = walking && direction < 0;
            double sx = flip ? -1 : 1, sy = 1, angle = 0, offset = 0;
            if (pose == Pose.Idle || pose == Pose.Sleep || pose == Pose.Gaming || pose == Pose.Snack)
                sy = 1 + 0.018 * Math.Sin(phase * 2.5);
            if (pose == Pose.Gaming || pose == Pose.StreamGaming)
            {
                // Subtle concentration motion with feet still planted.
                angle = 1.4 * Math.Sin(phase * 4.0);
                sy = 1 + 0.015 * Math.Sin(phase * 3.5);
            }
            if (pose == Pose.Snack)
            {
                // The four drawings do the reach/bite/chew. A tiny final
                // squash gives the chewing frame some continuous movement.
                if (GamingSession.SnackFrame(phase) == 3)
                    sy = 1 + 0.012 * Math.Sin(phase * 19);
            }
            if (pose == Pose.LookLeft || pose == Pose.LookRight || pose == Pose.LookUp || pose == Pose.Streaming || pose == Pose.Wave)
                sy = 1 + 0.012 * Math.Sin(phase * 3.0);
            if (pose == Pose.Startled)
            {
                double surprise = Math.Exp(-4.0 * Math.Max(0, phase)) * Math.Cos(phase * 16.0);
                sx = 1 + 0.05 * surprise;
                sy = 1 - 0.04 * surprise;
            }
            if (pose == Pose.Water) sy = 1 + 0.012 * Math.Sin(phase * 3.0);
            if (pose == Pose.Stretch)
            {
                sy = 1 + 0.025 * Math.Sin(phase * 1.7);
                sx = ReminderAnimation.Frame(ReminderKind.Stretch, phase) == 1 && ((int)(phase / 3.6) % 2 == 1) ? -1 : 1;
            }
            if (pose == Pose.Celebrate)
            {
                offset = -Math.Min(11.0, spriteHeight * 0.065) * SpriteLibrary.CheerLift(phase);
            }
            if (pose == Pose.Angry) angle = 2 * Math.Sin(phase * 25);
            if (pose == Pose.Drag) angle = Math.Max(-13, Math.Min(13, motionX / 110)) + 2 * Math.Sin(phase * 7);
            if (pose == Pose.Fall)
            {
                angle = FallAnimation.AirAngle(phase, motionX);
                // Squash/stretch and rocking are continuous between sprite frames.
                double stretch = 0.05 * Math.Sin(phase * 2 * Math.PI / 0.52);
                sx = 1 - stretch;
                sy = 1 + stretch;
            }
            if (pose == Pose.Land)
            {
                double squash = FallAnimation.ImpactSquash(phase, impactSpeed);
                sx = 1 + 0.17 * squash;
                sy = 1 - 0.17 * squash;
            }
            if (pose == Pose.Recover)
            {
                double t = Math.Max(0, phase - DropPhysics.ImpactDuration);
                double wobble = Math.Exp(-4.5 * t) * Math.Sin(t * 20);
                sx = 1 + 0.06 * wobble;
                sy = 1 - 0.03 * wobble;
            }
            scale.ScaleX = sx; scale.ScaleY = sy;
            rotation.Angle = angle; shift.Y = offset;
        }

        // Set the rendered image box to its real aspect ratio and bottom-align
        // it. This avoids vertical letterboxing causing floating feet on the
        // taskbar when a wide pose is selected.
        private void FitSprite(Pose pose, BitmapSource bitmap)
        {
            double targetHeight = spriteHeight * ((pose == Pose.Sleep || pose == Pose.Gaming || pose == Pose.Snack || pose == Pose.StreamGaming) ? 0.72 : pose == Pose.Stretch ? 1.07 : 1);
            double aspect = (double)bitmap.PixelWidth / bitmap.PixelHeight;
            double actualHeight = Math.Min(targetHeight, (Width - 12) / aspect);
            character.Width = actualHeight * aspect;
            character.Height = actualHeight;
        }

        public double FloorTop
        {
            get
            {
                var area = AreaAtCurrentPosition();
                return Math.Max(area.Top, area.Bottom - Height);
            }
        }

        public DropBounds PhysicsBounds()
        {
            Rect area = AreaAtCurrentPosition();
            return new DropBounds(area.Left, Math.Max(area.Left, area.Right - Width),
                area.Top, Math.Max(area.Top, area.Bottom - Height));
        }

        public void DockToFloor()
        {
            ClampToCurrentScreen();
            Top = FloorTop;
        }

        public void ResetPosition()
        {
            var area = ToDip(Forms.Screen.PrimaryScreen.WorkingArea);
            Left = area.Right - Width - 24;
            Top = Math.Max(area.Top, area.Bottom - Height);
            Clamp(area);
        }

        public Rect AreaAtCurrentPosition()
        {
            var dip = new Point(Left + Width / 2, Top + Height / 2);
            var m = DeviceTransform(false);
            Point px = m.Transform(dip);
            return ToDip(Forms.Screen.FromPoint(new System.Drawing.Point((int)px.X, (int)px.Y)).WorkingArea);
        }

        public void ClampToCurrentScreen() { Clamp(AreaAtCurrentPosition()); }

        private void Clamp(Rect area)
        {
            Left = Math.Max(area.Left, Math.Min(Left, Math.Max(area.Left, area.Right - Width)));
            Top = Math.Max(area.Top, Math.Min(Top, Math.Max(area.Top, area.Bottom - Height)));
        }

        private Rect ToDip(System.Drawing.Rectangle rectangle)
        {
            var m = DeviceTransform(true);
            Point a = m.Transform(new Point(rectangle.Left, rectangle.Top));
            Point b = m.Transform(new Point(rectangle.Right, rectangle.Bottom));
            return new Rect(a, b);
        }

        private Matrix DeviceTransform(bool toDip)
        {
            var source = PresentationSource.FromVisual(this);
            if (source == null || source.CompositionTarget == null) return Matrix.Identity;
            return toDip ? source.CompositionTarget.TransformFromDevice : source.CompositionTarget.TransformToDevice;
        }

        private Point CursorDip()
        {
            var cursor = Forms.Cursor.Position;
            return DeviceTransform(true).Transform(new Point(cursor.X, cursor.Y));
        }

        private void OnMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (pressed || clickThrough) return;
            pressed = true;
            dragging = false;
            downCursor = CursorDip();
            throwTracker.Reset(pointerClock.Elapsed.TotalSeconds, downCursor.X, downCursor.Y);
            downWindow = new Point(Left, Top);
            if (!CaptureMouse()) { pressed = false; return; }
            e.Handled = true;
        }

        private void OnMouseMove(object sender, MouseEventArgs e)
        {
            if (!pressed) return;
            if (e.LeftButton != MouseButtonState.Pressed) { FinishPointer(false); return; }
            UpdatePointerPosition(CursorDip());
        }

        // Reuse the final mouse-up coordinate: fast lift/release may occur
        // before Windows delivers another mouse-move event.
        private void UpdatePointerPosition(Point cursor)
        {
            throwTracker.Add(pointerClock.Elapsed.TotalSeconds, cursor.X, cursor.Y);
            Vector delta = cursor - downCursor;
            if (!dragging && delta.Length >= 5)
            {
                dragging = true;
                if (DragStarted != null) DragStarted();
            }
            if (dragging)
            {
                Left = downWindow.X + delta.X;
                Top = downWindow.Y + delta.Y;
                // Keep the whole mascot within the pointer's monitor as it is
                // held, including grabs all the way to the top of the screen.
                Clamp(ToDip(Forms.Screen.FromPoint(Forms.Cursor.Position).WorkingArea));
            }
        }

        private void OnMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!pressed) return;
            UpdatePointerPosition(CursorDip());
            FinishPointer(true);
            e.Handled = true;
        }

        private void FinishPointer(bool allowTap)
        {
            if (!pressed) return;
            bool wasDragging = dragging;
            pressed = false; dragging = false;
            if (IsMouseCaptured) ReleaseMouseCapture();
            if (wasDragging)
            {
                // Anchor to the monitor where the pointer releases the buddy,
                // including when crossing monitors or releasing over the taskbar.
                var screen = Forms.Screen.FromPoint(Forms.Cursor.Position);
                Clamp(ToDip(screen.WorkingArea));
                Point cursor = CursorDip();
                throwTracker.Add(pointerClock.Elapsed.TotalSeconds, cursor.X, cursor.Y);
                // A lost capture is not an intentional throw.
                double vx = allowTap ? throwTracker.VelocityX : 0;
                double vy = allowTap ? throwTracker.VelocityY : 0;
                if (DragEnded != null) DragEnded(vx, vy);
            }
            else if (allowTap && Tapped != null) Tapped();
        }
    }
}
