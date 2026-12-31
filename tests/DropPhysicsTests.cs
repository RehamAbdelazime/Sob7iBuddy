using System;

namespace Sob7iBuddy
{
    internal static class DropPhysicsTests
    {
        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        public static int Main()
        {
            try
            {
                var p = new DropPhysics();
                const double floor = 700;
                p.Begin(100, floor);
                Assert(p.Active && p.Velocity == 0, "Drop begins from rest");
                p.Step(0.10, floor);
                Assert(p.Top > 100 && p.Top < floor && p.Velocity > 0, "Falls down and accelerates");

                bool landed = false;
                for (int i = 0; i < 1000 && p.Active; i++)
                {
                    double previousTop = p.Top;
                    p.Step(0.016, floor);
                    Assert(p.Top >= previousTop, "No bounce or upward movement");
                    Assert(p.Top <= floor, "Never crosses the floor");
                    if (p.Top == floor)
                    {
                        Assert(!p.Active && p.Velocity == 0, "First contact ends falling immediately");
                        landed = true;
                    }
                }
                Assert(landed && !p.Active && p.Top == floor, "Settles precisely on floor");

                for (int i = 0; i < 50; i++)
                {
                    p.Step(0.016, floor);
                    Assert(!p.Active && p.Top == floor && p.Velocity == 0, "No movement after landing");
                }

                p.Begin(floor, floor);
                Assert(!p.Active && p.Top == floor, "Already docked");
                p.Begin(floor + 25, floor);
                Assert(!p.Active && p.Top == floor, "Release below floor clamps");
                p.Begin(floor - 1, floor);
                p.Step(0.05, floor);
                Assert(!p.Active && p.Top == floor && p.Velocity == 0, "Short fall lands in first crossing tick");

                p.Begin(230, floor);
                p.Step(10, floor);
                Assert(p.Top < floor && p.Active, "Large delay is clamped");
                p.Cancel();
                double held = p.Top;
                p.Step(0.1, floor);
                Assert(p.Top == held && !p.Active, "Cancel interrupts drop");

                p.Begin(500, floor);
                p.Step(0, 490);
                Assert(!p.Active && p.Top == 490, "Rising floor stops the fall on contact");
                Console.WriteLine("All gravity tests passed.");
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
