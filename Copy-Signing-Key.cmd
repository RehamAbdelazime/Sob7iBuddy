@echo off
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Release-Tools\Copy-SigningKey.ps1"
if errorlevel 1 echo Key copy did not complete.
pause
