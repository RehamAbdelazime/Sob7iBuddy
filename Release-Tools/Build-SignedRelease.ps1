param(
    [string]$Repository = 'RehamAbdelazime/Sob7iBuddy',
    [string]$KeyPath = (Join-Path $env:USERPROFILE '.sob7i-buddy-signing\private-key.xml'),
    [string]$ExpectedTag = ''
)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
if ($Repository -notmatch '^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$') { throw 'Invalid GitHub owner/repository.' }
$keyXml = $env:SOB7I_SIGNING_KEY_XML
if ([string]::IsNullOrWhiteSpace($keyXml)) {
    if (!(Test-Path -LiteralPath $KeyPath)) { throw 'No signing key. Run New-SigningKey.ps1 first.' }
    $keyXml = [IO.File]::ReadAllText($KeyPath)
}
$config = Join-Path $root 'Assets\update-config.txt'
$original = [IO.File]::ReadAllBytes($config)
$encoding = New-Object Text.UTF8Encoding -ArgumentList $false
$rsa = New-Object System.Security.Cryptography.RSACryptoServiceProvider -ArgumentList (New-Object System.Security.Cryptography.CspParameters -ArgumentList 24)
$rsa.PersistKeyInCsp = $false
try {
    $rsa.FromXmlString($keyXml)
    if ($rsa.PublicOnly -or $rsa.KeySize -lt 2048) { throw 'A private RSA key of at least 2048 bits is required.' }
    [IO.File]::WriteAllText($config, ("repository=" + $Repository + "`npublicKey=" + $rsa.ToXmlString($false) + "`n"), $encoding)
    & (Join-Path $root 'Build.cmd')
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    $exe = Join-Path $root 'Sob7iBuddy.exe'
    $version = [Reflection.AssemblyName]::GetAssemblyName($exe).Version
    if ($version.Revision -ne 0) { throw 'Release assembly revision must be zero.' }
    $tag = 'v' + $version.ToString(3)
    if ($ExpectedTag -and $ExpectedTag -ne $tag) { throw ('Tag must match AssemblyInfo version: ' + $tag) }
    $output = Join-Path $root ('dist\' + $tag)
    [IO.Directory]::CreateDirectory($output) | Out-Null
    Copy-Item -LiteralPath $exe -Destination (Join-Path $output 'Sob7iBuddy.exe') -Force
    $hash = (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash
    $size = (Get-Item -LiteralPath $exe).Length
    $manifest = $encoding.GetBytes("version=$($version.ToString(3))`nsha256=$hash`nsize=$size`n")
    $signature = $rsa.SignData($manifest, [Security.Cryptography.CryptoConfig]::MapNameToOID('SHA256'))
    [IO.File]::WriteAllBytes((Join-Path $output 'update-manifest.txt'), $manifest)
    [IO.File]::WriteAllText((Join-Path $output 'update-manifest.sig'), [Convert]::ToBase64String($signature), $encoding)
    Compress-Archive -LiteralPath (Join-Path $output 'Sob7iBuddy.exe') -DestinationPath (Join-Path $output 'Sob7iBuddy-Portable.zip') -Force
    Write-Host ('Signed release ready: ' + $output)
} finally {
    [IO.File]::WriteAllBytes($config, $original)
    $rsa.Dispose()
    $keyXml = $null
}
