using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Sob7iBuddy
{
    internal sealed class ReminderPopup : Window
    {
        private readonly TextBlock message, heading;
        public event Action<bool> Dismissed;

        private static SolidColorBrush Brush(byte r, byte g, byte b)
        {
            return new SolidColorBrush(Color.FromRgb(r, g, b));
        }

        public ReminderPopup()
        {
            Title = "Sob7i reminder";
            Width = 290; SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.Manual;
            WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true; Background = Brushes.Transparent;
            ShowActivated = false; ShowInTaskbar = false;
            Focusable = false; Topmost = true;
            SourceInitialized += delegate { Native.ConfigureToolWindow(this); };

            var border = new Border { Background = Brush(25,35,49), BorderBrush = Brush(92,147,188),
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(11), Padding = new Thickness(14) };
            var body = new StackPanel();
            heading = new TextBlock { Foreground = Brush(125,202,247), FontSize = 12, FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0,0,0,6) };
            message = new TextBlock { Foreground = Brushes.White, FontSize = 16, FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap, MaxHeight = 85 };
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0,12,0,0) };
            var snooze = new Button { Content = "Snooze 5 min", Padding = new Thickness(10,6,10,6),
                Margin = new Thickness(0,0,7,0), Background = Brush(47,59,74), Foreground = Brushes.White,
                BorderBrush = Brush(65,82,102), Focusable = false };
            var done = new Button { Content = "Done", Padding = new Thickness(14,6,14,6),
                Background = Brush(125,202,247), Foreground = Brush(19,37,52), BorderBrush = Brush(125,202,247), Focusable = false };
            snooze.Click += delegate { if (Dismissed != null) Dismissed(true); };
            done.Click += delegate { if (Dismissed != null) Dismissed(false); };
            row.Children.Add(snooze); row.Children.Add(done);
            body.Children.Add(heading); body.Children.Add(message); body.Children.Add(row);
            border.Child = body; Content = border;
        }

        public void Present(ReminderDefinition definition, BuddyWindow buddy)
        {
            heading.Text = definition.Kind == ReminderKind.Water ? "Water break" :
                definition.Kind == ReminderKind.Stretch ? "Stretch break" : "Reminder";
            message.Text = definition.Message;
            // A due notification must remain visible above normal application windows.
            Topmost = true;
            if (!IsVisible) Show();
            UpdateLayout();
            Rect area = buddy.AreaAtCurrentPosition();
            Left = Math.Max(area.Left, Math.Min(area.Right - ActualWidth, buddy.Left+(buddy.Width-ActualWidth)/2));
            Top = Math.Max(area.Top, Math.Min(area.Bottom-ActualHeight, buddy.Top-ActualHeight+12));
        }
    }
}
