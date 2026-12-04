# Interactive Windows PowerShell STA hardware test for Z890 AORUS PRO ICE + ENE DRAM.
# Run with the normal GlowRelay process closed. The test uses a temporary profile.
param([switch]$ObserveTray)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework
$exe = Join-Path (Split-Path $PSScriptRoot) 'GlowRelay.exe'
[void][Reflection.Assembly]::LoadFrom($exe)
$fixture = Join-Path $env:TEMP ('GlowRelay-route-' + [guid]::NewGuid() + '.xml')
$live = Join-Path $env:LOCALAPPDATA 'GlowRelay/state.xml'
Copy-Item -LiteralPath $live -Destination $fixture
$w = New-Object Mach.ConsoleWindow $fixture
$flags = [Reflection.BindingFlags]'NonPublic,Instance'
function Field($object, $name) { $object.GetType().GetField($name,$flags).GetValue($object) }
function Wait-For($name, [scriptblock]$condition) {
    $clock = [Diagnostics.Stopwatch]::StartNew()
    do {
        $w.Dispatcher.Invoke([action]{}, [Windows.Threading.DispatcherPriority]::Background)
        if (& $condition) { Write-Output "PASS $name"; return }
        Start-Sleep -Milliseconds 40
    } while ($clock.Elapsed.TotalSeconds -lt 15)
    throw "Timed out waiting for $name"
}
function Click-Save($colour) {
    (Field $w 'hex').Text = $colour
    $save = $w.Content.Children[0].Child.Children[0]
    $save.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
}
function Check-Colour($lamp,$rgb) {
    $sample = (Field $lamp 'Colors')[0]
    (Field $lamp 'Applied') -and !$lamp.LastError -and
        (($sample.R * 65536 + $sample.G * 256 + $sample.B) -eq $rgb)
}
try {
    $w.Show()
    [void]$w.Activate()
    Wait-For 'startup discovery' { (Field $w 'lamps').Count -ge 4 }
    $devices = Field $w 'lamps'
    $board = @($devices | Where-Object Id -eq 'Fusion/IT5711/board')[0]
    $fan = @($devices | Where-Object Id -eq 'Fusion/IT5711/argb')[0]
    $ram = @($devices | Where-Object Id -like 'ENE/DRAM/*')
    if (!$board -or !$fan -or $ram.Count -ne 2) { throw 'Unexpected hardware inventory' }
    $fusion = Field $board 'Fusion'
    $output = $fusion.GetType().GetProperty('OutputPath',$flags)
    $w.GetType().GetField('effect',$flags).SetValue($w,0)
    (Field $w 'level').Value = 100
    foreach ($lamp in $devices) { $lamp.Included = $true }
    Click-Save '#00FF00'
    Wait-For 'foreground Save uses Windows for board/fans and ENE for both DIMMs' {
        $w.IsActive -and $output.GetValue($fusion) -eq 'Windows LampArray' -and
            @($devices | Where-Object { !(Check-Colour $_ 0x00FF00) }).Count -eq 0
    }
    $w.WindowState=[Windows.WindowState]::Minimized
    Wait-For 'taskbar minimize continues output through IT5711' {
        $w.IsVisible -and !$w.IsActive -and $w.WindowState -eq 'Minimized' -and
            $output.GetValue($fusion) -eq 'IT5711 HID'
    }
    Click-Save '#0000FF'
    Wait-For 'a new blue frame reaches main and fan while minimized' {
        (Check-Colour $board 0x0000FF) -and (Check-Colour $fan 0x0000FF)
    }
    $w.WindowState=[Windows.WindowState]::Normal
    [void]$w.Activate()
    Click-Save '#00FF00'
    Wait-For 'restoring from taskbar regains foreground output' {
        $w.IsActive -and $output.GetValue($fusion) -eq 'Windows LampArray' -and
            (Check-Colour $board 0x00FF00)
    }
    $w.Close()
    Wait-For 'tray continues the same static colour through IT5711' {
        !$w.IsVisible -and $output.GetValue($fusion) -eq 'IT5711 HID' -and
            (Check-Colour $board 0x00FF00) -and (Check-Colour $fan 0x00FF00)
    }
    if($ObserveTray){
        foreach($colour in '#FF0000','#00FF00'){
            Click-Save $colour
            $expected=[Convert]::ToInt32($colour.Substring(1),16)
            Wait-For "tray sends $colour to both groups" {
                !$w.IsVisible -and (Check-Colour $board $expected) -and (Check-Colour $fan $expected)
            }
            $hold=[Diagnostics.Stopwatch]::StartNew()
            while($hold.Elapsed.TotalSeconds -lt 10){
                $w.Dispatcher.Invoke([action]{},[Windows.Threading.DispatcherPriority]::Background)
                Start-Sleep -Milliseconds 60
            }
        }
    }
    $w.GetType().GetMethod('Reveal',$flags).Invoke($w,@())
    Wait-For 'reopening restores Windows output without another Save' {
        $w.IsActive -and $output.GetValue($fusion) -eq 'Windows LampArray'
    }
    $fan.Included = $false
    Click-Save '#FF0000'
    Wait-For 'separate mainboard write leaves the fan sample untouched' {
        $output.GetValue($fusion) -eq 'IT5711 HID' -and
            (Check-Colour $board 0xFF0000) -and (Check-Colour $fan 0x00FF00)
    }
} finally {
    $w.GetType().GetField('exiting',$flags).SetValue($w,$true)
    $w.Close()
}
