@echo off
setlocal
pushd "%~dp0"
set "FX=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%FX%\csc.exe" set "FX=%WINDIR%\Microsoft.NET\Framework\v4.0.30319"
if not exist "%FX%\csc.exe" goto :missing
set "WPF=%FX%\WPF"
set "WB=%WPF%\WindowsBase.dll"
if not exist "%WB%" set "WB=%FX%\WindowsBase.dll"
set "PC=%WPF%\PresentationCore.dll"
if not exist "%PC%" set "PC=%FX%\PresentationCore.dll"
set "PF=%WPF%\PresentationFramework.dll"
if not exist "%PF%" set "PF=%FX%\PresentationFramework.dll"
if not exist "%WB%" goto :missing
if not exist "%PC%" goto :missing
if not exist "%PF%" goto :missing
echo Building Sob7i Buddy...
"%FX%\csc.exe" /nologo /target:winexe /platform:anycpu /optimize+ /langversion:5 /out:"Sob7iBuddy.exe" ^
 /win32manifest:"app.manifest" /win32icon:"Assets\sob7i.ico" ^
 /reference:"%WB%" /reference:"%PC%" /reference:"%PF%" ^
 /reference:"%FX%\System.Xaml.dll" /reference:"%FX%\System.dll" /reference:"%FX%\System.Core.dll" /reference:"%FX%\System.Xml.dll" ^
 /reference:"%FX%\System.Windows.Forms.dll" /reference:"%FX%\System.Drawing.dll" /reference:"%FX%\System.Web.Extensions.dll" /reference:"%FX%\System.Security.dll" ^
 /resource:"Assets\idle.png",Sob7iBuddy.Assets.idle.png ^
 /resource:"Assets\poses.png",Sob7iBuddy.Assets.poses.png ^
 /resource:"Assets\walk.png",Sob7iBuddy.Assets.walk.png ^
 /resource:"Assets\interactions.png",Sob7iBuddy.Assets.interactions.png ^
 /resource:"Assets\physics.png",Sob7iBuddy.Assets.physics.png ^
 /resource:"Assets\airborne.png",Sob7iBuddy.Assets.airborne.png ^
 /resource:"Assets\snack.png",Sob7iBuddy.Assets.snack.png ^
 /resource:"Assets\reminders.png",Sob7iBuddy.Assets.reminders.png ^
 /resource:"Assets\celebrate.png",Sob7iBuddy.Assets.celebrate.png ^
 /resource:"Assets\sob7i.ico",Sob7iBuddy.Assets.sob7i.ico ^
 /resource:"Assets\update-config.txt",Sob7iBuddy.Assets.update-config.txt ^
 "src\Program.cs" "src\AssemblyInfo.cs" "src\Native.cs" "src\BuddySettings.cs" "src\SpriteLibrary.cs" "src\WalkAnimation.cs" "src\BuddyWindow.cs" "src\BuddyController.cs" "src\DropPhysics.cs" "src\GamingMode.cs" "src\Reminders.cs" "src\ReminderSettingsDialog.cs" "src\ReminderPopup.cs" "src\PortablePaths.cs" "src\StartupRegistration.cs" "src\PointerInteraction.cs" "src\ObsOptions.cs" "src\ObsClient.cs" "src\ObsSettingsDialog.cs" "src\UpdateManifest.cs" "src\UpdateService.cs"
if errorlevel 1 goto :failed
echo Build complete: Sob7iBuddy.exe
popd
exit /b 0
:missing
echo Windows .NET Framework 4.x with WPF and C# compiler could not be found.
echo Enable or repair .NET Framework 4.8 in Windows, then retry.
popd
exit /b 1
:failed
echo Build failed. Close a running copy of Sob7i Buddy and retry.
popd
exit /b 1
