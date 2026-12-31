using System;

namespace Sob7iBuddy
{
    internal static class DropPhysicsTests
    {
        private static readonly DropBounds Area = new DropBounds(0, 900, 0, 700);

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        private static void Settle(DropPhysics p, DropBounds area)
        {
            bool touched = p.Landing;
            for (int i = 0; i < 500 && p.Active; i++)
            {
                p.Step(0.016, area);
                Assert(p.Left >= area.Left && p.Left <= area.Right, "Horizontal bounds");
                Assert(p.Top >= area.Ceiling && p.Top <= area.Floor, "Vertical bounds");
                if (p.Landing) touched = true;
                if (touched)
                    Assert(!p.Airborne && p.Top == area.Floor && p.VelocityY == 0,
                        "Never bounce, sink, or resume falling after contact");
            }
            Assert(touched && !p.Active && p.Top == area.Floor &&
                p.VelocityX == 0 && p.VelocityY == 0, "Settles completely");
        }

        public static int Main()
        {
            try
            {
                var p = new DropPhysics();
                p.Begin(100, 100, Area, 0, 0);
                Assert(p.Airborne && p.VelocityY == 0, "Drop begins from rest");
                p.Step(0.10, Area);
                Assert(p.Top > 100 && p.Top < Area.Floor && p.VelocityY > 0, "Gravity accelerates down");
                while (p.Airborne) p.Step(0.016, Area);
                Assert(p.Landing && p.Top == Area.Floor && p.VelocityY == 0 &&
                    p.ImpactSpeed > 0, "Contact immediately selects grounded impact pose");
                double landedElapsed = p.LandingElapsed;
                for (int i = 0; i < 22 && p.Active; i++)
                {
                    p.Step(0.016, Area);
                    Assert(p.Top == Area.Floor && !p.Airborne, "Landing remains grounded");
                }
                Assert(!p.Active && landedElapsed < 0.016, "Recovery finishes promptly");
                double held = p.Top, x = p.Left;
                p.Step(0.1, Area);
                Assert(p.Top == held && p.Left == x, "No movement after landing");

                p.Begin(850, 300, Area, 1000, 0);
                p.Step(0.10, Area);
                Assert(p.Left <= 900 && p.VelocityX < 0 && p.Airborne, "Side wall rebounds with inertia");
                Settle(p, Area);
                p.Begin(30, 300, Area, -1000, 0);
                p.Step(0.10, Area);
                Assert(p.Left >= 0 && p.VelocityX > 0, "Other side wall rebounds");
                Settle(p, Area);

                p.Begin(450, Area.Floor, Area, 0, -1100);
                Assert(p.Airborne, "Upward throw from ground");
                p.Step(0.1, Area);
                Assert(p.Top < Area.Floor && p.VelocityY < 0, "Upward momentum");
                Settle(p, Area);
                p.Begin(450, 20, Area, 0, -1000);
                p.Step(0.1, Area);
                Assert(p.Top >= 0 && p.VelocityY > 0, "Ceiling rebounds downward");
                Settle(p, Area);

                p.Begin(450, Area.Floor, Area, 0, 0);
                Assert(!p.Active && p.Top == Area.Floor, "Already docked");
                p.Begin(450, Area.Floor + 25, Area, 0, 0);
                Assert(!p.Active && p.Top == Area.Floor, "Release below ground clamps");
                p.Begin(450, Area.Floor - 1, Area, 500, 0);
                p.Step(0.05, Area);
                Assert(p.Landing && p.Top == Area.Floor && p.VelocityY == 0, "Short fall lands");
                x = p.Left;
                p.Step(0.05, Area);
                Assert(p.Left > x && p.Top == Area.Floor, "Ground friction permits horizontal slide only");
                Settle(p, Area);

                p.Begin(100, 230, Area, 0, 0);
                p.Step(10, Area);
                Assert(p.Top < Area.Floor && p.Airborne, "Large delay is clamped");
                p.Cancel();
                held = p.Top;
                p.Step(0.1, Area);
                Assert(p.Top == held && !p.Active, "Cancel interrupts drop");
                p.Begin(100, 500, Area, 0, 0);
                var raisedFloor = new DropBounds(0, 900, 0, 490);
                p.Step(0.016, raisedFloor);
                Assert(p.Landing && p.Top == 490, "Rising floor grounds immediately");
                Settle(p, raisedFloor);
                var narrow = new DropBounds(5, 5, 10, 10);
                p.Begin(100, 100, narrow, 1000, -1000);
                p.Step(0.1, narrow);
                Assert(p.Left == 5 && p.Top == 10 && !p.Airborne, "Degenerate monitor clamps safely");
                Settle(p, narrow);

                var tracker = new ThrowTracker();
                tracker.Reset(0, 0, 0);
                tracker.Add(0.04, 40, -20);
                Assert(tracker.VelocityX > 0 && tracker.VelocityY < 0, "Pointer movement gives throw velocity");
                tracker.Add(0.08, 4000, -4000);
                Assert(tracker.VelocityX == 1500 && tracker.VelocityY == -1150, "Velocity is capped");
                tracker.Add(0.3, 4000, -4000);
                Assert(tracker.VelocityX == 0 && tracker.VelocityY == 0, "Holding still removes stale momentum");
                Console.WriteLine("All gravity, inertia, collision, landing and throw tracker tests passed.");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex.Message);
                return 1;
            }
        }
    }
}
