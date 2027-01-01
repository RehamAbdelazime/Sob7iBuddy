using System;
using System.Collections.Generic;

namespace Sob7iBuddy
{
    internal static class ReminderTests
    {
        private static void A(bool condition, string name) { if (!condition) throw new Exception(name); }

        public static int Main()
        {
            try
            {
                var presets = ReminderDefinition.Presets();
                A(presets.Count == 2 && !presets[0].Enabled && !presets[1].Enabled, "Reminders are opt-in");
                var scheduler = new ReminderScheduler();
                var water = new ReminderDefinition("water", ReminderKind.Water, "Water", 1, true);
                var stretch = new ReminderDefinition("stretch", ReminderKind.Stretch, "Stretch", 2, true);
                var custom = new ReminderDefinition("custom1", ReminderKind.Custom, "Custom | = ; رسالة", 3, true);
                scheduler.Configure(new[] {water, stretch, custom});
                A(scheduler.RemainingSeconds("water") == 60, "Enabled countdown starts at interval");
                A(scheduler.Advance(59, true, true) == null, "Not due early");
                A(scheduler.RemainingSeconds("water") == 1, "Remaining time tracks schedule");
                A(scheduler.Advance(1000, false, false) == null, "Idle time not counted");
                A(scheduler.Advance(0.9, true, true) == null, "Idle time did not advance timer");
                A(scheduler.Advance(0.2, true, false) == null, "Due while gaming is queued silently");
                A(scheduler.Advance(0, false, true) == water, "Shows at first eligible break");
                A(scheduler.Advance(0, false, false) == null, "Hide outstanding reminder while away");
                A(scheduler.Advance(0, false, true) == water, "Pending reminder returns when user returns");
                scheduler.Dismiss(true);
                A(scheduler.Advance(12, true, true) == null, "Snooze delays the reminder");
                A(scheduler.Advance(50, true, true) == stretch, "Another due reminder appears in order");
                scheduler.Dismiss(false);
                A(scheduler.Advance(11, true, true) == null, "No immediate reminder burst");
                scheduler.Configure(new[] {water});
                A(scheduler.Advance(200, true, true) == null, "Unchanged enabled reminder keeps snooze");
                A(scheduler.Advance(30, true, true) == water, "Snooze expires after five active minutes");
                scheduler.Dismiss(false);
                A(scheduler.Advance(59, true, true) == null, "Done starts a fresh interval");
                A(scheduler.Advance(1.1, true, true) == water, "Done interval expires");
                scheduler.Dismiss(false);
                scheduler.Configure(presets);
                A(scheduler.RemainingSeconds("water") == null, "Disabled status has no countdown");
                A(scheduler.Advance(10000, true, true) == null, "Disabled reminders never trigger");
                scheduler.Preview(presets[0]);
                A(scheduler.Advance(0, false, true) == presets[0], "Manual preview works even when disabled");
                scheduler.Dismiss(false);
                A(scheduler.Advance(10000, true, true) == null, "Preview does not enable recurring schedule");
                var decoded = ReminderDefinition.Deserialize(ReminderDefinition.Serialize(new[] {water, stretch, custom}));
                A(decoded.Count == 3 && decoded[2].Message == custom.Message && decoded[2].Enabled && decoded[2].Minutes == 3,
                    "Custom Unicode and delimiters survive portable preferences");
                A(ReminderDefinition.Deserialize("broken").Count == 2, "Corrupt data safely restores disabled presets");
                A(!new ReminderDefinition("broken", ReminderKind.Custom, "", 0, true).IsValid, "Invalid fields rejected");
                A(ReminderAnimation.Frame(ReminderKind.Water, 0) == 0 && ReminderAnimation.Frame(ReminderKind.Water, 1.6) == 1,
                    "Drink and offer frames");
                A(ReminderAnimation.Frame(ReminderKind.Stretch, 0) == 0 && ReminderAnimation.Frame(ReminderKind.Stretch, 2.0) == 1,
                    "Stretch frames");
                Console.WriteLine("All active-time, game deferral, sleep, snooze, custom reminder and animation timing tests passed.");
                return 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
        }
    }
}
