# Windows PowerShell 5.1, STA. Profiles are isolated and the device query is read-only.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework,PresentationCore,System.Xml.Linq
$assembly=[Reflection.Assembly]::LoadFrom((Join-Path (Split-Path $PSScriptRoot) 'GlowRelay.exe'))
$flags=[Reflection.BindingFlags]'NonPublic,Instance'
$static=[Reflection.BindingFlags]'NonPublic,Static'
$root=Join-Path $env:TEMP ("GlowRelay-test-"+[guid]::NewGuid())
$file=Join-Path $root 'state.xml'
$window=New-Object Mach.ConsoleWindow $file
$view=$window.GetType()
function Invoke-View($name,[object[]]$arguments) {
    $method=$view.GetMethods($flags) | Where-Object {$_.Name -eq $name -and $_.GetParameters().Count -eq $arguments.Length} | Select-Object -First 1
    $method.Invoke($window,$arguments)
}
function Field($name){$view.GetField($name,$flags).GetValue($window)}
function Set-Field($name,$value){$view.GetField($name,$flags).SetValue($window,$value)}
$effects=$assembly.GetType('Mach.Effects')
$paint=$effects.GetField('Paint',$static).GetValue($null)
$inputColors=$effects.GetField('InputColors',$static).GetValue($null)
$en=$effects.GetField('English',$static).GetValue($null)
$vi=$effects.GetField('Vietnamese',$static).GetValue($null)
if($en.Length -ne 17 -or $vi.Length -ne 17 -or ($vi -contains '')){throw 'Effect registry/localization'}
$pixels=New-Object 'UInt32[]' 32
$source=New-Object 'UInt32[]' 32
for($i=0;$i -lt 32;$i++){$source[$i]=0x102034}
$inputColors.Invoke($source)
foreach($i in 0..16){
    $paint.Invoke($pixels,32,0,32,$i,0xd7d9cf,1,0.333,0)
    if(($pixels|Measure-Object -Maximum).Maximum -eq 0){throw "No output for mode $i"}
    if($i -eq 14 -and $pixels[16] -ne 0x102034){throw 'Source mapping'}
}
Set-Field 'effect' 16
( Field 'level' ).Value=43
[void](Invoke-View 'ExportData' @(0))
$data=Invoke-View 'ExportData' @(0)
[void](Invoke-View 'AddProfile' @($data,'Bàn thử · bench'))
if((Field 'preset') -ne 2 -or (Field 'effect') -ne 16 -or (Field 'level').Value -ne 43){throw 'Profile duplication'}
[void](Invoke-View 'Save' @())
$copy=New-Object Mach.ConsoleWindow $file
if($view.GetField('effect',$flags).GetValue($copy) -ne 16){throw 'Profile restore'}
$xml=[xml](Get-Content $file -Raw -Encoding utf8)
if($xml.settings.SelectNodes('profile').Count -ne 3){throw 'Profile count'}

Set-Field 'on' $false
[void](Invoke-View 'StopAnimation' @())
$stopped=[xml](Get-Content $file -Raw -Encoding utf8)
if((Field 'effect') -ne 0 -or $stopped.settings.effect2 -ne '0' -or
    $stopped.settings.level2 -ne '43' -or $stopped.settings.power -ne 'false' -or
    $stopped.settings.effect0 -ne '16'){throw 'Stop animation changed power, brightness or another profile'}

$engine=Field 'engine'
$controllerType=$assembly.GetType('Mach.OpenController')
function New-SdkLamp($name,$type,$location){
    $lamp=New-Object Mach.Lamp
    $lamp.Id="OpenRGB/$name"
    $lamp.Name=$name
    $controller=[Activator]::CreateInstance($controllerType,$true)
    $controllerType.GetField('Type',$flags).SetValue($controller,[int]$type)
    $controllerType.GetField('Location',$flags).SetValue($controller,$location)
    $controllerType.GetField('Direct',$flags).SetValue($controller,$true)
    $lamp.GetType().GetField('Remote',$flags).SetValue($lamp,$controller)
    $lamp
}
$localBoard=New-Object Mach.Lamp
$localBoard.Name='Windows board'
$localBoard.GetType().GetField('WindowsChassis',$flags).SetValue($localBoard,$true)
$localRam=New-Object Mach.Lamp
$localRam.Name='Windows RAM'
$localFan=New-Object Mach.Lamp
$localFan.Name='Windows ARGB'
$localFan.Id='hid#vid_1234&pid_5678#controller'
$localFan.GetType().GetField('WindowsChassis',$flags).SetValue($localFan,$true)
$localPeripheral=New-Object Mach.Lamp
$localPeripheral.Name='Windows-only peripheral'
$sdkBoard=New-SdkLamp 'SDK board' 0 ''
$sdkRam=New-SdkLamp 'SDK RAM' 1 ''
$sdkFan=New-SdkLamp 'SDK ARGB hub' 7 'HID: hid#vid_abcd&pid_9876#hub'
$sdkDuplicate=New-SdkLamp 'SDK duplicate ARGB' 7 'HID: hid#VID_1234&PID_5678#controller'
$fanOutput=$sdkFan.GetType().GetProperty('HasFanOutput',$flags)
if(!$fanOutput.GetValue($sdkFan)){throw 'An ARGB hub should appear in the fan and header group'}
$merge=$engine.GetType().GetMethod('SelectSdkDevices',$static)
$sdkInventory=[Mach.Lamp[]]@($sdkBoard,$sdkRam,$sdkFan,$sdkDuplicate)
$windowsInventory=[Mach.Lamp[]]@($localBoard,$localRam,$localFan,$localPeripheral)
$mixed=$merge.Invoke($null,@($windowsInventory,$sdkInventory,$false))
if($mixed.Count -ne 5 -or $mixed -notcontains $localBoard -or $mixed -notcontains $localRam -or
   $mixed -notcontains $localFan -or $mixed -notcontains $sdkFan -or
   $mixed -notcontains $localPeripheral){throw 'Missing unmatched SDK ARGB hub or duplicate device in automatic mode'}
$mixed=$merge.Invoke($null,@($windowsInventory,$sdkInventory,$true))
if($mixed.Count -ne 5 -or $mixed -contains $localBoard -or $mixed -contains $localRam -or
   $mixed -contains $localFan -or $mixed -notcontains $sdkFan -or
   $mixed -notcontains $localPeripheral){throw 'SDK preference should move only conflicting devices'}
$windowsInventory=[Mach.Lamp[]]@($localFan)
$mixed=$merge.Invoke($null,@($windowsInventory,$sdkInventory,$false))
if($mixed.Count -ne 4 -or $mixed -notcontains $localFan -or $mixed -notcontains $sdkBoard -or
   $mixed -notcontains $sdkRam -or $mixed -notcontains $sdkFan){throw 'Missing SDK board or RAM alongside a Windows ARGB controller'}
'PASS · mixed mainboard, RAM and ARGB discovery, with duplicate controller suppression'

# A fresh Lighting service has no timer scheduled until Apply is called.
$scan=New-Object Mach.Lighting
try{
    $api=[Windows.Foundation.Metadata.ApiInformation,Windows.Foundation,ContentType=WindowsRuntime]
    if(!$api::IsPropertyPresent('Windows.Devices.Lights.LampArray','IsAvailable')){
        $availability=$scan.GetType().GetMethod('IsAvailable',$static)
        if(!$availability.Invoke($null,@($null))){throw 'Older Windows should allow a LampArray write attempt'}
    }
    $task=$scan.Scan()
    if(!$task.Wait(10000)){throw 'Inventory timeout'}
    foreach($device in $task.Result){"Inventory · {0} · {1} address(es) · {2} ms" -f $device.Name,$device.Count,$device.Interval}
}finally{$scan.Dispose();$engine.Dispose();$view.GetField('engine',$flags).GetValue($copy).Dispose()}
'PASS · 17 native render paths, EN/VI registry, profile duplication/export/restore and read-only inventory'

