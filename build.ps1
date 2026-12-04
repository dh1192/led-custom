param([switch]$ReuseNativeEngine,[string]$Output='GlowRelay.exe')
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$fx = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$sdk = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\UnionMetadata'
$meta = Join-Path $sdk '10.0.26100.0\Windows.winmd'
if (!(Test-Path -LiteralPath $meta)) { throw 'Install Windows SDK 10.0.26100.0 to build GlowRelay.' }
$refs = @('WPF\PresentationFramework','WPF\PresentationCore','WPF\WindowsBase','System.Xaml','System.Xml.Linq','System.Management','System.Windows.Forms','System.Drawing','System.Runtime.WindowsRuntime') | ForEach-Object { "/r:$fx\$_.dll" }
$refs += "/r:$meta"
$refs += @("System.Runtime","System.Runtime.InteropServices.WindowsRuntime","System.Threading.Tasks","System.Collections") | ForEach-Object { "/r:" + (Get-ChildItem "$env:windir\Microsoft.NET\assembly\GAC_MSIL\$_" -Recurse -Filter *.dll | Select-Object -First 1).FullName }
$native = 'build/native'
New-Item -ItemType Directory -Force $native | Out-Null
$sources = Get-ChildItem src -Recurse -Filter *.cs | ForEach-Object FullName
if (!$ReuseNativeEngine) {
    & g++ -std=c++17 -O2 -fno-exceptions -fno-rtti -c engine/loopback.cpp -o build/native/loopback.o
    if ($LASTEXITCODE) {exit $LASTEXITCODE}
    & ar rcs build/native/libloopback.a build/native/loopback.o
    if ($LASTEXITCODE) {exit $LASTEXITCODE}
    & rustc -L build/native -l static=loopback -l ole32 -l uuid --edition=2021 -O -C strip=symbols --crate-type cdylib engine/effects.rs -o build/native/glow_engine.dll
    if ($LASTEXITCODE) {exit $LASTEXITCODE}
}
& "$fx\csc.exe" /nologo /utf8output /codepage:65001 /platform:x64 /target:winexe /optimize+ /win32manifest:src/app/app.manifest /resource:src/ui/Theme.xaml,Theme.xaml /win32icon:assets/GlowRelay.ico /resource:assets/GlowRelay.png,logo.png /resource:build/native/glow_engine.dll,engine.dll "/out:$Output" @refs @sources
exit $LASTEXITCODE



