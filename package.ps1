# Build a per-user Windows Installer package from the verified portable executable.
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$payload=@(
    @{ Id='GlowRelay.exe'; Path='GlowRelay.exe'; Component='App' }
    @{ Id='Identity.msix'; Path='build\GlowRelay.SetupIdentity.msix'; Name='GlowRelay.Identity.msix'; Component='App' }
    @{ Id='Identity.cer'; Path='build\GlowRelay.Identity.cer'; Component='App' }
    @{ Id='RegisterLighting'; Path='installer\Register-Lighting.ps1'; Component='App' }
    @{ Id='GlowRelay.png'; Path='assets\GlowRelay.png'; Component='Logo' }
)
$tempFolder=Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Temp'
$stage=Join-Path $tempFolder ("GlowRelay-msi-"+[guid]::NewGuid())
[void](New-Item -ItemType Directory $stage)
$msi=Join-Path $stage 'GlowRelay.msi'
$cab=Join-Path $stage 'app.cab'
$directives=@('.Set Cabinet=ON','.Set Compress=ON','.Set CompressionType=MSZIP',
    '.Set CabinetNameTemplate=app.cab','.Set DiskDirectoryTemplate=.',
    '.Set MaxDiskSize=0','.Set InfFileName=app.inf','.Set RptFileName=app.rpt')
$files=@()
foreach($file in $payload){
    $source=Get-Item -LiteralPath $file.Path
    $name=if($file.Name){$file.Name}else{$source.Name}
    Copy-Item -LiteralPath $source.FullName -Destination (Join-Path $stage $file.Id)
    $directives+=$file.Id
    $files+="$($file.Id)|$($file.Component)|$name|$($source.Length)|||512|$($files.Count+1)"
}
[IO.File]::WriteAllLines((Join-Path $stage 'app.ddf'),[string[]]$directives,[Text.Encoding]::ASCII)
Push-Location $stage
try { & makecab.exe /F app.ddf | Out-Null }
finally { Pop-Location }
if($LASTEXITCODE){throw 'Cannot compress payload'}
$installer=New-Object -ComObject WindowsInstaller.Installer
$db=$installer.OpenDatabase($msi,3)
function Import-Table($name,$columns,$types,$primary,[string[]]$rows){
    $lines=@($columns,$types,"$name|$primary")+$rows
    $content=($lines -replace '\|',"`t") -join "`r`n"
    [IO.File]::WriteAllText((Join-Path $stage "$name.idt"),$content+"`r`n",[Text.Encoding]::ASCII)
    $db.Import($stage,"$name.idt")
}
Import-Table Property 'Property|Value' 's72|l0' Property @(
'ProductCode|{455A3BA9-2AD5-43B4-AAFA-E7F89DF56953}','ProductVersion|1.5.0','ProductName|GlowRelay',
'Manufacturer|GlowRelay','ProductLanguage|1033','UpgradeCode|{B7014A13-C231-463A-ABF5-77CC53E928A9}','ARPNOMODIFY|1','SecureCustomProperties|OLDGLOWRELAY')
Import-Table Upgrade 'UpgradeCode|VersionMin|VersionMax|Language|Attributes|Remove|ActionProperty' 's38|S20|S20|S255|i4|S255|s72' 'UpgradeCode|VersionMin|VersionMax|Language|Attributes' @(
'{B7014A13-C231-463A-ABF5-77CC53E928A9}||1.5.0||0||OLDGLOWRELAY')
Import-Table Directory 'Directory|Directory_Parent|DefaultDir' 's72|S72|l255' Directory @(
'TARGETDIR||SourceDir','LocalAppDataFolder|TARGETDIR|.','Apps|LocalAppDataFolder|Programs','INSTALLDIR|Apps|GlowRelay',
'AssetsDir|INSTALLDIR|assets','System64Folder|TARGETDIR|.','ProgramMenuFolder|TARGETDIR|.')
Import-Table Signature 'Signature|FileName|MinVersion|MaxVersion|MinSize|MaxSize|MinDate|MaxDate|Languages' 's72|s255|S20|S20|I4|I4|I4|I4|S255' Signature @()
Import-Table AppSearch 'Property|Signature_' 's72|s72' 'Property|Signature_' @('INSTALLDIR|SavedInstallDir')
Import-Table RegLocator 'Signature_|Root|Key|Name|Type' 's72|i2|s255|S255|I2' Signature_ @('SavedInstallDir|1|Software\GlowRelay\Installer|InstallLocation|18')
Import-Table Feature 'Feature|Feature_Parent|Title|Description|Display|Level|Directory_|Attributes' 's38|S38|L64|L255|I2|i2|S72|i2' Feature @('Main||GlowRelay|Light in Perfect Sync|1|1|INSTALLDIR|0')
Import-Table Component 'Component|ComponentId|Directory_|Attributes|Condition|KeyPath' 's72|S38|s72|i2|S255|S72' Component @(
'App|{BD1B81D4-B42A-4FDA-9B1A-EFFCF98AF82D}|INSTALLDIR|260||UserKey','Logo|{94B39460-67CA-4B55-9B7C-AA1051C77FB9}|AssetsDir|260||LogoKey')
Import-Table Registry 'Registry|Root|Key|Name|Value|Component_' 's72|i2|l255|L255|L0|s72' Registry @(
'UserKey|1|Software\GlowRelay\Installer|InstallLocation|[INSTALLDIR]|App','LogoKey|1|Software\GlowRelay\Installer|LogoPath|[#GlowRelay.png]|Logo')
Import-Table FeatureComponents 'Feature_|Component_' 's38|s72' 'Feature_|Component_' @('Main|App','Main|Logo')
Import-Table File 'File|Component_|FileName|FileSize|Version|Language|Attributes|Sequence' 's72|s72|l255|i4|S72|S20|I2|i4' File $files
Import-Table Media 'DiskId|LastSequence|DiskPrompt|Cabinet|VolumeLabel|Source' 'i2|i4|L64|S255|S32|S72' DiskId @("1|$($files.Count)||#app.cab||")
Import-Table Shortcut 'Shortcut|Directory_|Name|Component_|Target|Arguments|Description|Hotkey|Icon_|IconIndex|ShowCmd|WkDir' 's72|s72|l128|s72|s72|S255|L255|I2|S72|I2|I2|S72' Shortcut @('Launch|ProgramMenuFolder|GlowRelay|App|[#GlowRelay.exe]||Light in Perfect Sync||||1|INSTALLDIR')
$registerCommand='"[System64Folder]WindowsPowerShell\v1.0\powershell.exe" -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "[#RegisterLighting]"'
Import-Table CustomAction 'Action|Type|Source|Target' 's72|i2|S72|S255' Action @(
'ClearStartup|18|GlowRelay.exe|--unregister-startup',
"RegisterLighting|1058|INSTALLDIR|$registerCommand",
"UnregisterLighting|1122|INSTALLDIR|$registerCommand -Uninstall",
"RollbackLighting|1378|INSTALLDIR|$registerCommand -Uninstall")
Import-Table InstallExecuteSequence 'Action|Condition|Sequence' 's72|S255|i2' Action @(
'FindRelatedProducts||200','AppSearch||400','CostInitialize||800','FileCost||900','CostFinalize||1000','InstallValidate||1400',
'InstallInitialize||1500','RemoveExistingProducts||1510','ProcessComponents||1600',
'ClearStartup|REMOVE~="ALL" AND ?App=3|3100','RemoveRegistryValues||2600','RemoveShortcuts||3200',
'UnregisterLighting|WindowsBuild >= 22621 AND REMOVE~="ALL" AND ?App=3|3400','RemoveFiles||3500','InstallFiles||4000',
'RollbackLighting|WindowsBuild >= 22621 AND NOT Installed AND $App=3|4090','RegisterLighting|WindowsBuild >= 22621 AND $App=3|4100',
'CreateShortcuts||4500','WriteRegistryValues||5000','RegisterUser||6000','RegisterProduct||6100','PublishFeatures||6300','PublishProduct||6400','InstallFinalize||6600')
Import-Table AdminExecuteSequence 'Action|Condition|Sequence' 's72|S255|i2' Action @(
'CostInitialize||800','FileCost||900','CostFinalize||1000','InstallValidate||1400','InstallInitialize||1500','InstallAdminPackage||3900','InstallFiles||4000','InstallFinalize||6600')
$rec=$installer.CreateRecord(2)
$rec.StringData(1)='app.cab'
$rec.SetStream(2,$cab)
$v=$db.OpenView('INSERT INTO `_Streams` (`Name`,`Data`) VALUES (?,?)')
$v.Execute($rec)
$summary=$db.SummaryInformation(20)
$summary.Property(2)='Installation Database'
$summary.Property(3)='GlowRelay'
$summary.Property(4)='GlowRelay'
$summary.Property(7)='x64;1033'
$summary.Property(9)='{'+[guid]::NewGuid().ToString().ToUpperInvariant()+'}'
$summary.Property(14)=200
$summary.Property(15)=10
$summary.Persist()
$db.Commit()
Copy-Item -LiteralPath $msi -Destination (Join-Path $PSScriptRoot 'GlowRelay.msi') -Force
'Built GlowRelay.msi'




