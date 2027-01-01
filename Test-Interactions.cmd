@echo off
setlocal
pushd "%~dp0"
set "FX=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%FX%\csc.exe" set "FX=%WINDIR%\Microsoft.NET\Framework\v4.0.30319"
if not exist "%FX%\csc.exe" (
    echo .NET Framework C# compiler missing.
    popd
    exit /b 1
)
set "TEST_EXE=%TEMP%\Sob7iInteractionTests-%RANDOM%%RANDOM%.exe"
"%FX%\csc.exe" /nologo /target:exe /out:"%TEST_EXE%" /langversion:5 /reference:"%FX%\System.Web.Extensions.dll" /reference:"%FX%\System.Security.dll" "src\PointerInteraction.cs" "src\ObsOptions.cs" "src\ObsClient.cs" "tests\InteractionTests.cs"
if errorlevel 1 (
    popd
    exit /b 1
)
"%TEST_EXE%"
set "RESULT=%ERRORLEVEL%"
del "%TEST_EXE%" >nul 2>&1
popd
exit /b %RESULT%
