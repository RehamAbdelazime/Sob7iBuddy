using System;

namespace Sob7iBuddy
{
    internal static class WalkAnimation
    {
        public const int FrameCount = 8;
        // One complete left-right cycle covers roughly half the standing height.
        // Distance-based phase keeps the gait in sync at every mascot size.
        private const double CycleDistanceRatio = 0.50;
        private const double SpeedRatio = 0.44;
        public static double Speed(double height) { return Math.Max(1, height) * SpeedRatio; }
        public static double Phase(double distance, double height)
        {
            double length = Math.Max(1, height) * CycleDistanceRatio;
            return (Math.Max(0, distance) % length) / length;
        }
        public static int FrameIndex(double phase)
        {
            double fraction = Math.Max(0, phase) % 1.0;
            return Math.Min(FrameCount - 1, (int)(fraction * FrameCount));
        }
    }
}
