param([string]$KeyPath = (Join-Path $env:USERPROFILE '.sob7i-buddy-signing\private-key.xml'))
$ErrorActionPreference = 'Stop'
if (!(Test-Path -LiteralPath $KeyPath -PathType Leaf)) {
    throw 'Original signing key not found. Run Create-Signing-Key.cmd only if no key has ever been created.'
}
$rsa = New-Object System.Security.Cryptography.RSACryptoServiceProvider -ArgumentList (New-Object System.Security.Cryptography.CspParameters -ArgumentList 24)
$rsa.PersistKeyInCsp = $false
try {
    $xml = [IO.File]::ReadAllText($KeyPath)
    $rsa.FromXmlString($xml)
    if ($rsa.PublicOnly -or $rsa.KeySize -lt 2048) { throw 'This is not a supported private RSA key.' }
    $value = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($rsa.ToXmlString($true)))
    Set-Clipboard -Value $value
    Write-Host 'The validated, single-line key is copied to your clipboard.'
    Write-Host 'Paste it into the existing GitHub Actions secret SOB7I_SIGNING_KEY_XML, then clear your clipboard.'
    Write-Host 'Do not paste the secret into a chat, issue, or source file.'
} finally {
    $rsa.Dispose()
    $xml = $null
    $value = $null
}
