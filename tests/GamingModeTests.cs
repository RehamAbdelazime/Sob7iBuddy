using System;
using System.Collections.Generic;

namespace Sob7iBuddy
{
    internal static class GamingModeTests
    {
        private static void Assert(bool condition, string description)
        {
            if (!condition) throw new Exception(description);
        }
        public static int Main()
        {
            try
            {
                var custom = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "MyUnknownGame" };
                var game = new GameProcess(10, "VALORANT-Win64-Shipping.exe", "");
                var browser = new GameProcess(11, "chrome", @"C:\Program Files\Google\Chrome\chrome.exe");
                var steamGame = new GameProcess(12, "SomeGame", @"D:\SteamLibrary\steamapps\common\Some Game\SomeGame.exe");
                var launcher = new GameProcess(13, "EpicGamesLauncher", @"C:\Epic Games\Launcher\Portal\EpicGamesLauncher.exe");
                Assert(GameRecognition.IsGame(game, custom), "Known game without path (protected process)");
                Assert(GameRecognition.IsGame(new GameProcess(14, "League of Legends.exe", ""), custom),
                    "League match process recognized even without access to its path");
                Assert(!GameRecognition.IsGame(new GameProcess(15, "LeagueClientUx.exe", ""), custom),
                    "League lobby/client not mistaken for a match");
                Assert(GameRecognition.IsGame(steamGame, custom), "Common Steam installation");
                Assert(!GameRecognition.IsGame(browser, custom), "Browser not a game, even fullscreen");
                Assert(!GameRecognition.IsGame(launcher, custom), "Epic launcher excluded");
                Assert(!GameRecognition.IsGame(new GameProcess(3, "UnrealEditor", @"C:\Work\UnrealEditor.exe"), custom), "Unreal editor not guessed as a game");
                Assert(!GameRecognition.IsGame(new GameProcess(4, "CrashReportClient", @"C:\steamapps\common\Game\CrashReportClient.exe"), custom), "Game infrastructure excluded");
                Assert(GameRecognition.IsGame(new GameProcess(6,"myunknowngame.exe",""),custom), "Custom name matching");
                Assert(!GameRecognition.IsGame(new GameProcess(6,"SomethingElse",""),custom), "Unregistered unknown process");
                Assert(GameRecognition.Normalize(@"C:\Game Folder\Minecraft.Windows.exe") == "Minecraft.Windows", "Dotted process name preserved");
                Assert(!GameRecognition.ValidCustomName("one;two"), "Settings delimiter rejected");

                var mode = new GamingSession();
                Assert(mode.Observe(0, browser, false, custom) == GamingState.Normal, "Normal desktop");
                Assert(mode.Observe(1, game, false, custom) == GamingState.Playing, "Game focused");
                Assert(mode.CurrentGame.Id == 10, "Track game PID");
                Assert(mode.Observe(2, browser, true, custom) == GamingState.Playing, "Short Alt-Tab does not switch");
                Assert(mode.Observe(6.9, browser, true, custom) == GamingState.Playing, "Five-second debounce");
                Assert(mode.Observe(7, browser, true, custom) == GamingState.Break, "Snack break after five seconds");
                Assert(mode.Observe(15, null, true, custom) == GamingState.Break, "Background game remains tracked");
                Assert(mode.Observe(15.1, game, true, custom) == GamingState.Playing, "Focus resumes game immediately");
                Assert(mode.Observe(15.2, browser, true, custom) == GamingState.Playing, "Debounce resets after focus");
                Assert(mode.Observe(16, steamGame, true, custom) == GamingState.Playing && mode.CurrentGame.Id == 12, "Switch between recognized games");
                Assert(mode.Observe(16.5, browser, false, custom) == GamingState.Normal && mode.CurrentGame == null, "Closing game returns to normal");
                mode.Observe(20, game, false, custom);
                mode.Observe(21, browser, true, custom);
                mode.Observe(26, browser, true, custom);
                Assert(mode.Observe(27, browser, false, custom) == GamingState.Normal, "Closing while snacking restores normal");
                mode.Observe(30, game, false, custom);
                mode.Reset();
                Assert(mode.State == GamingState.Normal && mode.CurrentGame == null, "Toggle resets session");

                const double gameClosed = 1200.0;
                Assert(!SleepPolicy.ShouldSleep(gameClosed, 500, gameClosed), "Game close starts a fresh idle grace period");
                Assert(!SleepPolicy.ShouldSleep(gameClosed + 74.9, 574.9, gameClosed), "No instant sleep after a gamepad session");
                Assert(SleepPolicy.ShouldSleep(gameClosed + 75, 575, gameClosed), "Sleep after 75 seconds of actual inactivity");
                Assert(!SleepPolicy.ShouldSleep(gameClosed + 100, 20, gameClosed), "Recent user input keeps buddy awake");
                Assert(!SleepPolicy.ShouldSleep(0, 900, 0), "Fresh startup begins awake");
                Assert(SleepPolicy.ShouldSleep(75, 75, 0), "Normal desktop idle sleeps after threshold");

                Assert(GamingSession.SnackFrame(0) == 0 &&
                    GamingSession.SnackFrame(0.7) == 1 &&
                    GamingSession.SnackFrame(1.1) == 2 &&
                    GamingSession.SnackFrame(1.6) == 3 &&
                    GamingSession.SnackFrame(2.5) == 0, "Reach, lift, bite and chew cycle");
                Console.WriteLine("All game recognition, session transition and snack animation tests passed.");
                return 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
        }
    }
}
