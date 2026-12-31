@echo off
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Release-Tools\New-SigningKey.ps1"
if errorlevel 1 echo Key generation did not complete.
pause
