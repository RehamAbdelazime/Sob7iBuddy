using System;
using System.Collections.Generic;

namespace Sob7iBuddy
{
    // All distances are WPF device-independent pixels; time is seconds.
    internal struct DropBounds
    {
        public readonly double Left, Right, Ceiling, Floor;

        public DropBounds(double left, double right, double ceiling, double floor)
        {
            Left = left;
            Right = Math.Max(left, right);
            Ceiling = ceiling;
            Floor = Math.Max(ceiling, floor);
        }
    }

    internal sealed class ThrowTracker
    {
        private const double SampleWindow = 0.12;
        private struct Sample
        {
            public double Time, X, Y;
            public Sample(double time, double x, double y) { Time = time; X = x; Y = y; }
        }

        private readonly List<Sample> samples = new List<Sample>();
        public double VelocityX { get; private set; }
        public double VelocityY { get; private set; }

        public void Reset(double time, double x, double y)
        {
            samples.Clear();
            samples.Add(new Sample(time, x, y));
            VelocityX = VelocityY = 0;
        }

        public void Add(double time, double x, double y)
        {
            if (samples.Count > 0 && time < samples[samples.Count - 1].Time) return;
            samples.Add(new Sample(time, x, y));
            while (samples.Count > 1 && time - samples[0].Time > SampleWindow) samples.RemoveAt(0);
            if (samples.Count < 2)
            {
                VelocityX = VelocityY = 0;
                return;
            }
            Sample first = samples[0];
            double dt = Math.Max(0.016, time - first.Time);
            VelocityX = DropPhysics.ClampSpeed((x - first.X) / dt, 1500);
            VelocityY = DropPhysics.ClampSpeed((y - first.Y) / dt, 1150);
        }
    }

    // Animation timing is a pure function of elapsed time, independent
    // of the dispatcher rate, so it remains testable without WPF.
    internal static class FallAnimation
    {
        public const double FrameDuration = 0.13;
        public const int FrameCount = 4;

        public static int FrameIndex(double elapsed)
        {
            return (int)(Math.Max(0, elapsed) / FrameDuration) % FrameCount;
        }

        public static double AirAngle(double elapsed, double velocityX)
        {
            double lean = Math.Max(-9, Math.Min(9, velocityX / 95));
            double swing = 22 * Math.Sin(elapsed * 2 * Math.PI / 0.68);
            return Math.Max(-26, Math.Min(26, lean + swing));
        }

        public static double ImpactSquash(double elapsed, double impactSpeed)
        {
            double strength = Math.Max(0.35, Math.Min(1, impactSpeed / 750));
            double t = Math.Max(0, Math.Min(1, elapsed / DropPhysics.ImpactDuration));
            return strength * (1 - t * t);
        }
    }

    internal sealed class DropPhysics
    {
        // Deliberately stylized gravity gives the sprite time to perform
        // its flail cycle, even when dropped from a modest height.
        private const double Gravity = 850.0;
        public const double MaxFallSpeed = 850.0;
        public const double MaxDownwardReleaseSpeed = 260.0;
        private const double CeilingReleaseBuffer = 42.0;
        private const double WallRestitution = 0.48;
        private const double CeilingRestitution = 0.32;
        private const double AirDrag = 0.65;
        private const double GroundFriction = 11.0;
        public const double ImpactDuration = 0.26;
        public const double LandingDuration = 0.88;

        public bool Airborne { get; private set; }
        public bool Landing { get; private set; }
        public bool Active { get { return Airborne || Landing; } }
        public double Left { get; private set; }
        public double Top { get; private set; }
        public double VelocityX { get; private set; }
        public double VelocityY { get; private set; }
        public double ImpactSpeed { get; private set; }
        public double AirElapsed { get; private set; }
        public double LandingElapsed { get; private set; }

        internal static double ClampSpeed(double value, double maximum)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return 0;
            return Math.Max(-maximum, Math.Min(maximum, value));
        }

        private static double Clamp(double value, double min, double max)
        {
            return Math.Max(min, Math.Min(max, value));
        }

        public void Begin(double left, double top, DropBounds area, double vx, double vy)
        {
            Cancel();
            Left = Clamp(left, area.Left, area.Right);
            Top = Clamp(top, area.Ceiling, area.Floor);
            VelocityX = ClampSpeed(vx, 1500);
            VelocityY = Math.Min(MaxDownwardReleaseSpeed, ClampSpeed(vy, 850));
            // Lifting the mascot right to the top edge and immediately
            // letting go must start a normal fall, not an instant ceiling ricochet.
            if (VelocityY < 0 && Top - area.Ceiling <= CeilingReleaseBuffer)
                VelocityY = 0;
            AirElapsed = LandingElapsed = ImpactSpeed = 0;
            bool hasRoom = area.Floor - area.Ceiling > 0.2;
            Airborne = hasRoom && (area.Floor - Top > 0.2 || VelocityY < -45);
            if (!Airborne)
            {
                Top = area.Floor;
                if (Math.Abs(VelocityX) > 35 || VelocityY > 100) Land(area);
                else Cancel();
            }
        }

        public void Cancel()
        {
            Airborne = Landing = false;
            VelocityX = VelocityY = 0;
            LandingElapsed = AirElapsed = ImpactSpeed = 0;
        }

        private void Land(DropBounds area)
        {
            // First contact ends the airborne state on the same physics tick.
            // Horizontal momentum can dissipate during a grounded landing pose;
            // vertical motion must never bounce or resume after this point.
            Top = area.Floor;
            ImpactSpeed = Math.Max(0, VelocityY);
            VelocityY = 0;
            VelocityX *= 0.42;
            Airborne = false;
            Landing = true;
            LandingElapsed = 0;
        }

        private void MoveX(double dt, DropBounds area, bool bounce)
        {
            if (area.Right <= area.Left)
            {
                Left = area.Left;
                VelocityX = 0;
                return;
            }
            Left += VelocityX * dt;
            if (Left <= area.Left)
            {
                Left = area.Left;
                if (VelocityX < 0) VelocityX = bounce ? -VelocityX * WallRestitution : 0;
            }
            else if (Left >= area.Right)
            {
                Left = area.Right;
                if (VelocityX > 0) VelocityX = bounce ? -VelocityX * WallRestitution : 0;
            }
        }

        public void Step(double seconds, DropBounds area)
        {
            if (!Active) return;
            double remaining = Math.Max(0, Math.Min(0.12, seconds));
            while (remaining > 0.000001 && Active)
            {
                double h = Math.Min(remaining, 1.0 / 120.0);
                remaining -= h;

                if (Airborne)
                {
                    AirElapsed += h;
                    MoveX(h, area, true);
                    VelocityX *= Math.Exp(-AirDrag * h);
                    if (area.Floor - area.Ceiling <= 0.2)
                    {
                        Land(area);
                        continue;
                    }
                    // A ceiling moved by Windows must not leave the sprite outside.
                    Top = Clamp(Top, area.Ceiling, area.Floor);
                    double nextVelocityY = Math.Min(MaxFallSpeed, VelocityY + Gravity * h);
                    Top += (VelocityY + nextVelocityY) * 0.5 * h;
                    VelocityY = nextVelocityY;
                    if (Top <= area.Ceiling)
                    {
                        Top = area.Ceiling;
                        if (VelocityY < 0) VelocityY = -VelocityY * CeilingRestitution;
                    }
                    if (Top >= area.Floor && VelocityY >= 0) Land(area);
                    else if (Top > area.Floor) Top = area.Floor;
                }
                else if (Landing)
                {
                    Top = area.Floor;
                    MoveX(h, area, false);
                    VelocityX *= Math.Exp(-GroundFriction * h);
                    if (Math.Abs(VelocityX) < 12) VelocityX = 0;
                    LandingElapsed += h;
                    if (LandingElapsed >= LandingDuration) Cancel();
                }
            }
        }
    }
}
