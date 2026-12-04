"""Check the v6 adapter against a local protocol fixture without touching hardware."""
import socket
import struct
import subprocess
import tempfile
import threading
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
def number(value):
    return struct.pack("<I", value)
def short(value):
    return struct.pack("<H", value)
def string(value):
    raw = value.encode() + b"\0"
    return short(len(raw)) + raw
def mode(name):
    return string(name) + bytes(44) + short(0)
def device(kind):
    name = "Fixture RAM" if kind == 1 else "Fixture board"
    body = number(kind) + b"".join(map(string, [name, "Fixture vendor", "", "", "serial", "location"]))
    body += short(2) + number(0) + mode("Direct") + mode("Pulse")
    body += short(2)
    for label, count in [("Header", 2), ("Side", 1)]:
        body += string(label) + number(1) + number(1) + number(48) + number(count)
        body += short(0) + short(0) + number(0) + number(0) + short(0) + string("")
    body += short(3) + b"".join(string(str(i)) for i in range(3)) + short(3) + bytes(12)
    body += short(0) + number(0) + string("") + number(0)
    return number(len(body)+4) + body

def serve(conn, writes):
    with conn, conn.makefile("rb") as reader:
        while header := reader.read(16):
            magic, dev, packet, size = struct.unpack("<4sIII", header)
            assert magic == b"ORGB"
            data = reader.read(size)
            if packet == 40:
                reply = number(6)
            elif packet == 0:
                reply = number(4) + b"".join(map(number, (74, 72, 75, 73)))
            elif packet == 1:
                if dev == 74:
                    reply = number(1) + number(4)
                    packet = 10
                elif dev == 75:
                    reply = number(4)
                else:
                    assert dev in (72, 73)
                    reply = device(dev - 72)
            else:
                assert dev == 72
                writes.append((packet, data))
                reply = number(packet) + number(0)
                packet = 10
            conn.sendall(struct.pack("<4sIII", b"ORGB", dev, packet, len(reply)) + reply)

def main():
    writes = []
    with socket.socket() as server:
        # Exclusive bind prevents the test client from addressing a real SDK server.
        server.setsockopt(socket.SOL_SOCKET, socket.SO_EXCLUSIVEADDRUSE, 1)
        server.bind(("127.0.0.1", 6742))
        server.listen()
        done = threading.Event()
        def accept():
            server.settimeout(0.2)
            while not done.is_set():
                try:
                    conn, _ = server.accept()
                except socket.timeout:
                    continue
                threading.Thread(target=serve,args=(conn,writes),daemon=True).start()
        listener=threading.Thread(target=accept)
        listener.start()
        script = r"""
$ErrorActionPreference='Stop'
$a=[Reflection.Assembly]::LoadFrom((Resolve-Path GlowRelay.exe))
$t=$a.GetType('Mach.OpenController')
$f=[Reflection.BindingFlags]'NonPublic,Instance'
$result=$t.GetMethod('Discover',[Reflection.BindingFlags]'NonPublic,Static').Invoke($null,@())
$devices=$result.GetType().GetField('Devices',$f).GetValue($result)
$issue=$result.GetType().GetField('Issue',$f).GetValue($result)
if($devices.Count -ne 2 -or $issue -notmatch '74.*status 4' -or $issue -notmatch '75.*incomplete data'){throw 'Partial SDK inventory'}
$d=$devices[0]
if($d.Count -ne 3 -or $d.Manufacturer -ne 'Fixture vendor'){throw 'Inventory'}
$c=$d.GetType().GetField('Remote',$f).GetValue($d)
$mix=$a.GetType('Mach.Lighting').GetMethod('SelectSdkDevices',[Reflection.BindingFlags]'NonPublic,Static')
$nativeBoard=New-Object Mach.Lamp
$nativeBoard.Name='Windows board'
$nativeBoard.GetType().GetField('WindowsChassis',$f).SetValue($nativeBoard,$true)
$nativeRam=New-Object Mach.Lamp
$nativeRam.Name='Windows RAM'
$native=[Mach.Lamp[]]@($nativeBoard)
$mixed=$mix.Invoke($null,@($native,$devices,$false))
if($mixed.Count -ne 2 -or $mixed[0] -ne $nativeBoard -or $mixed[1] -ne $devices[1]){throw 'SDK RAM should supplement the native board'}
$native=[Mach.Lamp[]]@($nativeBoard,$nativeRam)
$mixed=$mix.Invoke($null,@($native,$devices,$false))
if($mixed.Count -ne 2 -or $mixed[1] -ne $nativeRam){throw 'Native RAM should suppress duplicate SDK RAM'}
$mixed=$mix.Invoke($null,@($native,$devices,$true))
if($mixed.Count -ne 2 -or $mixed[0] -ne $d -or $mixed[1] -ne $devices[1]){throw 'SDK preference should replace overlapping devices'}
$p=$d.GetType().GetField('Colors',$f).GetValue($d)
$send=$t.GetMethod('Send',$f)
[void]$send.Invoke($c,@($p,$true,$false))
$t.GetField('Native',$f).SetValue($c,'Pulse')
[void]$send.Invoke($c,@($p,$true,$false))
[void]$send.Invoke($c,@($p,$true,$false))
[void]$t.GetMethod('Resize',$f).Invoke($c,@(0,12))
$c.Dispose()
($devices[1].GetType().GetField('Remote',$f).GetValue($devices[1])).Dispose()
$lighting=New-Object Mach.Lighting
try{
    $engine=$lighting.GetType()
    $engine.GetField('UseEneRam',$f).SetValue($lighting,$false)
    $inventory=$lighting.Scan().GetAwaiter().GetResult()
    $session=$engine.GetField('dramSession',$f).GetValue($lighting)
    if($null -ne $session.GetType().GetProperty('IsRegistered',$f).GetValue($session)){throw 'ENE was accessed in Windows/OpenRGB RAM mode'}
    $hasNativeRam=$inventory | Where-Object { $_.Name -match 'RAM|DIMM|DDR|Memory' -and $_.Id -notlike 'OpenRGB/*' }
    if(!$hasNativeRam -and !($inventory | Where-Object Name -eq 'Fixture RAM')){throw 'Default scan omitted RAM from OpenRGB'}
}finally{$lighting.Dispose()}
$lighting=New-Object Mach.Lighting
try{
    $engine=$lighting.GetType()
    $engine.GetField('UseOpenRgb',$f).SetValue($lighting,$true)
    $inventory=$lighting.Scan().GetAwaiter().GetResult()
    $board=$inventory | Where-Object Name -eq 'Fixture board'
    foreach($device in $inventory){$device.Included=$device.Name -eq 'Fixture board'}
    $changed=$engine.GetMethod('SdkInventoryChanged',$f)
    if($changed.Invoke($lighting,@()).GetAwaiter().GetResult()){throw 'Stable OpenRGB inventory reported a change'}
    $engine.GetField('sdkIds',$f).SetValue($lighting,[uint32[]]@(72,73))
    if(!$changed.Invoke($lighting,@()).GetAwaiter().GetResult()){throw 'Changed OpenRGB inventory was not noticed'}
    $again=$lighting.Scan().GetAwaiter().GetResult() | Where-Object Name -eq 'Fixture board'
    if(![object]::ReferenceEquals($board,$again)){throw 'Stable controller was replaced during scan'}
    foreach($device in $lighting.Scan().GetAwaiter().GetResult()){$device.Included=$device.Name -eq 'Fixture board'}
    $lighting.Apply(0xff0000,1,$true,0,0,$false,25)
    $zone=($t.GetField('Zones',$f).GetValue($board.GetType().GetField('Remote',$f).GetValue($board)))[1]
    $start=$zone.GetType().GetField('Start',$f).GetValue($zone)
    if($start -ne 2){throw 'Incorrect SDK zone offset'}
    $engine.GetMethod('IdentifyRange',$f).Invoke($lighting,@($board.PSObject.BaseObject,[int]$start,1,[uint32]0x00ff00))
    Start-Sleep -Milliseconds 1650
    $colors=$board.GetType().GetField('Colors',$f).GetValue($board)
    if(!$colors[0].R -or !$colors[2].R -or $colors[2].G){throw 'Previous effect was not restored after zone test'}
}finally{$lighting.Dispose()}
"""
        try:
            with tempfile.TemporaryDirectory() as folder:
                fixture = Path(folder) / "VerifySdk.ps1"
                fixture.write_text(script, encoding="utf-8-sig")
                subprocess.run(
                    ["powershell.exe", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", str(fixture)],
                    cwd=ROOT, check=True, timeout=25,
                )
        finally:
            done.set()
            listener.join()
    assert [kind for kind,_ in writes[:4]] == [1100,1050,1101,1000], writes
    assert writes[1][1] == number(18) + short(3) + bytes(12)
    assert writes[2][1][4:] == number(1) + mode("Pulse")
    assert writes[3][1] == number(0) + number(12)
    test = number(18) + short(3) + bytes(8) + bytes((0, 255, 0, 0))
    assert any(kind == 1050 and data == test for kind, data in writes[4:]), writes
    print("PASS: SDK v6 partial inventory, RAM, hotplug, stable controllers, native mode, zone resize and RGB zone test")
if __name__ == "__main__":
    main()
