@echo off
setlocal
call "%~dp0Build.cmd"
if errorlevel 1 (
    echo.
    pause
    exit /b 1
)
start "" "%~dp0Sob7iBuddy.exe"
exit /b 0
