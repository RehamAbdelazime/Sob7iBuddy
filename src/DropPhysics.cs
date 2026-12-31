using System;

namespace Sob7iBuddy
{
    // Physics expressed in WPF device-independent pixels and seconds.
    internal sealed class DropPhysics
    {
        private const double Gravity = 1700.0;

        public bool Active { get; private set; }
        public double Top { get; private set; }
        public double Velocity { get; private set; }

        public void Begin(double top, double floorTop)
        {
            Top = Math.Min(top, floorTop);
            Velocity = 0;
            Active = floorTop - Top > 0.2;
            if (!Active) Land(floorTop);
        }

        public void Cancel()
        {
            Active = false;
            Velocity = 0;
        }

        private void Land(double floorTop)
        {
            Top = floorTop;
            Cancel();
        }

        // Integrate acceleration, then resolve the first collision on the
        // same tick. No restitution: the buddy must not bounce or continue
        // its falling pose once it reaches the taskbar.
        public void Step(double seconds, double floorTop)
        {
            if (!Active) return;

            if (Top >= floorTop)
            {
                Land(floorTop);
                return;
            }

            double dt = Math.Max(0, Math.Min(0.12, seconds));
            double next = Top + Velocity * dt + 0.5 * Gravity * dt * dt;

            if (next >= floorTop)
            {
                Land(floorTop);
                return;
            }

            Top = next;
            Velocity += Gravity * dt;
        }
    }
}
