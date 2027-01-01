using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security;

namespace Sob7iBuddy
{
    internal sealed class BuddySettings
    {
        private static string FilePath { get { return PortablePaths.SettingsPath; } }
        public int Height = 150;
        public bool AutoWalk = true;
        public bool Topmost = true;
        public bool AutoUpdate = true;
        public bool SmartGaming = true;
        public bool GamingClickThrough = true, MouseInteraction = true;
        public ObsOptions Obs = ObsOptions.Default;
        public List<ReminderDefinition> Reminders = ReminderDefinition.Presets();
        public readonly HashSet<string> CustomGames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static BuddySettings Load()
        {
            var result = new BuddySettings();
            try
            {
                string source = FilePath;
                // Read-only migration from v0.2; all future writes stay beside the EXE.
                if (!File.Exists(source))
                {
                    string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                    if (string.IsNullOrWhiteSpace(appData) || !Path.IsPathRooted(appData)) return result;
                    string legacy = Path.Combine(appData, "Sob7iBuddy", "settings.txt");
                    if (!File.Exists(legacy)) return result;
                    source = legacy;
                }
                foreach (var line in File.ReadAllLines(source))
                {
                    var values = line.Split(new[] {'='}, 2);
                    if (values.Length != 2) continue;
                    bool flag; int size;
                    switch (values[0])
                    {
                        case "Height":
                            if (int.TryParse(values[1], out size) && (size == 100 || size == 150 || size == 200 || size == 250))
                                result.Height = size;
                            break;
                        case "AutoWalk": if (bool.TryParse(values[1], out flag)) result.AutoWalk = flag; break;
                        case "Topmost": if (bool.TryParse(values[1], out flag)) result.Topmost = flag; break;
                        case "AutoUpdate": if (bool.TryParse(values[1], out flag)) result.AutoUpdate = flag; break;
                        case "SmartGaming": if (bool.TryParse(values[1], out flag)) result.SmartGaming = flag; break;
                        case "GamingClickThrough": if (bool.TryParse(values[1], out flag)) result.GamingClickThrough = flag; break;
                        case "MouseInteraction": if (bool.TryParse(values[1], out flag)) result.MouseInteraction = flag; break;
                        case "ObsV1": result.Obs = ObsOptions.Deserialize(values[1]); break;
                        case "RemindersV1": result.Reminders = ReminderDefinition.Deserialize(values[1]); break;
                        case "CustomGames":
                            foreach (string game in values[1].Split(';'))
                                if (GameRecognition.ValidCustomName(game)) result.CustomGames.Add(GameRecognition.Normalize(game));
                            break;
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (SecurityException) { }
            catch (ArgumentException) { }
            catch (NotSupportedException) { }
            return result;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllLines(FilePath, new[] {
                    "Height=" + Height.ToString(CultureInfo.InvariantCulture),
                    "AutoWalk=" + AutoWalk, "Topmost=" + Topmost,
                    "AutoUpdate=" + AutoUpdate,
                    "SmartGaming=" + SmartGaming, "CustomGames=" + string.Join(";", CustomGames),
                    "GamingClickThrough=" + GamingClickThrough, "MouseInteraction=" + MouseInteraction,
                    "ObsV1=" + Obs.Serialize(),
                    "RemindersV1=" + ReminderDefinition.Serialize(Reminders)
                });
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (SecurityException) { }
            catch (ArgumentException) { }
            catch (NotSupportedException) { }
        }
    }
}
