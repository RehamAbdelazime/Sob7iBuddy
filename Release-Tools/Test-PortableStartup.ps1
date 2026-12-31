param([Parameter(Mandatory=$true)][string]$Executable, [switch]$Signed)
$ErrorActionPreference = 'Stop'
$root = Join-Path $env:TEMP ('Sob7i portable test ' + [Guid]::NewGuid().ToString('N'))
$folder = Join-Path $root ('New PC ' + [char]0x0635 + [char]0x0628 + [char]0x062D + [char]0x064A)
$cwd = Join-Path $root 'Different working directory'
[IO.Directory]::CreateDirectory($folder) | Out-Null
[IO.Directory]::CreateDirectory($cwd) | Out-Null
$exe = Join-Path $folder 'Sob7iBuddy.exe'
Copy-Item -LiteralPath $Executable -Destination $exe
$arg = if ($Signed) { '--signed-smoke-test' } else { '--portable-smoke-test' }
$process = $null
try {
    $process = Start-Process -FilePath $exe -ArgumentList $arg -WorkingDirectory $cwd -PassThru
    if (!$process.WaitForExit(30000)) {
        $process.Kill()
        throw 'Portable startup test timed out.'
    }
    if ($process.ExitCode -ne 0) {
        $log = Join-Path $folder 'error.log'
        if (Test-Path -LiteralPath $log) { Get-Content -LiteralPath $log | Write-Host }
        throw ('Portable startup failed with exit code ' + $process.ExitCode)
    }
    if (!(Test-Path -LiteralPath (Join-Path $folder 'Sob7iBuddy.settings.txt'))) { throw 'Portable settings were not saved beside the EXE.' }
    if (Test-Path -LiteralPath (Join-Path $cwd 'Sob7iBuddy.settings.txt')) { throw 'Settings incorrectly followed working directory.' }
    Write-Host 'Portable startup passed with only the EXE in a new folder and a different working directory.'
} finally {
    if ($null -ne $process) {
        if (!$process.HasExited) { $process.Kill(); $process.WaitForExit() }
        $process.Dispose()
    }
    Remove-Item -LiteralPath $root -Recurse -Force
}
