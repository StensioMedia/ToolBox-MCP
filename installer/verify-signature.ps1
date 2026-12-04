param([Parameter(Mandatory)][string]$File)
$ErrorActionPreference = 'Stop'
$signature = Get-AuthenticodeSignature -LiteralPath $File
if ($signature.Status -ne 'Valid' -or !$signature.TimeStamperCertificate) {
    throw "Giltig tidsstämplad Authenticode-signatur saknas på $File ($($signature.Status))."
}
$publisher = $signature.SignerCertificate.GetNameInfo(
    [System.Security.Cryptography.X509Certificates.X509NameType]::SimpleName, $false)
if ($publisher -cne 'Stensiö Media Enterprise AB') { throw "Oväntad utgivare på ${File}: $publisher" }
Write-Host "$File — $publisher — giltig signatur med tidsstämpel"
