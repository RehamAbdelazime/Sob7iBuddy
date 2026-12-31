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
    # Accept the original XML secret or its one-line Base64 representation.
    # Do not print the input or the underlying XML parser exception.
    try {
        $keyXml = $keyXml.Trim().TrimStart([char]0xFEFF).Trim()
        if (!$keyXml.StartsWith('<')) {
            $keyXml = (New-Object Text.UTF8Encoding -ArgumentList $false,$true).GetString([Convert]::FromBase64String($keyXml))
        }
        $rsa.FromXmlString($keyXml)
        if ($rsa.PublicOnly -or $rsa.KeySize -lt 2048) { throw 'Not a private RSA key.' }
    } catch {
        throw 'Invalid release signing secret. Run Copy-Signing-Key.cmd on the PC that generated the original key, then replace SOB7I_SIGNING_KEY_XML with the one-line clipboard value.'
    }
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
    # Publish one atomic metadata envelope to the update-feed branch, not
    # as a public release download. Only the EXE is a Release asset.
    $bundle = "manifest=" + [Convert]::ToBase64String($manifest) + "`nsignature=" + [Convert]::ToBase64String($signature) + "`n"
    [IO.File]::WriteAllText((Join-Path $output 'latest.txt'), $bundle, $encoding)
    Write-Host ('Signed release ready: ' + $output)
} finally {
    [IO.File]::WriteAllBytes($config, $original)
    $rsa.Dispose()
    $keyXml = $null
}
