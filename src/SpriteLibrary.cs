using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Sob7iBuddy
{
    internal enum Pose { Idle, Walk, Sleep, Drag, Angry, Gaming, Celebrate, Fall, Land, Recover, Snack, Water, Stretch, GamingWater }

    internal sealed class SpriteLibrary
    {
        private readonly Dictionary<Pose, BitmapSource> sprites = new Dictionary<Pose, BitmapSource>();
        private readonly BitmapSource celebrateHigh;
        private readonly BitmapSource[] airFrames, walkFrames;
        private readonly BitmapSource[] snackFrames;
        private readonly BitmapSource[] waterFrames, stretchFrames, gamingWaterFrames;

        public SpriteLibrary()
        {
            sprites[Pose.Idle] = Trim(Load("Sob7iBuddy.Assets.idle.png"));
            BitmapSource sheet = Load("Sob7iBuddy.Assets.poses.png");
            Pose[] order = { Pose.Sleep, Pose.Drag, Pose.Angry, Pose.Gaming };
            for (int i = 2; i < 6; i++)
            {
                int x0 = sheet.PixelWidth * (i % 3) / 3;
                int x1 = sheet.PixelWidth * ((i % 3) + 1) / 3;
                int y0 = sheet.PixelHeight * (i / 3) / 2;
                int y1 = sheet.PixelHeight * ((i / 3) + 1) / 2;
                sprites[order[i-2]] = Trim(new CroppedBitmap(sheet, new Int32Rect(x0, y0, x1 - x0, y1 - y0)));
            }
            walkFrames = LoadWalkFrames();
            sprites[Pose.Walk] = walkFrames[0];
            // Preserve a common crop and baseline for both cheer frames so the
            // mascot does not shrink or jump when the fists change position.
            BitmapSource cheerSheet = Load("Sob7iBuddy.Assets.celebrate.png");
            int frameWidth = cheerSheet.PixelWidth / 2;
            var low = new CroppedBitmap(cheerSheet, new Int32Rect(0, 0, frameWidth, cheerSheet.PixelHeight));
            var high = new CroppedBitmap(cheerSheet, new Int32Rect(frameWidth, 0, frameWidth, cheerSheet.PixelHeight));
            Int32Rect a = OpaqueBounds(low);
            Int32Rect b = OpaqueBounds(high);
            int left = Math.Min(a.X, b.X);
            int top = Math.Min(a.Y, b.Y);
            int right = Math.Max(a.X + a.Width, b.X + b.Width);
            int bottom = Math.Max(a.Y + a.Height, b.Y + b.Height);
            var shared = new Int32Rect(left, top, right-left, bottom-top);
            sprites[Pose.Celebrate] = Crop(low, shared);
            celebrateHigh = Crop(high, shared);
            // Landing and recovery share the original canvas/baseline so
            // the crouch stays shorter and both poses keep their feet grounded.
            BitmapSource physics = Load("Sob7iBuddy.Assets.physics.png");
            int pw = physics.PixelWidth / 2, ph = physics.PixelHeight / 2;
            var frames = new BitmapSource[4];
            int pl = pw, pt = ph, pr = 0, pb = 0;
            for (int i = 0; i < frames.Length; i++)
            {
                frames[i] = new CroppedBitmap(physics, new Int32Rect(
                    (i % 2) * pw, (i / 2) * ph, pw, ph));
                Int32Rect bounds = OpaqueBounds(frames[i]);
                pl = Math.Min(pl, bounds.X); pt = Math.Min(pt, bounds.Y);
                pr = Math.Max(pr, bounds.X + bounds.Width);
                pb = Math.Max(pb, bounds.Y + bounds.Height);
            }
            Int32Rect physicsCrop = new Int32Rect(pl, pt, pr - pl, pb - pt);
            sprites[Pose.Land] = Crop(frames[2], physicsCrop);
            sprites[Pose.Recover] = Crop(frames[3], physicsCrop);
            airFrames = LoadAirFrames();
            sprites[Pose.Fall] = airFrames[0];
            snackFrames = LoadSnackFrames();
            sprites[Pose.Snack] = snackFrames[0];
            BitmapSource reminderSheet = Load("Sob7iBuddy.Assets.reminders.png");
            waterFrames = LoadReminderPair(reminderSheet, false);
            stretchFrames = LoadReminderPair(reminderSheet, true);
            sprites[Pose.Water] = waterFrames[0];
            sprites[Pose.Stretch] = stretchFrames[0];
            gamingWaterFrames = LoadGamingWaterFrames();
            sprites[Pose.GamingWater] = gamingWaterFrames[0];
        }

        public BitmapSource this[Pose pose] { get { return sprites[pose]; } }

        // A complete cheer takes 0.4s: fists up, then back down.
        public static double CheerLift(double phase)
        {
            return (1.0 - Math.Cos(Math.Max(0, phase) * 2.0 * Math.PI * 2.5)) / 2.0;
        }

        public BitmapSource Frame(Pose pose, double phase)
        {
            if (pose == Pose.Walk) return walkFrames[WalkAnimation.FrameIndex(phase)];
            if (pose == Pose.Celebrate && CheerLift(phase) >= 0.5) return celebrateHigh;
            if (pose == Pose.Fall) return airFrames[FallAnimation.FrameIndex(phase)];
            if (pose == Pose.Snack) return snackFrames[GamingSession.SnackFrame(phase)];
            if (pose == Pose.Water) return waterFrames[ReminderAnimation.Frame(ReminderKind.Water, phase)];
            if (pose == Pose.Stretch) return stretchFrames[ReminderAnimation.Frame(ReminderKind.Stretch, phase)];
            if (pose == Pose.GamingWater) return gamingWaterFrames[GamingWaterAnimation.Frame(phase)];
            return sprites[pose];
        }

        private static BitmapSource[] LoadWalkFrames()
        {
            BitmapSource sheet = Load("Sob7iBuddy.Assets.walk.png");
            int cellWidth = sheet.PixelWidth / 4, cellHeight = sheet.PixelHeight / 2;
            var frames = new BitmapSource[WalkAnimation.FrameCount];
            var bounds = new Int32Rect[frames.Length];
            int left = cellWidth, right = 0, height = 0;
            for (int i = 0; i < frames.Length; i++)
            {
                frames[i] = new CroppedBitmap(sheet, new Int32Rect(i % 4 * cellWidth,
                    i / 4 * cellHeight, cellWidth, cellHeight));
                bounds[i] = OpaqueBounds(frames[i]);
                left = Math.Min(left, bounds[i].X);
                right = Math.Max(right, bounds[i].X + bounds[i].Width);
                height = Math.Max(height, bounds[i].Height);
            }
            // Retain the original horizontal registration (head/torso center),
            // and align the lowest shoe across every frame. No per-frame resize,
            // flip, or vertical translation to create artificial bobbing.
            int width = right - left;
            var result = new BitmapSource[frames.Length];
            for (int i = 0; i < frames.Length; i++)
            {
                BitmapSource sprite = Crop(frames[i], new Int32Rect(left, bounds[i].Y, width, bounds[i].Height));
                var drawing = new DrawingVisual();
                using (DrawingContext dc = drawing.RenderOpen())
                    dc.DrawImage(sprite, new Rect(0, height - sprite.PixelHeight, width, sprite.PixelHeight));
                var canvas = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
                canvas.Render(drawing);
                canvas.Freeze();
                result[i] = canvas;
            }
            return result;
        }

        private static BitmapSource[] LoadAirFrames()
        {
            BitmapSource sheet = Load("Sob7iBuddy.Assets.airborne.png");
            // The four original illustrations have a clean row gutter at y=628
            // (out of 1247). Use that gutter rather than cutting off a shoe.
            int midX = sheet.PixelWidth / 2;
            int midY = 628;
            var trimmed = new BitmapSource[FallAnimation.FrameCount];
            int w = 0, h = 0;
            for (int i = 0; i < trimmed.Length; i++)
            {
                int x = i % 2 == 0 ? 0 : midX;
                int y = i / 2 == 0 ? 0 : midY;
                int width = i % 2 == 0 ? midX : sheet.PixelWidth - midX;
                int height = i / 2 == 0 ? midY : sheet.PixelHeight - midY;
                trimmed[i] = Trim(new CroppedBitmap(sheet, new Int32Rect(x, y, width, height)));
                w = Math.Max(w, trimmed[i].PixelWidth);
                h = Math.Max(h, trimmed[i].PixelHeight);
            }

            // Normalize onto an identically sized transparent canvas without
            // rescaling each drawing. The tucked-knee frame therefore remains
            // compact and the longer frames do not jitter in size or center.
            var result = new BitmapSource[trimmed.Length];
            for (int i = 0; i < result.Length; i++)
            {
                BitmapSource sprite = trimmed[i];
                var drawing = new DrawingVisual();
                using (DrawingContext dc = drawing.RenderOpen())
                    dc.DrawImage(sprite, new Rect((w - sprite.PixelWidth) / 2.0,
                        (h - sprite.PixelHeight) / 2.0, sprite.PixelWidth, sprite.PixelHeight));
                var canvas = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                canvas.Render(drawing);
                canvas.Freeze();
                result[i] = canvas;
            }
            return result;
        }

        private static BitmapSource[] LoadSnackFrames()
        {
            BitmapSource sheet = Load("Sob7iBuddy.Assets.snack.png");
            var trimmed = new BitmapSource[4];
            int width = 0, height = 0;
            for (int i = 0; i < trimmed.Length; i++)
            {
                int x0 = sheet.PixelWidth * (i % 2) / 2;
                int x1 = sheet.PixelWidth * ((i % 2) + 1) / 2;
                int y0 = sheet.PixelHeight * (i / 2) / 2;
                int y1 = sheet.PixelHeight * ((i / 2) + 1) / 2;
                trimmed[i] = Trim(new CroppedBitmap(sheet, new Int32Rect(x0, y0, x1-x0, y1-y0)));
                width = Math.Max(width, trimmed[i].PixelWidth);
                height = Math.Max(height, trimmed[i].PixelHeight);
            }
            // Keep cross-legged feet on the same baseline, even if the image
            // generation positioned a pose a few pixels to the side.
            var result = new BitmapSource[trimmed.Length];
            for (int i = 0; i < result.Length; i++)
            {
                BitmapSource sprite = trimmed[i];
                var drawing = new DrawingVisual();
                using (DrawingContext dc = drawing.RenderOpen())
                    dc.DrawImage(sprite, new Rect((width-sprite.PixelWidth)/2.0,
                        height-sprite.PixelHeight, sprite.PixelWidth, sprite.PixelHeight));
                var canvas = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
                canvas.Render(drawing);
                canvas.Freeze();
                result[i] = canvas;
            }
            return result;
        }

        private static BitmapSource[] LoadGamingWaterFrames()
        {
            BitmapSource sheet = Load("Sob7iBuddy.Assets.gaming-water.png");
            var frames = new BitmapSource[GamingWaterAnimation.FrameCount];
            int width = 0, height = 0;
            for (int i = 0; i < frames.Length; i++)
            {
                int x0 = sheet.PixelWidth*(i%2)/2, x1 = sheet.PixelWidth*(i%2+1)/2;
                int y0 = sheet.PixelHeight*(i/2)/2, y1 = sheet.PixelHeight*(i/2+1)/2;
                frames[i] = Trim(new CroppedBitmap(sheet, new Int32Rect(x0,y0,x1-x0,y1-y0)));
                width = Math.Max(width,frames[i].PixelWidth);
                height = Math.Max(height,frames[i].PixelHeight);
            }
            // Keep the seated baseline and body center fixed across the four
            // drawings. Normalize the transparent canvas without rescaling.
            for (int i = 0; i < frames.Length; i++)
            {
                var sprite = frames[i];
                var drawing = new DrawingVisual();
                using (DrawingContext dc = drawing.RenderOpen())
                    dc.DrawImage(sprite,new Rect((width-sprite.PixelWidth)/2.0,
                        height-sprite.PixelHeight,sprite.PixelWidth,sprite.PixelHeight));
                var canvas = new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
                canvas.Render(drawing); canvas.Freeze(); frames[i] = canvas;
            }
            return frames;
        }

        private static BitmapSource[] LoadReminderPair(BitmapSource sheet, bool bottomRow)
        {
            // The artwork has a transparent horizontal gutter at y=620,
            // rather than the mathematical midpoint.
            int split = 620;
            int y = bottomRow ? split : 0;
            int height = bottomRow ? sheet.PixelHeight-split : split;
            var trimmed = new BitmapSource[2];
            int w = 0, h = 0;
            for (int i = 0; i < 2; i++)
            {
                int x0 = sheet.PixelWidth*i/2, x1 = sheet.PixelWidth*(i+1)/2;
                trimmed[i] = Trim(new CroppedBitmap(sheet, new Int32Rect(x0, y, x1-x0, height)));
                w = Math.Max(w, trimmed[i].PixelWidth); h = Math.Max(h, trimmed[i].PixelHeight);
            }
            var result = new BitmapSource[2];
            for (int i = 0; i < 2; i++)
            {
                var sprite = trimmed[i];
                var drawing = new DrawingVisual();
                using (DrawingContext dc = drawing.RenderOpen())
                    dc.DrawImage(sprite, new Rect((w-sprite.PixelWidth)/2.0,h-sprite.PixelHeight,sprite.PixelWidth,sprite.PixelHeight));
                var canvas = new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
                canvas.Render(drawing); canvas.Freeze(); result[i] = canvas;
            }
            return result;
        }

        private static BitmapSource Load(string resource)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
            {
                if (stream == null) throw new InvalidOperationException("Missing embedded sprite: " + resource);
                var image = BitmapFrame.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                image.Freeze();
                return image;
            }
        }

        // Crop transparent padding at runtime without changing the original artwork.
        private static BitmapSource Trim(BitmapSource source)
        {
            return Crop(source, OpaqueBounds(source));
        }

        private static BitmapSource Crop(BitmapSource source, Int32Rect bounds)
        {
            var cropped = new CroppedBitmap(source, bounds);
            cropped.Freeze();
            return cropped;
        }

        private static Int32Rect OpaqueBounds(BitmapSource source)
        {
            var converted = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
            int w = converted.PixelWidth, h = converted.PixelHeight;
            var pixels = new byte[w * h * 4];
            converted.CopyPixels(pixels, w * 4, 0);
            int left = w, right = -1, top = h, bottom = -1;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (pixels[(y * w + x) * 4 + 3] >= 40)
                    {
                        left = Math.Min(left, x); right = Math.Max(right, x);
                        top = Math.Min(top, y); bottom = Math.Max(bottom, y);
                    }
            if (right < left) return new Int32Rect(0, 0, w, h);
            left = Math.Max(0, left - 3); top = Math.Max(0, top - 3);
            right = Math.Min(w-1, right+3); bottom = Math.Min(h-1, bottom+3);
            return new Int32Rect(left, top, right-left+1, bottom-top+1);
        }
    }
}
