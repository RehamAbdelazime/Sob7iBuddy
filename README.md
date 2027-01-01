# Sob7i Buddy — v0.7.0

A little animated Windows desktop companion for Sob7i El Geel. It stands on the taskbar, walks, sleeps, plays, cheers, reacts, and can be picked up and dropped. It lives in the system tray, not the taskbar or Alt+Tab.

## Portable download

Once the first signed release is published, download [**Sob7iBuddy.exe**](https://github.com/RehamAbdelazime/Sob7iBuddy/releases/latest/download/Sob7iBuddy.exe) from Releases. It is the only manually uploaded release asset.

- Double-click the EXE in a writable folder. No other downloads are required.
- No installer, admin permissions, Python, or game engine. Windows 10/11 with .NET Framework 4.8 recommended; the artwork is embedded.
- Preferences are written to `Sob7iBuddy.settings.txt` beside the EXE. To transfer the buddy and preferences to another computer, copy both files. A v0.2 settings file in AppData is read once if no portable settings exist; it is not changed.
- A signed release automatically checks for newer signed versions at startup and every six hours. It downloads in the background and installs on normal exit or next launch. It does not force an in-session restart. The tray has options to disable automatic updates, check now, or explicitly restart and install.
- Updates require a writable folder and the official GitHub release feed. Failed checks never stop the buddy. The current EXE is backed up as `.sob7i-update\previous.exe`; settings are not replaced.

## Controls
- Drag with the left mouse button; release to fall, or flick and release to throw. Sob7i has a four-frame flail cycle with continuous rocking and gentle squash/stretch, a capped falling speed, and an expressive, longer grounded landing. Side throws retain momentum; a quick release at the top edge starts falling from rest instead of bouncing off the ceiling. Sob7i stays within the work area while held and crouches on first contact with the taskbar before recovering. The landing never bounces upward.
- Walking uses eight grounded animation frames, synchronized with travel distance and direction.
- Click once to cheer with both fists. Rapid clicks make the buddy angry.
- Right-click the buddy or tray icon for controls. Double-click the tray icon to show/hide.
- Resize, pause, enable/disable walking or always-on-top, pick a mood, reset position or exit.
- Toggle **Start with Windows** to launch automatically at sign-in for the current Windows account; it is off by default. No installer or administrator permission is required. Keep the portable EXE in a permanent folder. If you move it, enable the option from the new location, which replaces the previous registration. Turn it off before deleting the app. Windows may delay or disable startup apps through its own Startup Apps settings.

## Smart Gaming Mode

Enabled by default. The buddy recognizes known game executables and common game-install paths when they receive foreground focus. When you switch to another window for five seconds while the game is still running, the buddy takes a four-frame animated snack break. Focusing the game resumes gaming; closing it restores ordinary behavior. The buddy waits for 75 seconds of inactivity after returning to normal before sleeping, even after a long gamepad session. No process memory access, render hooks, input hooks, or game injection are used. The mascot is an ordinary non-activating desktop window.

- Toggle **Smart Gaming Mode** in the tray. Use **Add game executable...** to register unsupported games, and **Remove custom game** to remove registrations. Only executable names are stored in portable settings.
- **Mood / action > Snack break** lets you try it manually. Choose **Automatic** to restore detection and ordinary behavior.
- Sob7i stays visible in windowed and compatible borderless games with **Always on top** enabled. It no longer auto-hides in fullscreen; **Hide Sob7i** remains available. The app only adjusts its own window order without taking keyboard focus. If exclusive fullscreen covers it, switch the game to Borderless Windowed.
- Game recognition is heuristic and starts when a recognized game gets foreground focus; it does not claim to identify every game or to overlay exclusive fullscreen applications.

## Mouse interaction and streamer mode

- **Gaming click-through** is on by default: while a recognized game is focused, the layered mascot window passes pointer input through. Alt-Tab restores normal dragging and clicking. Use the tray to disable it.
- **Mouse interaction** is on by default when idle on the desktop. Nearby movement changes the eyes, a quick approach startles Sob7i, and lingering nearby triggers a wave. Click to high-five/cheer. It is suspended during gameplay, streaming, reminders, dragging and animation pause.
- **Streamer mode...** is opt-in. On the streaming computer, open OBS Studio 28+ and enable the authenticated WebSocket server under Tools. Enter its private LAN IPv4 address, port (default 4455), password and optional exact BRB scene name in Sob7i's tray settings. Keep authentication enabled; do not expose this port to the Internet.
- A live broadcast puts Sob7i in headset mode; live gaming uses a seated headset/controller pose. The configured BRB scene triggers the snack pose when not actively gaming; a confirmed stream stop waves goodbye. A disconnected OBS returns to ordinary behavior. Reminders wait during active broadcasting until BRB or stop. No Twitch account integration or OBS control commands are used.
- The observer uses an authenticated persistent WebSocket, reads stream and scene status every two seconds, and retries offline connections. The OBS password is protected with Windows DPAPI (current account); re-enter it after moving settings to a different Windows account or PC.

## Smart reminders

Open **Smart reminders...** in the tray. Enable the water or stretch presets, or add up to 12 custom reminders (message and interval in minutes). Presets start disabled; editing a valid interval automatically turns that reminder on. Uncheck **On** to disable it. Manual moods and paused animation do not suppress reminder cards. The app counts active PC time, queues due reminders during games until a break, and hides reminders while you are away or the buddy is hidden. The water and stretch reminders have unique animated poses. Click **Done** to start the next interval or **Snooze 5 min** to postpone by five minutes of active use. Only one reminder appears at a time.

Reminder preferences are stored locally beside the EXE. Countdown progress starts fresh at app launch; no accounts, background service or network are required for reminders.

## Local development
Run **Build-and-Run.cmd** on Windows, or **Build-Portable.cmd** to produce the single EXE under `dist\Portable`. This uses Windows' .NET Framework C# compiler and WPF. The ordinary local development build has no trusted release signing key, so automatic downloads are intentionally unavailable until a signed build is created.

Run `Test-Physics.cmd`, `Test-Startup.cmd`, `Test-Interactions.cmd` and `Test-Updates.cmd` from Command Prompt. Startup tests exercise a separate test registry key, not the real Windows autostart list. Physics tests cover gravity, throw velocity, side/ceiling collisions, taskbar contact, grounded settling, and stale pointer samples; the second checks signed manifest authentication, modification rejection, wrong signer and payload hash rejection.

## Maintainer: enable signed releases (once)

1. Make this repository Public so end users can download without credentials.
2. On your own Windows PC, run **Create-Signing-Key.cmd** once. It generates an RSA private key outside the repo at `%USERPROFILE%\.sob7i-buddy-signing\private-key.xml`. Back this up securely. Do not commit it, send it in chat, or regenerate it for an established channel.
3. In the repository's **Settings > Secrets and variables > Actions**, create the secret **SOB7I_SIGNING_KEY_XML** or edit the existing secret. Run **Copy-Signing-Key.cmd** to copy a validated single-line Base64 representation of the original key to the clipboard, then paste it into the secret. Raw XML is also accepted, but Base64 is recommended to avoid copy/paste damage. Clear the clipboard afterwards. Never put it in a source file. Enable GitHub Actions if required.
4. Open **Actions > Signed Windows release > Run workflow**, select main, and run it. Alternatively push a new tag matching `src/AssemblyInfo.cs` (currently `v0.7.0`), or deliberately publish a new version by adding `Release-Notes/v<version>.md` on main after bumping the assembly version. Ordinary main commits do not publish releases. The release notes file is used as the GitHub release description. The workflow builds on Windows, runs tests, embeds the public key and signs a version/hash/size manifest, then publishes only the EXE in Releases and separately publishes an atomic signed manifest to the update-feed branch. GitHub automatically adds its own source-code archive links; users ignore those. Subsequent runs with a new assembly version publish updates in the same way. Bump the AssemblyInfo and app manifest versions before each tag, with a zero fourth segment.

For an offline maintainer build, run `Release-Tools/Build-SignedRelease.ps1` on Windows with the same private key. It creates the EXE and an updater metadata envelope in `dist\v<version>`. Publish the EXE to a matching release and update the feed with latest.txt; use the workflow to do both automatically.

A first signed release is needed to bootstrap automatic updates; unsigned development builds do not fetch/execute remote code. Every update checks the embedded RSA trust key, HTTPS source, signed version, size, SHA-256, and the executable assembly version before it is staged and again before installation. Keep the same signing key for subsequent releases. The signing scheme authenticates this application's updater; it is not an Authenticode certificate and Windows may still display SmartScreen for unsigned executables.

## Portable startup testing

The Windows build workflow copies only Sob7iBuddy.exe to a new folder containing spaces and non-ASCII characters, uses a different working directory, and launches it with default settings. It checks both development and signed builds without checking for updates or requiring a previous installation. If startup fails on a user's PC, report the full message and error.log (or the temporary diagnostic path displayed in the message). Windows 10/11 with .NET Framework 4.8 is required.

## Validation
Windows CI runs physics and update manifest tests, compiles the portable executable, and checks startup in a clean directory. Official releases are published with signed update metadata; verify actual Windows sign-in and game-specific behavior on-device as well.
