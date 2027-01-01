param([Parameter(Mandatory=$true)][string]$Executable)
$ErrorActionPreference = 'Stop'
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if (!(Test-Path (Join-Path $fx 'csc.exe'))) { $fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319' }
$source = Join-Path $PSScriptRoot '..\tests\VisualRegression.cs'
$test = Join-Path $env:RUNNER_TEMP 'Sob7iVisualRegression.exe'
$refs = @('WindowsBase.dll','PresentationCore.dll','PresentationFramework.dll') | ForEach-Object {
    $p = Join-Path (Join-Path $fx 'WPF') $_
    if (!(Test-Path $p)) { $p = Join-Path $fx $_ }
    '/reference:' + $p
}
$output = Join-Path (Get-Location) 'dist\VisualRegression'
New-Item -ItemType Directory -Path $output -Force | Out-Null
& (Join-Path $fx 'csc.exe') /nologo /target:exe /langversion:5 "/out:$test" @refs "/reference:$(Join-Path $fx 'System.Xaml.dll')" "/reference:$(Join-Path $fx 'System.Windows.Forms.dll')" "/reference:$(Join-Path $fx 'System.Drawing.dll')" $source
if ($LASTEXITCODE -ne 0) { throw 'Could not compile visual regression harness.' }
& $test (Resolve-Path $Executable).Path $output
if ($LASTEXITCODE -ne 0) { throw 'Actual WPF visual regression failed.' }
