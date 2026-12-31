using System;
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
        private bool pressed, dragging;
        private int spriteHeight;

        public event Action DragStarted;
        public event Action DragEnded;
        public event Action Tapped;
        public event Action MenuRequested;
        public bool IsDragging { get { return dragging; } }
        public bool IsPressed { get { return pressed; } }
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
                e.Handled = true;
                if (MenuRequested != null) MenuRequested();
            };
        }

        public void SetSize(int height)
        {
            if (spriteHeight != 0 && !double.IsNaN(Top)) Top += spriteHeight - height;
            spriteHeight = height;
            Width = height * 1.10;
            Height = height + 22;
            if (displayed.HasValue && displayedFrame != null) FitSprite(displayed.Value, displayedFrame);
            if (IsLoaded) ClampToCurrentScreen();
        }

        public void Display(Pose pose, double phase, int direction)
        {
            BitmapSource frame = sprites.Frame(pose, phase);
            if (displayed != pose || displayedFrame != frame)
            {
                character.Source = frame;
                FitSprite(pose, frame);
                displayedFrame = frame;
                displayed = pose;
            }
            bool walking = pose == Pose.WalkA || pose == Pose.WalkB;
            bool flip = walking && ((pose == Pose.WalkA && direction > 0) || (pose == Pose.WalkB && direction < 0));
            double sx = flip ? -1 : 1, sy = 1, angle = 0, offset = 0;
            if (pose == Pose.Idle || pose == Pose.Sleep || pose == Pose.Gaming)
                sy = 1 + 0.018 * Math.Sin(phase * 2.5);
            if (walking) offset = -3 * Math.Abs(Math.Sin(phase * 12));
            if (pose == Pose.Celebrate)
            {
                offset = -Math.Min(11.0, spriteHeight * 0.065) * SpriteLibrary.CheerLift(phase);
            }
            if (pose == Pose.Angry) angle = 2 * Math.Sin(phase * 25);
            if (pose == Pose.Drag) angle = 5 * Math.Sin(phase * 7);
            scale.ScaleX = sx; scale.ScaleY = sy;
            rotation.Angle = angle; shift.Y = offset;
        }

        // Set the rendered image box to its real aspect ratio and bottom-align
        // it. This avoids vertical letterboxing causing floating feet on the
        // taskbar when a wide pose is selected.
        private void FitSprite(Pose pose, BitmapSource bitmap)
        {
            double targetHeight = spriteHeight * ((pose == Pose.Sleep || pose == Pose.Gaming) ? 0.72 : 1);
            double aspect = (double)bitmap.PixelWidth / bitmap.PixelHeight;
            double actualHeight = Math.Min(targetHeight, (Width - 10) / aspect);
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
            if (pressed) return;
            pressed = true;
            dragging = false;
            downCursor = CursorDip();
            downWindow = new Point(Left, Top);
            if (!CaptureMouse()) { pressed = false; return; }
            e.Handled = true;
        }

        private void OnMouseMove(object sender, MouseEventArgs e)
        {
            if (!pressed) return;
            if (e.LeftButton != MouseButtonState.Pressed) { FinishPointer(false); return; }
            Vector delta = CursorDip() - downCursor;
            if (!dragging && delta.Length >= 5)
            {
                dragging = true;
                if (DragStarted != null) DragStarted();
            }
            if (dragging)
            {
                Left = downWindow.X + delta.X;
                Top = downWindow.Y + delta.Y;
            }
        }

        private void OnMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!pressed) return;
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
                if (DragEnded != null) DragEnded();
            }
            else if (allowTap && Tapped != null) Tapped();
        }
    }
}
