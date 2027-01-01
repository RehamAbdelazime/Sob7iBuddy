using System;
using System.Collections.Generic;
using System.IO;

namespace Sob7iBuddy
{
    internal enum GamingState { Normal, Playing, Break }

    internal sealed class GameProcess
    {
        public readonly int Id;
        public readonly string Name, ExecutablePath;
        public GameProcess(int id, string name, string executablePath)
        {
            Id = id; Name = GameRecognition.Normalize(name); ExecutablePath = executablePath ?? "";
        }
    }

    internal static class GameRecognition
    {
        // Exact executable names are useful even when Windows denies path access
        // for protected games. Unrecognized games can be registered by the user.
        private static readonly HashSet<string> Known = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "VALORANT-Win64-Shipping", "Marvel-Win64-Shipping", "MarvelRivals", "Deceit2",
            "Deceit2-Win64-Shipping", "Deceit", "cs2", "csgo", "League of Legends",
            "FortniteClient-Win64-Shipping", "Overwatch", "RocketLeague", "r5apex", "r5apex_dx12",
            "TslGame", "Destiny2", "GTA5", "GTA5_Enhanced", "RDR2", "RobloxPlayerBeta",
            "Minecraft.Windows", "RainbowSix", "RainbowSix_Vulkan", "Wow", "WowClassic",
            "ffxiv_dx11", "LostArk", "BlackDesert64", "Diablo IV", "Warframe.x64", "dota2",
            "deadbydaylight-win64-shipping", "Palworld-Win64-Shipping", "eldenring",
            "Helldivers2", "HuntGame", "FallGuys_client_game", "RustClient", "VRChat",
            "TheFinals-Win64-Shipping", "Discovery", "Deadlock", "FragPunk-Win64-Shipping"
        };

        public static string Normalize(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "";
            // Strip only .exe; names such as Minecraft.Windows contain dots.
            string name = value.Trim().Replace('/', '\\');
            int slash = name.LastIndexOf('\\');
            if (slash >= 0) name = name.Substring(slash + 1);
            return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name.Substring(0, name.Length - 4) : name;
        }

        private static bool Infrastructure(string name, string path)
        {
            string n = name.ToLowerInvariant();
            if (n == "steam" || n == "steamwebhelper" || n == "epicgameslauncher" ||
                n == "riotclientservices" || n == "riotclientux" || n == "eadesktop" ||
                n == "battle.net" || n == "galaxyclient" || n == "upc" || n == "chrome" ||
                n == "msedge" || n == "firefox" || n == "obs64" || n == "explorer" ||
                n == "discord" || n == "sob7ibuddy") return true;
            return n.Contains("launcher") || n.Contains("crashreport") || n.Contains("crashhandler") ||
                n.Contains("anticheat") || n.Contains("updater") || n == "setup" || n == "install" ||
                n.StartsWith("unins") || n.StartsWith("vc_redist") || n == "dxsetup" ||
                path.Contains(@"\epic games\launcher\") || path.Contains(@"\_commonredist\");
        }

        public static bool IsGame(GameProcess process, IEnumerable<string> customGames)
        {
            if (process == null || process.Id <= 0 || string.IsNullOrWhiteSpace(process.Name)) return false;
            // Explicit user registration takes precedence over heuristics.
            if (customGames != null)
                foreach (string name in customGames)
                    if (string.Equals(process.Name, Normalize(name), StringComparison.OrdinalIgnoreCase)) return true;
            string path = process.ExecutablePath.Replace('/', '\\').ToLowerInvariant();
            if (Infrastructure(process.Name, path)) return false;
            if (Known.Contains(process.Name)) return true;
            return path.Contains(@"\steamapps\common\") || path.Contains(@"\epic games\") ||
                path.Contains(@"\xboxgames\") || path.Contains(@"\gog games\") ||
                path.Contains(@"\gog galaxy\games\") || path.Contains(@"\ea games\") ||
                path.Contains(@"\ubisoft game launcher\games\");
        }

        public static bool ValidCustomName(string value)
        {
            string name = Normalize(value);
            return name.Length > 0 && name.Length <= 180 && name.IndexOfAny(new[] { ';', '=', '\r', '\n', '\0' }) < 0;
        }
    }

    internal static class SleepPolicy
    {
        public const double IdleSeconds = 75.0;

        // Windows may report a long system idle time during a gamepad session.
        // Returning to normal starts a fresh inactivity grace period.
        public static bool ShouldSleep(double now, double systemIdleSeconds, double normalSince)
        {
            return now - normalSince >= IdleSeconds && systemIdleSeconds >= IdleSeconds;
        }
    }

    internal sealed class GamingSession
    {
        public const double BreakDelay = 5.0;
        private double awaySince = -1;
        public GameProcess CurrentGame { get; private set; }
        public GamingState State { get; private set; }

        public GamingState Observe(double now, GameProcess foreground, bool trackedGameRunning,
            IEnumerable<string> customGames)
        {
            // A different recognized foreground game switches the session immediately.
            if (GameRecognition.IsGame(foreground, customGames))
            {
                CurrentGame = foreground;
                awaySince = -1;
                State = GamingState.Playing;
                return State;
            }
            if (CurrentGame == null || !trackedGameRunning)
            {
                Reset();
                return State;
            }
            // Do not switch to snacks for brief task switching. Remain in break
            // until the game returns to foreground or its process exits.
            if (awaySince < 0) awaySince = now;
            State = now - awaySince >= BreakDelay ? GamingState.Break : GamingState.Playing;
            return State;
        }

        public void Reset()
        {
            CurrentGame = null;
            awaySince = -1;
            State = GamingState.Normal;
        }

        // Reach, lift, bite, chew. The last pose holds longer for a natural rhythm.
        public static int SnackFrame(double elapsed)
        {
            double phase = Math.Max(0, elapsed) % 2.4;
            if (phase < 0.65) return 0;
            if (phase < 1.05) return 1;
            if (phase < 1.45) return 2;
            return 3;
        }
    }
}
