param(
    [string]$From = 'v0.3.0',
    [string]$To = 'v0.3.3'
)
$ErrorActionPreference = 'Stop'
$root = Join-Path $env:RUNNER_TEMP ('Sob7i published update ' + [Guid]::NewGuid().ToString('N'))
$folder = Join-Path $root ('Portable copy ' + [char]0x0635 + [char]0x0628 + [char]0x062D + [char]0x064A)
$outside = Join-Path $root 'Different working directory'
$reference = Join-Path $root 'Expected release'
$null = New-Item -ItemType Directory -Path $folder,$outside,$reference -Force
$exe = Join-Path $folder 'Sob7iBuddy.exe'
$stage = Join-Path $folder '.sob7i-update'
$settings = Join-Path $folder 'Sob7iBuddy.settings.txt'
$old = $null
$launch = $null

function Assert([bool]$Condition, [string]$Message) {
    if (!$Condition) { throw $Message }
}
function VersionOf([string]$File) {
    return 'v' + [Reflection.AssemblyName]::GetAssemblyName($File).Version.ToString(3)
}
function HashOf([string]$File) {
    return (Get-FileHash -LiteralPath $File -Algorithm SHA256).Hash
}
function Wait-For([scriptblock]$Condition, [int]$Seconds, [string]$Message) {
    $watch = [Diagnostics.Stopwatch]::StartNew()
    do {
        if (& $Condition) { return }
        Start-Sleep -Milliseconds 400
    } while ($watch.Elapsed.TotalSeconds -lt $Seconds)
    throw $Message
}
function Find-App {
    @(Get-CimInstance Win32_Process -Filter "Name='Sob7iBuddy.exe'" |
        Where-Object { $_.ExecutablePath -eq $exe })
}
function Show-Diagnostics {
    foreach ($log in @('error.log','Sob7iBuddy.update.log')) {
        $path = Join-Path $folder $log
        if (Test-Path -LiteralPath $path) {
            Write-Host "--- $log ---"
            Get-Content -LiteralPath $path | Write-Host
        }
    }
}

try {
    # Only the actual published binaries are used; no locally rebuilt EXE.
    gh release download $From --repo $env:GITHUB_REPOSITORY --pattern Sob7iBuddy.exe --dir $folder
    Assert ($LASTEXITCODE -eq 0 -and (Test-Path -LiteralPath $exe)) "Could not download $From."
    gh release download $To --repo $env:GITHUB_REPOSITORY --pattern Sob7iBuddy.exe --dir $reference
    Assert ($LASTEXITCODE -eq 0) "Could not download $To."
    $expected = Join-Path $reference 'Sob7iBuddy.exe'
    Assert ((VersionOf $exe) -eq $From) 'Unexpected starting assembly version.'
    Assert ((VersionOf $expected) -eq $To) 'Unexpected target assembly version.'
    $oldHash = HashOf $exe
    $newHash = HashOf $expected
    Assert (!(Test-Path -LiteralPath $settings)) 'Test did not start with a clean portable copy.'

    # Let the original release do its own normal automatic network check.
    # No manual manifest injection and no test mode.
    $old = Start-Process -FilePath $exe -WorkingDirectory $outside -PassThru
    Wait-For {
        $old.Refresh()
        if ($old.HasExited) { throw 'Old release exited before completing its update check.' }
        if (Test-Path -LiteralPath (Join-Path $folder 'error.log')) { throw 'Old release produced a startup error.' }
        (Test-Path -LiteralPath (Join-Path $stage 'pending.exe')) -and
        (Test-Path -LiteralPath (Join-Path $stage 'update-manifest.txt')) -and
        (Test-Path -LiteralPath (Join-Path $stage 'update-manifest.sig'))
    } 90 'Old release did not download and verify a real update in time.'
    $pending = Join-Path $stage 'pending.exe'
    Assert ((VersionOf $pending) -eq $To) 'The app staged an unexpected version.'
    Assert ((HashOf $pending) -eq $newHash) 'Staged bytes differ from official release.'
    Assert ((HashOf $exe) -eq $oldHash) 'Running EXE was modified before exit.'
    Write-Host "$From automatically downloaded and verified $To while running."

    # Save a representative preference file and simulate ending the old
    # process after download. A regular subsequent launch must perform the
    # real pending-update installation and restart without user interaction.
    [IO.File]::WriteAllText($settings, "Height=200`r`nAutoWalk=False`r`nTopmost=True`r`nHideInFullscreen=False`r`nAutoUpdate=True`r`n")
    $settingsHash = HashOf $settings
    Stop-Process -Id $old.Id -Force
    $old.WaitForExit()
    $launch = Start-Process -FilePath $exe -WorkingDirectory $outside -PassThru

    Wait-For {
        try {
            (Test-Path -LiteralPath $exe) -and
            ((VersionOf $exe) -eq $To) -and
            ((HashOf $exe) -eq $newHash) -and
            (Test-Path -LiteralPath (Join-Path $stage 'previous.exe'))
        } catch { $false }
    } 45 'The updater did not replace the executable with the published version.'
    Wait-For {
        @(Find-App | Where-Object { $_.ProcessId -ne $launch.Id -and $_.CommandLine -match '--skip-update-once' }).Count -gt 0
    } 20 'Updated application did not restart on its own.'
    Start-Sleep -Seconds 3
    Assert (@(Find-App | Where-Object { $_.ProcessId -ne $launch.Id }).Count -gt 0) 'Updated app did not remain running.'
    Assert (!(Test-Path -LiteralPath (Join-Path $folder 'error.log'))) 'Updated app reported a startup error.'
    Assert ((HashOf (Join-Path $stage 'previous.exe')) -eq $oldHash) 'Backup is not the original release.'
    Assert ((HashOf $settings) -eq $settingsHash) 'Update changed the preferences file.'
    Assert (!(Test-Path -LiteralPath (Join-Path $outside 'Sob7iBuddy.settings.txt'))) 'Settings followed the working directory.'
    Show-Diagnostics
    Write-Host "PASS: real $From -> $To automatic update, exact released bytes, automatic restart, preserved settings and correct rollback backup."
} catch {
    Show-Diagnostics
    throw
} finally {
    # Only clean up processes from this isolated temporary installation.
    Get-CimInstance Win32_Process -Filter "Name='Sob7iBuddy.exe' OR Name='Sob7iBuddy.Apply.exe'" |
        Where-Object { $_.ExecutablePath -and $_.ExecutablePath.StartsWith($folder + '\', [StringComparison]::OrdinalIgnoreCase) } |
        ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
    Start-Sleep -Milliseconds 500
    Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
}
