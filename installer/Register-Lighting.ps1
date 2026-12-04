param([switch]$Uninstall)
$ErrorActionPreference = 'Stop'
$family = 'GlowRelay.LightControl_67rv1g9vfngvc'
$manager = [Windows.Management.Deployment.PackageManager,Windows.Management.Deployment,ContentType=WindowsRuntime]::new()
function RegisteredPackage {
    $p = Get-AppxPackage -Name GlowRelay.LightControl | Where-Object PackageFamilyName -eq $family
    if ($p) { $manager.FindPackageForUser('', $p.PackageFullName) }
}
$registered = RegisteredPackage
if ($Uninstall) {
    if ($registered -and $registered.EffectiveExternalPath -eq $PSScriptRoot) {
        Remove-AppxPackage $registered.Id.FullName
    }
    return
}
$cert = [Security.Cryptography.X509Certificates.X509Certificate2]::new((Join-Path $PSScriptRoot 'GlowRelay.Identity.cer'))
if ($cert.Thumbprint -ne 'D600154668D9D597037B8CC2971F939D728A4B4F') { throw 'Unexpected GlowRelay signing certificate.' }
function CertificateIsTrusted {
    $store = [Security.Cryptography.X509Certificates.X509Store]::new('TrustedPeople','LocalMachine')
    $store.Open('ReadOnly')
    try { return $store.Certificates.Find('FindByThumbprint', $cert.Thumbprint, $false).Count -gt 0 }
    finally { $store.Close() }
}
if (!(CertificateIsTrusted)) {
    # Pass only the pinned public certificate to the elevated process.
    $public = [Convert]::ToBase64String($cert.RawData)
    $command = @"
`$ErrorActionPreference='Stop'
`$store=[Security.Cryptography.X509Certificates.X509Store]::new('TrustedPeople','LocalMachine')
`$store.Open('ReadWrite')
try { `$store.Add([Security.Cryptography.X509Certificates.X509Certificate2]::new([Convert]::FromBase64String('$public'))) } finally { `$store.Close() }
"@
    $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($command))
    $result = Start-Process "$PSHOME\powershell.exe" -Verb RunAs -WindowStyle Hidden -ArgumentList "-NoProfile -EncodedCommand $encoded" -Wait -PassThru
    if ($result.ExitCode -or !(CertificateIsTrusted)) { throw 'Certificate installation failed.' }
}
if (!$registered -or $registered.EffectiveExternalPath -ne $PSScriptRoot -or $registered.Id.Version.Build -lt 1) {
    Add-AppxPackage -Path (Join-Path $PSScriptRoot 'GlowRelay.Identity.msix') -ExternalLocation $PSScriptRoot -ForceUpdateFromAnyVersion -ErrorAction Stop
}
$registered = RegisteredPackage
if (!$registered -or $registered.EffectiveExternalPath -ne $PSScriptRoot) { throw 'Windows did not register GlowRelay at the installation path.' }
$probe = Start-Process (Join-Path $PSScriptRoot 'GlowRelay.exe') -ArgumentList '--check-lighting-identity' -WindowStyle Hidden -Wait -PassThru
if ($probe.ExitCode -ne 0) { throw "GlowRelay did not start with its Windows package identity (exit $($probe.ExitCode))." }
