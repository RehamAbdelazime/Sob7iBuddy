@echo off
setlocal
call "%~dp0Build.cmd"
if errorlevel 1 exit /b 1
if not exist "%~dp0dist\Portable" mkdir "%~dp0dist\Portable"
copy /Y "%~dp0Sob7iBuddy.exe" "%~dp0dist\Portable\Sob7iBuddy.exe" >nul
if errorlevel 1 exit /b 1
echo Portable EXE ready: dist\Portable\Sob7iBuddy.exe
exit /b 0
