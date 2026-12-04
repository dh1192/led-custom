# Run with Windows PowerShell 5.1 (STA). Exercises layout without loading a window or scanning hardware.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Drawing
[void][Reflection.Assembly]::LoadFrom((Join-Path (Split-Path $PSScriptRoot) 'GlowRelay.exe'))
$tempRoot=Join-Path $env:TEMP ("GlowRelay-layout-"+[guid]::NewGuid())
$window = New-Object Mach.ConsoleWindow (Join-Path $tempRoot "state.xml")
$root = $window.Content
$footer = $root.Children[0]
$scroll = $root.Children[1]
$body = $scroll.Content
$sections = $body.Children[2]
$devices = $sections.Children[0].Children[1]
$lang=$window.GetType().GetMethod("ToggleLanguage",[Reflection.BindingFlags]"NonPublic,Instance")
$theme=$window.GetType().GetMethod("ToggleTheme",[Reflection.BindingFlags]"NonPublic,Instance")
$engineField = $window.GetType().GetField('engine','NonPublic,Instance')
$engine = $engineField.GetValue($window)
$fields='timer','phase','watcher','lamps' | ForEach-Object {$engine.GetType().GetField($_,'NonPublic,Instance')}
$initial=@{}
foreach ($field in $fields) {$initial[$field.Name]=$field.GetValue($engine)}
$count = 0
foreach ($deviceCount in 0,1,40) {
    $fixtures=[Mach.Lamp[]]@(for($i=0;$i -lt $deviceCount;$i++){
        $l=New-Object Mach.Lamp
        $l.Id="test-$i";$l.Name="Bộ điều khiển ARGB nhiều vùng / extended controller name " * 3
        $l.Count=1;$l
    })
    $window.GetType().GetField('lamps','NonPublic,Instance').SetValue($window,$fixtures)
    foreach ($language in 1,2) {
        $lang.Invoke($window,@())
        foreach ($appearance in 1,2) {
            $theme.Invoke($window,@())
            foreach ($scale in 1,1.25,1.5,1.75,2,2.25) {
                foreach ($px in 670,1024,1600) {
                    $w=[Math]::Round($px/$scale)
                    $h=[Math]::Round(700/$scale)
                    $root.Measure([Windows.Size]::new($w,$h))
                    $root.Arrange([Windows.Rect]::new(0,0,$w,$h))
                    $root.UpdateLayout()
                    $p = $sections.Children[1].TranslatePoint([Windows.Point]::new(0,0),$sections)
                    if (($sections.ActualWidth -ge 632) -ne ($p.X -gt 0)) { throw "Reflow failed at $w" }
                    if ($scroll.ScrollableWidth -gt 1 -or $root.DesiredSize.Width -gt $w+1) { throw "Horizontal overflow at $w" }
                    if ($footer.ActualHeight -lt 25 -or $footer.ActualHeight -ge $h) { throw "Footer at $w" }
                    foreach ($button in $footer.Child.Children) {
                        if ($button.Visibility -eq "Collapsed") {continue}
                        $corner=$button.TranslatePoint([Windows.Point]::new($button.ActualWidth,$button.ActualHeight),$root)
                        if ($corner.X -gt $w+1 -or $corner.Y -gt $h+1 -or $button.ActualWidth -lt 1) {throw "Footer control outside viewport"}
                    }
                    if ($deviceCount -eq 40 -and $scroll.ScrollableHeight -le 0) { throw 'Long list does not scroll' }
                    if (![object]::ReferenceEquals($engine,$engineField.GetValue($window))) { throw 'Engine replaced' }
                    $jump=$footer.Child.Children[2]
                    if (($jump.Visibility -eq 'Visible') -ne ($sections.ActualWidth -lt 632)) {throw 'Shortcut visibility'}
                    if ($deviceCount -eq 40 -and $jump.Visibility -eq 'Visible') {
                        $scroll.ScrollToTop()
                        $root.UpdateLayout()
                        $jump.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
                        $root.UpdateLayout()
                        $heading=$sections.Children[1].Children[0]
                        $top=$heading.TranslatePoint([Windows.Point]::new(0,0),$scroll).Y
                        if ($top -lt -1 -or $top+$heading.ActualHeight -gt $scroll.ViewportHeight+1) {throw "Shortcut failed at $w, heading $top"}
                    }
                    foreach ($field in $fields) {
                        if (![object]::ReferenceEquals($initial[$field.Name],$field.GetValue($engine))) { throw "UI replaced $($field.Name)" }
                    }
                    $count++
                }
            }
        }
    }
}
$area=[Drawing.Rectangle]::new(-1280,0,1280,720)
$result=[Mach.Placement]::Fit([Drawing.Rectangle]::new(5000,-500,1920,1200),$area)
if ($result -ne $area) {throw 'Offscreen placement failed'}
$area=[Drawing.Rectangle]::new(-2560,0,2560,1440)
$original=[Drawing.Rectangle]::new(-2500,10,800,500)
foreach ($dpi in 96,120,144,168,192,216) {
    $scaled=[Mach.Placement]::RestoreBounds($original,$area,96,$dpi)
    if ($scaled.Width -ne [Math]::Round(800*$dpi/96) -or $scaled.Height -ne [Math]::Round(500*$dpi/96)) {throw "Scale to $dpi"}
    if ([Mach.Placement]::RestoreBounds($scaled,$area,$dpi,96) -ne $original) {throw "Scale back from $dpi"}
}
if ([Mach.Placement]::RestoreBounds($original,$area,0,192) -ne $original) {throw 'Legacy state changed'}
$small=[Drawing.Rectangle]::new(0,0,640,480)
if ([Mach.Placement]::RestoreBounds($original,$small,96,192) -ne $small) {throw 'Restored bounds exceed work area'}
$engine.Dispose()
"PASS: $count layout cases, presentation state, scaled and offscreen placement"









