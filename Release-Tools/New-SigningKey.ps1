param([string]$KeyPath = (Join-Path $env:USERPROFILE '.sob7i-buddy-signing\private-key.xml'))
$ErrorActionPreference = 'Stop'
$KeyPath = [IO.Path]::GetFullPath($KeyPath)
$project = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..')).TrimEnd('\') + '\'
if ($KeyPath.StartsWith($project, [StringComparison]::OrdinalIgnoreCase)) { throw 'Store private signing keys outside the repository.' }
if (Test-Path -LiteralPath $KeyPath) { throw 'Signing key already exists. Never regenerate it for an existing release channel.' }
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($KeyPath)) | Out-Null
$rsa = New-Object System.Security.Cryptography.RSACryptoServiceProvider -ArgumentList 3072,(New-Object System.Security.Cryptography.CspParameters -ArgumentList 24)
$rsa.PersistKeyInCsp = $false
try {
    [IO.File]::WriteAllText($KeyPath, $rsa.ToXmlString($true), (New-Object Text.UTF8Encoding -ArgumentList $false))
    Write-Host ('Private key saved locally: ' + $KeyPath)
    Write-Host 'Back it up securely. Do not commit it or paste it into chat. Add its XML content to the GitHub Actions secret SOB7I_SIGNING_KEY_XML.'
} finally { $rsa.Dispose() }
