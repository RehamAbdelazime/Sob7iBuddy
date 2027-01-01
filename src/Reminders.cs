using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Sob7iBuddy
{
    internal enum ReminderKind { Water, Stretch, Custom }

    internal sealed class ReminderDefinition
    {
        public readonly string Id, Message;
        public readonly ReminderKind Kind;
        public readonly int Minutes;
        public readonly bool Enabled;

        public ReminderDefinition(string id, ReminderKind kind, string message, int minutes, bool enabled)
        {
            Id = id; Kind = kind; Message = (message ?? "").Trim(); Minutes = minutes; Enabled = enabled;
        }

        public bool IsValid
        {
            get
            {
                return !string.IsNullOrEmpty(Id) && Id.Length <= 50 && Id.IndexOfAny(new[] {';', '|', '=', '\r', '\n'}) < 0
                    && Enum.IsDefined(typeof(ReminderKind), Kind) && Message.Length > 0 && Message.Length <= 120
                    && Minutes >= 1 && Minutes <= 1440;
            }
        }

        public static List<ReminderDefinition> Presets()
        {
            return new List<ReminderDefinition> {
                new ReminderDefinition("water", ReminderKind.Water, "Time for a water break!", 60, false),
                new ReminderDefinition("stretch", ReminderKind.Stretch, "Time for a movement break!", 90, false)
            };
        }

        // The preferences remain a portable plain-text file. Encode the
        // user-entered text so Arabic, newlines and delimiters cannot corrupt it.
        public static string Serialize(IEnumerable<ReminderDefinition> definitions)
        {
            var records = new List<string>();
            foreach (var d in definitions)
                if (d.IsValid)
                    records.Add(d.Id + "|" + d.Kind + "|" + d.Minutes.ToString(CultureInfo.InvariantCulture) + "|" +
                        (d.Enabled ? "1" : "0") + "|" + Convert.ToBase64String(Encoding.UTF8.GetBytes(d.Message)));
            return string.Join(";", records);
        }

        public static List<ReminderDefinition> Deserialize(string text)
        {
            var items = new List<ReminderDefinition>();
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string record in (text ?? "").Split(';'))
            {
                if (items.Count >= 14) break;
                var parts = record.Split('|');
                int minutes; ReminderKind kind;
                if (parts.Length != 5 || !Enum.TryParse(parts[1], out kind) ||
                    !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out minutes)) continue;
                try
                {
                    var d = new ReminderDefinition(parts[0], kind, Encoding.UTF8.GetString(Convert.FromBase64String(parts[4])),
                        minutes, parts[3] == "1");
                    if (d.IsValid && ids.Add(d.Id)) items.Add(d);
                }
                catch (FormatException) { }
            }
            foreach (var preset in Presets())
                if (ids.Add(preset.Id)) items.Insert(0, preset);
            return items;
        }
    }

    internal sealed class ReminderScheduler
    {
        private sealed class Entry
        {
            public ReminderDefinition Definition;
            public double Remaining;
        }

        private readonly List<Entry> entries = new List<Entry>();
        private Entry current;
        private ReminderDefinition preview;
        private double cooldown;
        public const double SnoozeSeconds = 5 * 60;
        public const double BetweenReminders = 12;

        public void Configure(IEnumerable<ReminderDefinition> definitions)
        {
            var previous = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in entries) previous[e.Definition.Id] = e;
            string currentId = current == null ? "" : current.Definition.Id;
            entries.Clear(); current = null; preview = null;
            foreach (var d in definitions)
            {
                if (!d.IsValid || !d.Enabled) continue;
                Entry old;
                var e = new Entry { Definition = d, Remaining = d.Minutes * 60.0 };
                if (previous.TryGetValue(d.Id, out old) && old.Definition.Minutes == d.Minutes)
                {
                    e.Remaining = old.Remaining;
                    if (string.Equals(currentId, d.Id, StringComparison.OrdinalIgnoreCase)) current = e;
                }
                entries.Add(e);
            }
            cooldown = 0;
        }

        public double? RemainingSeconds(string id)
        {
            foreach (var e in entries)
                if (string.Equals(e.Definition.Id, id, StringComparison.OrdinalIgnoreCase))
                    return e.Remaining;
            return null;
        }

        public void Preview(ReminderDefinition definition)
        {
            if (definition != null && definition.IsValid) preview = definition;
        }

        // Count active device time, but do not present while playing, asleep,
        // hidden, or dragging. Outstanding reminders stay queued until eligible.
        public ReminderDefinition Advance(double seconds, bool countActiveTime, bool canPresent)
        {
            if (countActiveTime)
            {
                seconds = Math.Max(0, seconds);
                cooldown = Math.Max(0, cooldown - seconds);
                if (seconds > 0)
                    foreach (var e in entries) e.Remaining = Math.Max(0, e.Remaining - seconds);
            }
            if (!canPresent) return null;
            if (preview != null) return preview;
            if (current != null) return current.Definition;
            if (cooldown > 0) return null;
            foreach (var e in entries)
                if (e.Remaining <= 0)
                {
                    current = e;
                    return current.Definition;
                }
            return null;
        }

        public void Dismiss(bool snooze)
        {
            if (preview != null) { preview = null; return; }
            if (current == null) return;
            current.Remaining = snooze ? SnoozeSeconds : current.Definition.Minutes * 60.0;
            current = null;
            cooldown = BetweenReminders;
        }
    }

    internal static class ReminderAnimation
    {
        public static int Frame(ReminderKind kind, double phase)
        {
            double t = Math.Max(0, phase);
            if (kind == ReminderKind.Water) return t % 3.4 < 1.45 ? 0 : 1;
            return t % 3.6 < 1.7 ? 0 : 1;
        }
    }
}
