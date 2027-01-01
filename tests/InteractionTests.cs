using System;

namespace Sob7iBuddy
{
    internal static class InteractionTests
    {
        private static void A(bool ok, string name) { if (!ok) throw new Exception(name); }

        public static int Main()
        {
            try
            {
                var mouse = new PointerInteraction();
                A(mouse.Observe(0, -180, 0, 150, true) == PointerMood.LookLeft, "Look left");
                A(mouse.Observe(.2, 180, 0, 150, true) == PointerMood.LookRight, "Look right");
                A(mouse.Observe(.4, 0, -180, 150, true) == PointerMood.LookUp, "Look up");
                A(mouse.Observe(.5, 30, -40, 150, true) == PointerMood.Startled, "Fast radial approach");
                A(mouse.Observe(.8, 30, -40, 150, true) == PointerMood.Startled, "Hold surprise");
                A(mouse.Observe(1.5, 30, -40, 150, false) == PointerMood.None, "Suppress while gaming/paused");
                A(mouse.Observe(2, 50, 0, 150, true) == PointerMood.LookRight, "Resume without spurious surprise");
                A(mouse.Observe(3.15, 50, 0, 150, true) == PointerMood.Wave, "Dwell triggers wave");
                A(mouse.Observe(4, 50, 0, 150, true) == PointerMood.Wave, "Hold wave");
                A(mouse.Observe(8, 50, 0, 150, true) == PointerMood.LookRight, "No wave spam during same visit");
                mouse.Observe(8.2, 400, 0, 150, true);
                A(mouse.Observe(8.6, 50, 0, 150, true) == PointerMood.LookRight, "No fast trigger after sample gap");
                A(mouse.Observe(9.8, 50, 0, 150, true) == PointerMood.Wave, "Wave after leaving and returning");
                Console.WriteLine("All pointer gaze, approach, dwell and cooldown tests passed.");
                return 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        }
    }
}
