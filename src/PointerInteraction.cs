using System;

namespace Sob7iBuddy
{
    internal enum PointerMood { None, LookLeft, LookRight, LookUp, Startled, Wave }

    internal sealed class PointerInteraction
    {
        private double previousTime = -1, previousDistance, nearSince = -1, reactionUntil, cooldownUntil;
        private bool greeted;
        private PointerMood reaction;
        public double ReactionStart { get; private set; }

        public void Reset()
        {
            previousTime = nearSince = -1;
            reactionUntil = cooldownUntil = 0;
            reaction = PointerMood.None;
            greeted = false;
        }

        public PointerMood Observe(double now, double x, double y, double height, bool eligible)
        {
            if (!eligible) { Reset(); return PointerMood.None; }
            double size = Math.Max(1, height);
            double distance = Math.Sqrt(x*x + y*y);
            double dt = now - previousTime;
            bool continuous = previousTime >= 0 && dt > 0 && dt <= 0.28;
            bool fast = continuous && distance < size * 0.88 && previousDistance >= size * 0.88 &&
                (previousDistance - distance) / dt > Math.Max(430, size * 3.0);
            previousTime = now; previousDistance = distance;
            if (distance > size * 1.8) { nearSince = -1; greeted = false; }
            if (distance < size * 0.95)
            {
                if (nearSince < 0) nearSince = now;
            }
            else nearSince = -1;
            if (fast && now >= cooldownUntil)
            {
                reaction = PointerMood.Startled; ReactionStart = now; reactionUntil = now + 0.85;
                cooldownUntil = now + 3; greeted = false; nearSince = now;
            }
            if (now < reactionUntil) return reaction;
            if (!greeted && nearSince >= 0 && now - nearSince >= 1.1 && now >= cooldownUntil)
            {
                reaction = PointerMood.Wave; ReactionStart = now; reactionUntil = now + 1.6;
                cooldownUntil = now + 3; greeted = true; return reaction;
            }
            if (distance > size * 1.8) return PointerMood.None;
            if (y < -size * 0.24 && Math.Abs(x) < Math.Abs(y) * 1.1) return PointerMood.LookUp;
            if (x < -size * 0.12) return PointerMood.LookLeft;
            if (x > size * 0.12) return PointerMood.LookRight;
            return PointerMood.None;
        }
    }
}
